# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service

## Cấu trúc thư mục
- `TaskQueueDemo/`: Demo cơ bản Producer (`MessageSender`), hàng đợi `demo.task.queue` và Worker Service (`TaskProcessor`) với `ack/nack` và `prefetch`.
- `AsyncQueueSubmissionSystem/`: Áp dụng vào hệ thống **EduSubmit** gồm `EduSubmit.Contracts`, `Submission.Api` (cổng `5000`) và `Grading.Worker` (chạy nền).

---

## 1. Vì sao API trả về `202 Accepted` thay vì `200 OK`?
- Chấm bài tự động là tác vụ mất nhiều thời gian (2 giây đến vài phút). Nếu dùng xử lý đồng bộ (`200 OK`), kết nối HTTP bị giữ mở chờ chấm xong dễ gây **nghẽn luồng** và **timeout** khi nhiều sinh viên cùng nộp bài.
- Với hàng đợi bất đồng bộ, `Submission.Api` chỉ làm 3 việc nhanh: cấp `submissionId`, đẩy `GradingJobMessage` vào RabbitMQ và trả về ngay **`202 Accepted`** (sau ~10 ms) kèm `status: "Processing"` và `statusUrl` (`/api/submissions/{id}`) để máy khách hỏi lại trạng thái sau.
- `Processing` không phải lỗi mà là thiết kế chuẩn của xử lý bất đồng bộ: thời gian chấm được chuyển từ kết nối HTTP sang tiến trình nền (`Grading.Worker`).

---

## 2. Luồng xử lý 5 bước trong EduSubmit
```text
[Sinh viên] ──(1) POST /api/submissions──▶ [Submission.Api :5000]
    ▲                                                │
    └──(2) 202 Accepted (submissionId, statusUrl)────┤
                                                     ▼
                                      (3) BasicPublishAsync (JSON + Persistent)
                                                     │
                                                     ▼
                                       [RabbitMQ: edusubmit.grading.jobs]
                                                     │
                                      (4) BasicConsumeAsync (autoAck: false)
                                                     ▼
                                            [Grading.Worker]
                                    (5) Chấm bài 2s ──▶ BasicAckAsync (xóa khỏi queue)
```

---

## 3. Ý nghĩa `Ready` và `Unacked` trên RabbitMQ Management (`15672`)
- **Ready:** Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào (ví dụ khi tắt worker và gửi 4 bài thì `Ready = 4`).
- **Unacked:** Số thông điệp broker đã giao cho worker xử lý nhưng worker **chưa gửi `BasicAckAsync`**. Nếu worker sập giữa chừng trước khi `ack`, thông điệp sẽ quay lại trạng thái `Ready` để giao cho worker khác.

*(Chèn ảnh chụp màn hình tab Queues `Ready = 5` hoặc `Ready = 4`, và ảnh trước/sau BT3 tại đây).*

---

## 4. Kết quả Bài tập cuối chương (BT1 – BT4)

### BT1 (Bắt buộc): Thêm `Priority` (1–3) và kiểm tra đầu vào
- Đã thêm `int Priority = 1` ở cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts/Messages.cs` để giữ tương thích ngược.
- `Submission.Api` kiểm tra:
  - `studentId` hoặc `answerText` rỗng → trả `400 BadRequest`.
  - `priority` ngoài khoảng `1..3` (ví dụ `9`) → trả `400 BadRequest`.
- `Grading.Worker` đọc và in `priority` trong log khi chấm bài.
- Các ca kiểm tra đã có trong `AsyncQueueSubmissionSystem/requests.http`.

### BT2: Chạy 3 `Grading.Worker` cùng lúc với 10 bài nộp
Chạy 3 cửa sổ worker (`W1`, `W2`, `W3`) và gửi 10 bài qua `test-10-jobs.ps1`:

| Worker | Bài đã chấm (ví dụ mẫu) | Số bài |
|---|---|---|
| W1 | 1002, 1005, 1008 | 3 |
| W2 | 1003, 1006, 1009 | 3 |
| W3 | 1001, 1004, 1007, 1010 | 4 |
| **Tổng** | **Không bài nào bị chấm trùng** | **10** |

**Giải thích:** Các worker cùng lắng nghe chung một hàng đợi `edusubmit.grading.jobs` tạo thành mô hình **competing consumers** (các bên tiêu thụ cạnh tranh). Kết hợp với `BasicQosAsync(prefetchCount: 1)` và `autoAck: false`, mỗi worker chỉ giữ tối đa 1 việc đang chấm; xong việc nào `ack` xong mới nhận tiếp nên 10 bài được chia đều và mỗi bài chỉ do đúng **1 worker** xử lý.

### BT3: Tắt worker trước khi `ack` và bật lại
- Cho `W1` nhận bài với độ trễ lớn (`GRADING_DELAY_SECONDS=10`), khi đang chấm thì tắt `W1` bằng `Ctrl+C` trước khi `ack`.
- Trên RabbitMQ: thông điệp chuyển từ `Unacked = 1` quay về `Ready = 1`.
- Khi bật `W2` (hoặc bật lại `W1`), broker giao lại thông điệp đó với cờ `Redelivered = true` (log in `GIAO LAI`), chấm xong và `BasicAckAsync` → hàng đợi về `0`.
- Đây là cơ chế đảm bảo giao ít nhất một lần (**at-least-once**), không mất bài khi worker sập.

### BT4: `Notification.Worker` nghe cùng hàng đợi & Đề xuất sửa
- **Hiện tượng:** Nếu `Notification.Worker` cũng lắng nghe trực tiếp hàng đợi `edusubmit.grading.jobs`, RabbitMQ sẽ **chia đều** thông điệp giữa `Grading.Worker` và `Notification.Worker`. Những bài rơi vào `Notification.Worker` sẽ bị lấy mất khỏi hàng đợi, không được chấm và kẹt ở trạng thái `Processing` mãi mãi.
- **Đề xuất cách sửa (Fanout Exchange):**
  - Tách riêng vai trò: `edusubmit.grading.jobs` chỉ dành cho các `Grading.Worker` (chia việc).
  - Sau khi `Grading.Worker` chấm xong, worker phát sự kiện `SubmissionGraded` vào một **Fanout Exchange** (ví dụ `edusubmit.events`).
  - Tạo hai hàng đợi riêng biệt gắn vào exchange này: `notification.queue` (cho `Notification.Worker`) và `audit.queue` (cho dịch vụ ghi log). Nhờ `fanout`, mọi dịch vụ quan tâm đều nhận được bản sao sự kiện mà không tranh việc của nhau.

---

## 5. Bảng Phá thử (tự kiểm chứng)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| **POST thiếu `answerText`** (bắt buộc) | API từ chối ngay hoặc worker lỗi | Nếu chưa validate: API trả `202`, worker lỗi trước ack làm `Unacked` kẹt; sau khi thêm validate BT1: API trả **`400 Bad Request`**, không vào hàng đợi | Kiểm tra đầu vào ngay ở `Submission.Api` ngăn dữ liệu rác đi vào RabbitMQ |
| **POST JSON hỏng `{ abc`** | API không đọc được body | Trả **`400 Bad Request`**, không có message nào vào queue | Minimal API tự động từ chối JSON sai cú pháp trước khi vào handler |
| **Tắt RabbitMQ rồi POST** | Không gửi được vào queue | API trả **`500 Internal Server Error`** (`BrokerUnreachableException`) | Phụ thuộc sẵn sàng được chuyển sang message broker; broker tắt thì producer không publish được |
| **Tắt `Grading.Worker` rồi gửi 4 bài** | API lỗi hoặc bài nằm chờ | API vẫn trả **`202 Accepted`**, tab Queues hiện **`Ready = 4, Unacked = 0`**; bật worker lại là chấm hết 4 bài | Hàng đợi bền (`durable: true`) + thông điệp bền (`Persistent = true`) giúp tách rời thời gian giữa producer và consumer |
| **Đổi tên `GradingQueue` ở worker** | Worker không nhận được bài | Không báo lỗi, worker chờ mãi; trên `15672` xuất hiện **2 hàng đợi** khác nhau | `QueueDeclareAsync` tự tạo queue mới nếu tên khác, nên phải dùng chung hằng số trong `EduSubmit.Contracts` |

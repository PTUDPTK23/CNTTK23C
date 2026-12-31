# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service (RabbitMQ)

## 1. Cấu trúc thư mục
- `TaskQueueDemo/`: Solution minh họa phần 2 (`Messaging.Contracts`, `MessageSender`, `TaskProcessor`)
- `AsyncQueueSubmissionSystem/`: Solution EduSubmit phần 3 (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `requests.http`)
- `anh/`: Ảnh minh chứng chạy đúng (`CD1.png`, `CD2.png`) và 4 ca phá thử (`PT1.png`, `PT2.png`, `PT3a.png`, `PT3b.png`, `PT4a.png`, `PT4b.png`).

---

## 2. Giải thích kiến trúc & luồng xử lý

### Câu 1: Vì sao API trả về `202 Accepted` thay vì `200 OK`?
- Chấm bài tự động là tác vụ mất nhiều thời gian (giả lập 2 giây, thực tế có thể tới 2 phút). Nếu xử lý đồng bộ như Bài 5, kết nối HTTP bị giữ mở suốt thời gian chấm, gây nghẽn luồng chính, dễ timeout và thất bại (503) khi dịch vụ chấm tạm tắt hoặc quá tải.
- Với hàng đợi, `Submission.Api` chỉ làm 3 việc nhanh (≈ 10 ms): cấp `submissionId`, đóng gói `GradingJobMessage` gửi vào RabbitMQ, và trả ngay `202 Accepted` kèm `status: "Processing"` và `statusUrl` (`/api/submissions/{id}`) để máy khách hỏi lại sau. Việc chấm bài vẫn mất 2 giây nhưng đã được chuyển từ kết nối HTTP sang tiến trình nền (`Grading.Worker`).

### Câu 2: Luồng 5 bước (Worker Pattern)
1. **Máy khách → `Submission.Api`**: Gửi `POST /api/submissions` với `SubmitAssignmentRequest`.
2. **`Submission.Api` → Máy khách**: Cấp `submissionId`, lưu trạng thái `"Processing"`, trả ngay `202 Accepted`.
3. **`Submission.Api` → RabbitMQ**: Đóng gói `GradingJobMessage` (JSON, `Persistent = true`) và publish qua default exchange `""` với `routingKey = "edusubmit.grading.jobs"`.
4. **RabbitMQ → `Grading.Worker`**: Đẩy thông điệp cho một worker đang rảnh (`BasicConsumeAsync`, `autoAck: false`, `prefetchCount: 1`).
5. **`Grading.Worker` → RabbitMQ**: Chấm xong (2 giây) mới gửi `BasicAckAsync` để broker xóa thông điệp. Nếu worker sập trước khi ack, broker giao lại (`GIAO LAI`) cho worker khác.

### Câu 3: Ý nghĩa `Ready` và `Unacked` trong RabbitMQ
- **`Ready`**: Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào (ví dụ: tắt worker rồi nộp 3 bài → `Ready = 3, Unacked = 0`).
- **`Unacked`**: Số thông điệp đã được giao cho worker nhưng worker chưa gửi `BasicAckAsync` (đang xử lý hoặc bị lỗi trước khi ack). Nếu worker sập trước khi ack, thông điệp tự quay lại trạng thái `Ready`.

---

## 3. Kết quả bài tập cuối chương (BT1 – BT4)

### BT1 (Bắt buộc): Thêm `Priority` và kiểm tra đầu vào
- Đã thêm `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts`.
- `Submission.Api` kiểm tra `studentId`, `answerText` không rỗng và `priority` trong khoảng `1..3`; nếu sai trả `400 Bad Request`.
- `Grading.Worker` đọc và in ra mức ưu tiên (`priority=3`).

### BT2: Chạy 3 `Grading.Worker` cùng lúc với 10 bài nộp
Thử nghiệm chạy thật 3 tiến trình `W1`, `W2`, `W3` (`prefetchCount: 1`) và gửi 10 bài (`1001` → `1010`):

| Worker | Các bài đã chấm | Số bài |
|---|---|---|
| **W1** | `1001`, `1004`, `1007`, `1010` | 4 |
| **W2** | `1002`, `1005`, `1008` | 3 |
| **W3** | `1003`, `1006`, `1009` | 3 |
| **Tổng** | **Không bài nào bị trùng** | **10** |

**Giải thích**: Mô hình *competing consumers* — nhiều worker cùng lắng nghe một hàng đợi `edusubmit.grading.jobs`, RabbitMQ giao mỗi thông điệp cho đúng một worker đang rảnh kết hợp `BasicQosAsync(prefetchCount: 1)` nên công việc được chia đều và không trùng lặp.

### BT3: Tắt worker trước khi `ack` và bật lại
- Chạy `W1` với `GRADING_DELAY_SECONDS=30`, nộp bài `#1003`. Khi `W1` đang chấm: `Ready = 0, Unacked = 1`.
- Tắt đột ngột `W1`: `Ready = 1, Unacked = 0` (thông điệp quay lại hàng đợi).
- Bật `W2`: nhận lại bài với cờ `Redelivered` (`GIAO LAI`) và chấm xong bình thường.

### BT4: `Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`
- **Cả hai có cùng nhận không?** **Không.** Khi `Notification.Worker` và `Grading.Worker` nghe cùng một hàng đợi, RabbitMQ chia các thông điệp theo cơ chế *competing consumers* (mỗi bài chỉ vào một trong hai worker). Các bài rơi vào `Notification.Worker` sẽ không được chấm và kẹt ở trạng thái `Processing`.
- **Đề xuất cách sửa (Bài 7 – Fanout Exchange)**: Dùng **Fanout Exchange** (ví dụ sự kiện `SubmissionGraded`). `Grading.Worker` sau khi chấm xong sẽ phát sự kiện lên fanout exchange; `Notification.Worker` và `AuditLog.Worker` mỗi dịch vụ có **một hàng đợi riêng** bind vào exchange đó để mọi bên đều nhận được bản sao thông điệp.

---

## 4. Minh chứng chạy đúng (`anh/CD1.png`, `anh/CD2.png`)

- **CD1 – Terminal chạy thật đủ 4 project (`MessageSender`, `TaskProcessor`, `Submission.Api`, `Grading.Worker`)**:
  ![CD1](anh/CD1.png)
- **CD2 – Trang quản trị RabbitMQ `http://localhost:15672` tab Queues hiển thị `Ready = 1` và `Unacked = 1`**:
  ![CD2](anh/CD2.png)

---

## 5. Bảng phá thử EduSubmit hàng đợi

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` (khi chưa bật validation ở API và worker ném lỗi trước `BasicAckAsync`) | API vẫn nhận `202`, worker xử lý lỗi và chưa ack nên thông điệp kẹt `Unacked 1` | API trả `202 Accepted`; worker báo lỗi trước ack; hàng đợi giữ `Ready 0, Unacked 1` *(ở bản nộp cuối đã bật validation BT1 nên API trả `400 Bad Request`)* | Không kiểm tra đầu vào ở API và lỗi xảy ra trước khi gọi `BasicAckAsync` làm thông điệp kẹt ở trạng thái `Unacked` | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi gọi `POST /api/submissions` | API không kết nối được broker và trả lỗi `500` | API trả `500 Internal Server Error` kèm stack trace lỗi kết nối `RabbitMQ.Client` (`BrokerUnreachableException`) | Phụ thuộc thời gian chuyển từ dịch vụ chấm sang message broker: khi broker dừng, producer không publish được | ![PT2](anh/PT2.png) |
| **PT3** | Tắt `Grading.Worker` (`W1`) giữa lúc đang chấm, rồi bật worker khác (`W2`) | Khi `W1` đang chấm `Unacked = 1`; tắt `W1` thì chuyển về `Ready = 1`; bật `W2` sẽ nhận lại với cờ `GIAO LAI` | Đang chấm: `Ready 0, Unacked 1`; tắt `W1` → `Ready 1, Unacked 0`; bật `W2` → in `GIAO LAI` và chấm xong, hàng đợi về `0 0` | Nhờ `autoAck: false`, broker chỉ xóa thông điệp sau `BasicAckAsync`; khi kết nối `W1` đứt trước khi ack, broker trả thông điệp về `Ready` và giao lại cho `W2` | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | Tắt worker, nộp 3 bài qua `POST /api/submissions`, rồi bật lại `Grading.Worker` | API vẫn trả `202` cho cả 3 bài (`Ready = 3`), bật worker sẽ chấm hết về `Ready = 0` | Tắt worker + nộp 3 bài → API trả `202` × 3, tab Queues hiển thị `Ready 3, Unacked 0`; bật worker → chấm xong cả 3 bài, tab Queues về `Ready 0, Unacked 0` | Tách rời thời gian nhờ hàng đợi `durable: true` và thông điệp `Persistent = true`: API không cần worker chạy cùng lúc, bài nộp được giữ an toàn đến khi worker bật lại | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |

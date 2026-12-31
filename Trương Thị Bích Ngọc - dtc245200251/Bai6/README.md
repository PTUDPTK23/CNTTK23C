# Bài 6: Xử lý bất đồng bộ với Hàng đợi (RabbitMQ) và Worker Service

- **Sinh viên:** Trương Thị Bích Ngọc
- **MSSV:** DTC245200251
- **Lớp:** CNTT K23C

## Cấu trúc thư mục

- `TaskQueueDemo/`: Solution minh họa cơ bản gồm `Messaging.Contracts`, `MessageSender` (Producer), `TaskProcessor` (Worker Service).
- `AsyncQueueSubmissionSystem.slnx` & `src/`: Solution EduSubmit chấm bài nền gồm `EduSubmit.Contracts`, `Submission.Api` (Producer Web API cổng 5000), `Grading.Worker` (Consumer chấm bài nền).
- `requests.http`: Bộ request kiểm thử API (8 ca kèm `# Mong đợi: ...` và ghi chú ca tắt RabbitMQ).
- `anh/`: Ảnh minh chứng chạy đúng (`CD1.png`, `CD2.png`) và phá thử (`PT1.png`–`PT4b.png`).

---

## Phần 1: Giải thích kiến trúc & trả lời 3 câu hỏi

### Câu 1: Vì sao `POST /api/submissions` trả về `202 Accepted` chứ không phải `200 OK`?

- **`200 OK` (xử lý đồng bộ — Bài 5):** API giữ kết nối HTTP mở trong suốt thời gian chấm bài (2 giây đến vài phút) rồi mới trả kết quả cuối cùng. Nếu nhiều sinh viên nộp cùng lúc, luồng chính bị nghẽn, dễ timeout hoặc sập dịch vụ chấm dẫn đến lỗi `503` mất bài.
- **`202 Accepted` (xử lý bất đồng bộ — Bài 6):** API tách việc **nhận bài (nhanh)** khỏi việc **chấm bài (chậm)**. Khi nhận `POST /api/submissions`, API chỉ kiểm tra đầu vào, cấp `submissionId`, đóng gói `GradingJobMessage` đưa vào hàng đợi RabbitMQ (`edusubmit.grading.jobs`), rồi trả ngay `202 Accepted` kèm `status: "Processing"` và `statusUrl` sau khoảng ~10 ms. Thời gian chấm 2 giây được chuyển sang `Grading.Worker` chạy ở tiến trình nền (không làm nghẽn HTTP, không làm bài chấm nhanh hơn nhưng giải phóng máy khách ngay).

**Luồng xử lý 5 bước:**
```text
1. Máy khách  ──(POST /api/submissions)──▶  Submission.Api (:5000)
2. API cấp submissionId, trả ngay 202 Accepted + statusUrl (/api/submissions/{id})
3. Submission.Api  ──(BasicPublishAsync, Persistent=true)──▶  RabbitMQ (edusubmit.grading.jobs)
4. RabbitMQ  ──(deliver, autoAck=false)──▶  Grading.Worker (chấm giả lập 2 giây)
5. Grading.Worker chấm xong  ──(BasicAckAsync)──▶  RabbitMQ xóa thông điệp khỏi hàng đợi
```

### Câu 2: Ý nghĩa `Ready` / `Unacked` trên RabbitMQ Management và cơ chế đảm bảo không mất bài

Trên trang quản trị RabbitMQ (`http://localhost:15672` → tab **Queues**):
- **`Ready`:** Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào (ví dụ khi tắt hết worker rồi nộp 3 bài, `Ready = 3`).
- **`Unacked`:** Số thông điệp đã được giao cho worker xử lý nhưng broker **chưa nhận được xác nhận `BasicAckAsync`** từ worker đó.
- **Cơ chế tin cậy (At-least-once):**
  - Hàng đợi khai báo `durable: true` và thông điệp đặt `Persistent = true` để không bị mất khi RabbitMQ khởi động lại.
  - Worker dùng `autoAck: false`, chỉ gọi `BasicAckAsync` **sau khi** chấm xong. Nếu worker sập giữa chừng trước khi ack, RabbitMQ tự động chuyển thông điệp từ `Unacked` về lại `Ready` và giao cho worker khác với cờ `Redelivered = true` (`GIAO LAI`).
  - Nếu thông điệp hỏng JSON (`job is null`), worker gọi `BasicNackAsync(..., requeue: false)` để loại bỏ, tránh lặp vô hạn.

### Câu 3: Nhiều worker cùng đọc một hàng đợi và trường hợp `Notification.Worker` (BT2 & BT4)

- **Nhiều `Grading.Worker` (W1, W2, W3) cùng nghe hàng đợi `edusubmit.grading.jobs`:**
  - Áp dụng mô hình **Competing Consumers** (các bên tiêu thụ cạnh tranh): mỗi thông điệp chỉ được giao cho **đúng 1 worker**, các worker tự chia nhau xử lý song song và không bao giờ chấm trùng bài. Có thể tăng tốc độ xử lý bằng cách bật thêm worker mà không cần sửa code của `Submission.Api`.
- **Nếu `Notification.Worker` nghe CÙNG hàng đợi `edusubmit.grading.jobs` (BT4):**
  - Vì một hàng đợi sẽ chia thông điệp cho các consumer đang lắng nghe, `Notification.Worker` sẽ lấy mất một số bài nộp (ví dụ 3/4 bài), khiến các bài đó **không được `Grading.Worker` chấm** và trạng thái trên API bị kẹt ở `"Processing"` mãi mãi.
- **Đề xuất cách sửa (Fanout Exchange):**
  - Dùng **Fanout Exchange** (ví dụ `SubmissionGraded`) khi worker chấm xong và phát sự kiện: mỗi dịch vụ (`Notification.Worker`, `AuditLog.Worker`) sẽ có **một queue riêng** bind vào fanout exchange đó để tất cả các bên đều nhận được bản sao sự kiện mà không tranh giành việc của nhau.

---

## Phần 2: Thử nghiệm 3 Worker cùng lúc (BT2 — 10 bài)

Chạy 3 tiến trình `Grading.Worker` (`W1`, `W2`, `W3`) với `BasicQosAsync(prefetchCount: 1)` và gửi 10 bài liên tiếp (`#1` → `#10`):

| Worker | Các bài đã chấm | Số bài |
| --- | --- | --- |
| W1 | 1, 4, 7, 10 | 4 |
| W2 | 2, 5, 8 | 3 |
| W3 | 3, 6, 9 | 3 |
| **Tổng** | **Không bài nào trùng** | **10** |

---

## Phần 3: Ảnh chạy đúng

| Mô tả | Ảnh minh chứng |
| --- | --- |
| **CD1:** Terminal chạy `Submission.Api` và `Grading.Worker` xử lý bài nộp | ![CD1](anh/CD1.png) |
| **CD2:** Trang quản trị RabbitMQ (`http://localhost:15672` → tab Queues) hiển thị `Ready` và `Unacked` | ![CD2](anh/CD2.png) |

---

## Phần 4: Bảng Phá thử (PT1–PT4)

| Mã | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` | Trước BT1: API trả 202, worker lỗi. Sau BT1: API trả 400 | Sau khi thêm kiểm tra đầu vào (BT1): API trả `400 Bad Request` (`studentId va answerText la bat buoc.`). Nếu bỏ kiểm tra đầu vào: API vẫn 202, thông điệp vào hàng đợi, worker lỗi/kẹt `Unacked 1` nếu không ack | Kiểm tra dữ liệu hợp lệ ở cổng vào API giúp chặn job lỗi trước khi vào hàng đợi | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi `POST /api/submissions` | API không kết nối được broker, báo lỗi 500 | API trả `500 Internal Server Error` (`BrokerUnreachableException`) | Dù đã tách rời thời gian với worker, API vẫn phụ thuộc vào RabbitMQ broker để đẩy việc | ![PT2](anh/PT2.png) |
| **PT3** | Tắt `Grading.Worker` W1 giữa lúc đang chấm (chưa ack), bật worker W2 | Tin nhắn quay lại hàng đợi và W2 nhận chấm lại | `Unacked = 1` chuyển về `Ready = 1` ngay khi W1 tắt; W2 nhận lại job với log `GIAO LAI` và chấm xong (`BasicAckAsync`) | Nhờ `autoAck: false`, broker chỉ xóa thông điệp khi có `BasicAckAsync` (at-least-once) | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| **PT4** | Tắt hết `Grading.Worker`, nộp 3 bài, sau đó bật lại worker | API vẫn trả 202, hàng đợi giữ 3 bài (`Ready = 3`), bật lại sẽ chấm hết | 3 lần POST trả `202 Accepted`; tab Queues hiện `Ready = 3, Unacked = 0`; bật worker lại thì chấm lần lượt cả 3 bài và về `Ready = 0` | Hàng đợi `durable: true` + `Persistent = true` tách rời thời gian giữa producer và consumer | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |
| **PT5** | Gửi JSON hỏng cú pháp `{ abc` tới `POST /api/submissions` | Minimal API từ chối ngay ở bước đọc body | API trả `400 Bad Request`, không tạo `submissionId`, không đẩy vào hàng đợi | Lỗi cú pháp JSON được ASP.NET Core chặn trước khi vào handler | — |

---

## Phần 5: Hướng dẫn chạy thử hệ thống (4 project)

1. **Bật RabbitMQ:**
   ```powershell
   docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
   ```
2. **Chạy TaskQueueDemo (`MessageSender` + `TaskProcessor`):**
   ```powershell
   cd TaskQueueDemo
   dotnet run --project src/TaskProcessor
   dotnet run --project src/MessageSender -- 5
   ```
3. **Chạy EduSubmit (`Submission.Api` + `Grading.Worker`):**
   ```powershell
   dotnet run --project src/Submission.Api
   $env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker
   ```


# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service

- **Họ và tên:** Trần Quang Dự
- **MSSV:** `dtc245200214`
- **Lớp:** `CNTT K23C` — Trường Đại học Công Nghệ Thông Tin và Truyền Thông
- **Nền tảng & thư viện:** `.NET 10`, RabbitMQ (`rabbitmq:3-management`), `RabbitMQ.Client` `7.2.2`

## Tổng quan kiến trúc và cơ chế
- **Hàng đợi bền vững (`durable: true`) & tin nhắn bền vững (`Persistent = true`):** Đảm bảo hàng đợi và thông điệp không bị mất khi broker khởi động lại.
- **Điều phối tải (`BasicQos`):** Giới hạn số lượng tin nhắn chưa xác nhận (`prefetchCount`) trên mỗi consumer để phân phối công bằng.
- **Xác nhận tin nhắn thủ công (`autoAck: false`):** Xử lý rõ ràng `BasicAckAsync` khi hoàn tất và `BasicNackAsync` (`requeue: true` cho lỗi tạm thời, `requeue: false` cho thông điệp hỏng/không hợp lệ).
- **Hai solution thực hành:**
  1. `TaskQueueDemo` (PI 6.2): `Messaging.Contracts` (`demo.task.queue`, `TaskMessage`), `MessageSender`, `TaskProcessor`.
  2. `AsyncQueueSubmissionSystem` (PI 6.3): `EduSubmit.Contracts` (`edusubmit.grading.queue`, `SubmissionJob`), `Submission.Api` (`POST /api/submissions` trả về `202 Accepted`), `Grading.Worker`.

## Ảnh minh chứng các bước thực hiện

### PI 6.2 — `TaskQueueDemo`
1. **Khởi tạo solution, hợp đồng `TaskMessage` & `QueueNames` và build thành công:**
   - File minh chứng: `Screenshot 2026-12-17 160148.png`
   - Nội dung xác nhận: Định nghĩa `QueueNames.TaskQueue = "demo.task.queue"` và `TaskMessage`; các commit `Bai6 - B2: tao solution`, `Bai6 - B3: hop dong TaskMessage va QueueNames` đẩy lên `main`; `dotnet build` báo `Build succeeded in 3.4s`.
2. **`MessageSender` gửi tin nhắn bền vững (`Persistent = true`) và commit:**
   - File minh chứng: `Screenshot 2026-12-17 161525.png` và `image_561826.png`
   - Nội dung xác nhận: Cấu hình `MessageId` và `Persistent = true` khi publish; `MessageSender` gửi `TASK-0001` đến `TASK-0005` (`uu tien 1`, `107 byte`); commit `Bai6 - B4: MessageSender gui viec` đẩy lên nhánh `main` (`[main 857abdf]`).
3. **`TaskProcessor` (`W1`) tiêu thụ hàng đợi, xử lý và gửi `ack`:**
   - File minh chứng: `Screenshot 2026-12-17 162115.png`
   - Nội dung xác nhận: `QueueWorker` build thành công (`Build succeeded in 2.1s`), nhận lần lượt `TASK-0001` đến `TASK-0005` (mỗi việc `2s`), gửi `ack` và cập nhật `Tong da xu ly: 1` → `5`.

### PI 6.3 — `AsyncQueueSubmissionSystem`
4. **Hợp đồng `SubmissionJob` & `QueueNames` và build solution:**
   - File minh chứng: `Screenshot 2026-12-17 163008.jpg`
   - Nội dung xác nhận: Định nghĩa `SubmissionJob` và `QueueNames.SubmissionQueue = "edusubmit.grading.queue"`; `dotnet build` build thành công cả 3 dự án `EduSubmit.Contracts`, `Grading.Worker`, `Submission.Api` trên `.NET 10.0`.
5. **Hoàn thiện `GradingWorker`, đồng bộ repo và chạy `Submission.Api` (`http://localhost:5162`):**
   - File minh chứng: `Screenshot 2026-12-17 163411.png` và `image_880aa1.png`
   - Nội dung xác nhận: `GradingWorker` sử dụng `autoAck: false` và `BasicConsumeAsync`; `Submission.Api` khởi động thành công và lắng nghe tại `http://localhost:5162`.
6. **`Grading.Worker` chấm bài bất đồng bộ và đẩy commit `Bai6 - E4` lên GitHub:**
   - File minh chứng: `image_881123.png` và `image_8811a5.png`
   - Nội dung xác nhận: `Grading.Worker` chấm các bài nộp như `SUB-BB78B125` và `SUB-F13D3E74` trong `2s` và gửi `ack`; commit `Bai6 - E4: Submission.Api 202 va Grading.Worker` (`[main d717a84]`) được đẩy lên `origin/main` với trạng thái `nothing to commit, working tree clean`.

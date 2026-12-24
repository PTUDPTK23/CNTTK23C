# AsyncQueueSubmissionSystem — EduSubmit Chấm Bài Nền (Bài 6, Phần 3)

## 1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- Trong Bài 5 (đồng bộ), `Submission.GrpcApi` gọi `Grading.GrpcService` và chờ chấm xong mới trả `200 OK`, khiến người dùng phải chờ và mất bài nếu dịch vụ chấm tắt (`503`).
- Ở Bài 6 (bất đồng bộ), `Submission.Api` chỉ làm 3 việc: cấp `submissionId`, đẩy `GradingJobMessage` vào hàng đợi `edusubmit.grading.jobs`, rồi trả ngay **`202 Accepted`** kèm `status: "Processing"` và `statusUrl` sau vài mili giây. Việc chấm bài mất nhiều giây được chuyển sang tiến trình nền `Grading.Worker`.

## 2. Luồng 5 bước xử lý bất đồng bộ
```text
[1] Máy khách ──POST /api/submissions──▶ [Submission.Api :5000]
                                                │
[2] Máy khách ◀─202 Accepted + statusUrl────────┤
                                                ▼ [3] BasicPublishAsync (JSON, Persistent=true)
                                       [RabbitMQ :5672]
                                       queue: edusubmit.grading.jobs
                                                │
                                                ▼ [4] deliver (autoAck: false, prefetch: 1)
                                       [Grading.Worker] (chấm 2s)
                                                │
                                                ▼ [5] BasicAckAsync sau khi chấm xong
```

## 3. Ý nghĩa `Ready` / `Unacked` và thí nghiệm BT3 (tắt worker trước khi `ack`)
- **`Ready`**: Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào.
- **`Unacked`**: Số thông điệp broker đã giao cho một worker đang xử lý nhưng chưa nhận được `BasicAckAsync`.
- **Thí nghiệm BT3 (chạy thực tế với `GRADING_DELAY_SECONDS=8`)**:
  1. Gửi bài `#1001` cho `W1` đang chạy chậm (8s): `rabbitmqctl list_queues` hiển thị `edusubmit.grading.jobs Ready=0, Unacked=1`.
  2. Tắt nóng `W1` (`kill -9`) trước khi kịp `BasicAckAsync`: kết nối TCP đóng, broker chuyển thông điệp về `Ready=1, Unacked=0`.
  3. Bật `W2`: ngay lập tức nhận lại `#1001` với cờ **`GIAO LAI`** (`ea.Redelivered = true`), chấm xong và gửi `BasicAckAsync` thành công.

## 4. BT1 — Thêm `Priority` và kiểm tra đầu vào
- Thêm `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts` để giữ tương thích mặc định.
- `Submission.Api` kiểm tra:
  - Thiếu `studentId` hoặc `answerText` -> `400 Bad Request` (`"studentId va answerText la bat buoc."`).
  - `priority` ngoài `1..3` (ví dụ `priority = 9`) -> `400 Bad Request` (`"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."`).
- `Grading.Worker` nhận và in rõ `priority` trong log: `[W2] Nhan #1002 (priority=3), cham 2s...`.

## 5. BT2 — Chạy 3 `Grading.Worker` cùng lúc với 10 bài nộp
Kết quả chạy thực tế trên 4 cửa sổ Terminal (`Submission.Api` + `W1`, `W2`, `W3`, `prefetchCount: 1`, `GRADING_DELAY_SECONDS=2`):

| Worker | Danh sách bài đã chấm (`submissionId`) | Số bài |
| :--- | :--- | :---: |
| **W1** | `1001`, `1004`, `1007`, `1010` | 4 |
| **W2** | `1002` (`priority=3`), `1005`, `1008` | 3 |
| **W3** | `1003`, `1006`, `1009` | 3 |
| **Tổng** | **Không bài nào trùng, không bài nào sót** | **10** |

**Giải thích**: Cả 3 worker cùng lắng nghe hàng đợi `edusubmit.grading.jobs` với `prefetchCount = 1` (mô hình *competing consumers*). RabbitMQ phát từng thông điệp cho worker đang rảnh tiếp theo, nên mỗi bài chỉ có đúng 1 worker nhận và thời gian chấm 10 bài giảm từ ~20s (1 worker) xuống ~8s (3 worker) mà không cần sửa `Submission.Api`.

## 6. BT4 — `Notification.Worker` nghe cùng hàng đợi
- **Kết quả chạy thực tế**: Khi chạy song song `Grading.Worker` (`W1`) và `Notification.Worker` cùng `BasicConsumeAsync` trên hàng đợi `edusubmit.grading.jobs` rồi gửi 4 bài (`1001`–`1004`):
  - `Grading.Worker` chỉ nhận được bài `1002`.
  - `Notification.Worker` nhận mất `1003`, `1004` (`[Notification] Ghi nhat ky: submission 1003 cua SV103`), khiến các bài này bị `ack` và xóa khỏi hàng đợi dù **chưa được chấm điểm**.
- **Nguyên nhân & Đề xuất cách sửa**: Một hàng đợi đơn chỉ thực hiện chia việc (*competing consumers*), mỗi thông điệp chỉ đi tới **một** consumer. Để vừa chấm bài vừa gửi thông báo/ghi nhật ký cho **cùng một sự kiện**, cần chuyển sang mô hình **Pub/Sub dùng `fanout` exchange** (Bài 7): mỗi dịch vụ (`Notification`, `AuditLog`) có một **hàng đợi riêng** bind vào cùng một exchange để nhận bản sao độc lập.

## 7. Bảng phá thử (Dự đoán trước — Chạy sau)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| `POST` thiếu `answerText` | Trước khi kiểm tra đầu vào: API vẫn nhận `202` nhưng worker gặp lỗi chuỗi rỗng/null; sau khi bật kiểm tra BT1: API chặn ngay với `400` | Trước kiểm tra: `202` rồi worker ném ngoại lệ / từ chối trước `ack`. Sau khi thêm kiểm tra BT1: `400 Bad Request` (`"studentId va answerText la bat buoc."`) | Không kiểm tra đầu vào ở API sẽ đẩy rác vào hàng đợi; kiểm tra sớm ở cửa vào giúp chặn ngay với `400` |
| `POST` JSON hỏng `{ abc` | Minimal API từ chối giải mã JSON và trả lỗi `400`, không đẩy gì vào RabbitMQ | `400 Bad Request`, hàng đợi `Ready = 0` | ASP.NET Core từ chối ngay ở bước bind body trước khi vào handler |
| Tắt RabbitMQ rồi `POST /api/submissions` | API không kết nối được tới broker nên báo lỗi `500` | `500 Internal Server Error` (`BrokerUnreachableException`) | Đổi sang hàng đợi thì sự phụ thuộc chuyển từ service chấm sang message broker |
| `POST` với `priority = 9` (ngoài `1..3`) | API từ chối bằng `400 Bad Request`, không đẩy vào hàng đợi | `400 Bad Request` (`"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."`) | Validation ở `Submission.Api` bảo vệ hợp đồng mức ưu tiên `1..3` |
| Đổi tên `GradingQueue` ở `Grading.Worker` | Worker không nhận được bài mới dù API vẫn trả `202` | Worker chờ mãi; trên `15672` xuất hiện 2 hàng đợi khác tên nhau | `QueueDeclareAsync` tự tạo hàng đợi mới nếu gõ khác tên |

# TaskQueueDemo — RabbitMQ & Worker Service (Bài 6, Phần 2)

## Kiến trúc
- **Messaging.Contracts**: Khai báo hằng `QueueNames.TaskQueue = "demo.task.queue"` và record `TaskMessage`.
- **MessageSender (Producer)**: Tạo kết nối TCP (`IConnection`), mở kênh (`IChannel`), khai báo hàng đợi `durable: true`, tuần tự hóa JSON -> UTF-8 byte và `BasicPublishAsync` với `Persistent = true`.
- **TaskProcessor (Worker Service)**: `BackgroundService` dùng `IConnection` singleton (`AutomaticRecoveryEnabled = true`), đặt `BasicQosAsync(prefetchCount: 1)`, nhận qua `AsyncEventingBasicConsumer` với `autoAck: false`:
  - Xử lý xong -> `BasicAckAsync`.
  - Lỗi tạm thời (`tam-thoi`, `!ea.Redelivered`) -> `BasicNackAsync(..., requeue: true)`.
  - Thông điệp JSON hỏng -> `BasicNackAsync(..., requeue: false)`.

## Bảng phá thử (Dự đoán trước — Chạy sau)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Đặt `autoAck: true`, tắt worker khi đang xử lý | Broker xóa thông điệp ngay khi giao nên tắt worker sẽ mất việc | Thông điệp MẤT (`demo.task.queue` từ `3 0` tụt về `0 0`) | Với `autoAck: true`, RabbitMQ coi như đã xong ngay lúc đẩy xuống TCP |
| Quên gọi `BasicAckAsync` | Broker giữ thông điệp ở trạng thái `Unacked`, đóng kênh mới quay lại `Ready` | `edusubmit.grading.jobs 0 1`; sau khi đóng kênh về `1 0` | Kênh vẫn mở nên broker chờ xác nhận `ack` từ consumer |
| Bên nhận gõ sai tên hàng đợi | Không báo lỗi nhưng worker không nhận được việc | Không lỗi; worker chờ mãi; xuất hiện 2 hàng đợi (`edusubmit.grading.jobs` và `edusubmit.grading.jobs.wrong`) | `QueueDeclareAsync` tự tạo mới hàng đợi nếu tên chưa tồn tại |
| Khai báo lại cùng tên với `durable: false` | Broker từ chối vì tham số không khớp hàng đợi cũ | `OperationInterruptedException: code=406 PRECONDITION_FAILED` | Cùng một tên hàng đợi phải khai báo trùng khớp các thuộc tính |
| Gửi thông điệp JSON hỏng (`{ day-khong-phai-json`) | Worker không giải mã được JSON nên từ chối bỏ khỏi hàng đợi | `[W1] Thong diep hong, tu choi (nack, requeue=false)` | Nếu `requeue: true` cho JSON hỏng sẽ tạo vòng lặp vô hạn nên phải bỏ |
| Tắt RabbitMQ rồi chạy `MessageSender` | Không kết nối được tới cổng `5672` và ném ngoại lệ | `BrokerUnreachableException` (`SocketException 61: Connection refused`) | Producer phụ thuộc vào broker đang chạy để gửi việc |

# Ảnh minh chứng 10 yêu cầu

Thư mục này gồm 10 ảnh PNG dạng ảnh chụp màn hình mã nguồn và terminal, không có chú thích hay nhãn bổ sung. Nội dung được tạo từ mã nguồn thực tế trong solution và kết quả các lần chạy kiểm thử với RabbitMQ.

| Ảnh | Yêu cầu | Nội dung |
|---|---|---|
| `yeu-cau-01-proto.png` | 1 | `Protos/water.proto`: RPC `RequestWater`, request `location`/`bottles`, reply `ticket_code`. |
| `yeu-cau-02-server-grpc.png` | 2 | `Server.csproj` sinh mã từ `.proto`; `Program.cs` có `AddGrpc()`, `MapGrpcService`; lớp `WaterDeliveryService` kế thừa `WaterDelivery.WaterDeliveryBase`. |
| `yeu-cau-03-client.png` | 3 | `Client/Program.cs` nhận tham số/nhập tay, gọi `RequestWater` và in mã phiếu; kết quả chạy client. |
| `yeu-cau-04-validate.png` | 4 | Code validate địa điểm rỗng/khoảng trắng hoặc số bình `< 1` trả `InvalidArgument`; kết quả chạy client với dữ liệu sai. |
| `yeu-cau-05-ticket-json.png` | 5 | Code sinh mã phiếu, tạo JSON và trả đúng mã trong `WaterReply`; kết quả client và worker nhận cùng mã phiếu. |
| `yeu-cau-06-rabbitmq-publish.png` | 6 | Code khai báo queue `office.water`, gửi qua default exchange (`""`) với routing key `office.water`, bật publisher confirm và chờ gửi xong. |
| `yeu-cau-07-worker-consumer.png` | 7 | Code Worker kết nối RabbitMQ, khai báo queue cùng thông số, đăng ký `AsyncEventingBasicConsumer`; log Worker khởi động. |
| `yeu-cau-08-worker-print.png` | 8 | Code parse JSON và in một dòng gồm mã phiếu, địa điểm, số bình; kết quả in console của 2 phiếu. |
| `yeu-cau-09-deadline.png` | 9 | Code deadline 3 giây và bắt `RpcException`; kết quả in riêng cho `DeadlineExceeded` và `InvalidArgument`. |
| `yeu-cau-10-ack-reject.png` | 10 | Code `autoAck: false`, ack sau khi in, catch JSON lỗi và reject `requeue=false`; kết quả worker reject JSON lỗi rồi xử lý tiếp phiếu hợp lệ. |

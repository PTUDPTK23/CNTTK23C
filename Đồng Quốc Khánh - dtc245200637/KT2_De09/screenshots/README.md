# Minh chứng chạy thực tế - KT2 Đề 09 (Chuẩn bị phòng thi)

Ảnh chụp lúc 14:58 ngày 31/12/2026, từ lần chạy thật Worker, Server gRPC, Client và RabbitMQ trên `localhost`. Mỗi ảnh ghi yêu cầu, mã nguồn liên quan và kết quả chạy.

| Ảnh | Yêu cầu | Nội dung |
|---|---|---|
| `YC01_proto.png` | 1 | `Protos/exam_room.proto`: RPC unary `PrepareExamRoom`, request `room_code` + `desk_count`, reply `ticket_id` |
| `YC02_server_grpc.png` | 2 | `Server.csproj` (`GrpcServices="Server"`), lớp kế thừa lớp cơ sở, `AddGrpc`, `MapGrpcService`, log Server |
| `YC03_client_console.png` | 3 | `Client.csproj` (`GrpcServices="Client"`), `Program.cs`, lần chạy `P101 24` in mã phiếu |
| `YC04_validation.png` | 4 | Kiểm tra dữ liệu trước khi gửi RabbitMQ; lỗi `InvalidArgument` cho số bàn 0 và mã phòng rỗng |
| `YC05_ticket_json.png` | 5 | Sinh mã phiếu `Guid`, JSON 3 trường, mã phiếu trả về khớp mã phiếu Worker in |
| `YC06_rabbit_queue.png` | 6 | `RabbitPublisher.cs`, log "Đã gửi phiếu... vào hàng đợi exam.rooms", hàng đợi `ready=0 consumers=1` |
| `YC07_worker_independent.png` | 7 | Worker độc lập, bật trước Server, kết nối RabbitMQ thành công |
| `YC08_worker_log.png` | 8 | Mỗi phiếu một dòng log gồm mã phiếu, mã phòng, số bàn |
| `YC09_deadline.png` | 9 | Deadline 3 giây: `DeadlineExceeded` khi Server chờ gửi quá hạn, `InvalidArgument` khi dữ liệu sai |
| `YC10_ack_nack.png` | 10 | `autoAck: false`, ack sau khi in, JSON sai cú pháp/thiếu dữ liệu bị `nack requeue=false`, Worker vẫn nhận phiếu kế tiếp |

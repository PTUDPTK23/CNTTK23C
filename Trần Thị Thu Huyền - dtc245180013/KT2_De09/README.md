# Bài kiểm tra số 2 — Mã đề 09: Chuẩn bị phòng thi

- **Sinh viên:** Trần Thị Thu Huyền
- **MSSV:** `dtc245180013`
- **Học phần:** Phát triển ứng dụng phân tán (CNTT K23C)

## Cấu trúc solution

- `Protos/ticket.proto`: Hợp đồng gRPC dùng chung (`PrepareExamRoom`).
- `Server/`: Dịch vụ gRPC (`http://localhost:5055`) kiểm tra dữ liệu, sinh mã phiếu và gửi thông điệp JSON lên RabbitMQ hàng đợi `exam.rooms` qua default exchange.
- `Client/`: Ứng dụng console nhận `<RoomCode> <DeskCount>` từ dòng lệnh, gọi `PrepareExamRoom` qua client stub và hiển thị mã phiếu.
- `Worker/`: Ứng dụng chạy độc lập, tự khai báo và lắng nghe hàng đợi `exam.rooms` trên RabbitMQ, giải mã JSON và ghi 1 dòng thông báo ra console.

## Hướng dẫn build và chạy

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Mở 3 cửa sổ Terminal (yêu cầu RabbitMQ đang chạy trên `localhost:5672`):

```powershell
# Terminal 1 - Khởi động Worker trước Server
dotnet run --project Worker

# Terminal 2 - Khởi động Server gRPC
dotnet run --project Server

# Terminal 3 - Chạy Client kiểm thử
dotnet run --project Client -- P201 30
dotnet run --project Client -- "   " 30
dotnet run --project Client -- P201 0
```

---

## Minh chứng thực hiện từng ý

### Ý 1: Định nghĩa RPC unary `PrepareExamRoom` trong tệp `.proto` dùng chung
- Tệp `Protos/ticket.proto` khai báo `service TicketService` với `rpc PrepareExamRoom (TicketRequest) returns (TicketReply)`, gồm `room_code` (chuỗi), `desk_count` (số nguyên) và `ticket_id` (chuỗi).

![Ý 1 - Hợp đồng ticket.proto](images/y1_proto.png)

### Ý 2: Cấu hình Server sinh lớp cơ sở, kế thừa dịch vụ, đăng ký và ánh xạ gRPC
- `Server/Server.csproj` cấu hình `<Protobuf Include="..\Protos\ticket.proto" GrpcServices="Server" />`.
- `Server/Program.cs` đăng ký `AddGrpc()`, ánh xạ `MapGrpcService<TicketGrpcService>()` và khai báo `TicketGrpcService : TicketService.TicketServiceBase`.

![Ý 2 - Cấu hình Server.csproj](images/y2_server_csproj.png)

![Ý 2 - Lớp dịch vụ kế thừa TicketServiceBase](images/y2_server_service.png)

### Ý 3: Ứng dụng console Client nhận tham số dòng lệnh, gọi gRPC và hiển thị mã phiếu
- `Client/Program.cs` đọc `<RoomCode>` và `<DeskCount>` từ `args`, tạo `GrpcChannel` và `TicketService.TicketServiceClient`, gọi `PrepareExamRoomAsync` và hiển thị mã phiếu nhận được.

![Ý 3 - Code Client/Program.cs](images/y3_client.png)

### Ý 4 & Ý 5: Kiểm tra dữ liệu `InvalidArgument`, sinh mã phiếu và tạo thông điệp JSON
- Tại `TicketGrpcService.PrepareExamRoom` (`Server/Program.cs`): nếu `RoomCode` trống/khoảng trắng hoặc `DeskCount < 1` thì ném `RpcException` với `StatusCode.InvalidArgument` trước khi gửi thông điệp.
- Với yêu cầu hợp lệ: sinh `ticketId`, tạo `TicketMessage` (chuyển sang JSON bằng `JsonSerializer.Serialize`) và trả chính `ticketId` đó về cho Client.

![Ý 4 & Ý 5 - Kiểm tra InvalidArgument và sinh mã phiếu](images/y4_y5_validate_ticket.png)

### Ý 6: Khai báo hàng đợi `exam.rooms`, gửi qua default exchange và chỉ trả phản hồi sau khi gửi xong
- `RabbitMqPublisher.PublishAsync` khai báo hàng đợi `exam.rooms`, chuyển `TicketMessage` sang JSON và gọi `BasicPublishAsync` với `exchange: string.Empty` (default exchange) và `routingKey: QueueName`.

![Ý 6 - Khai báo exam.rooms và gửi qua default exchange](images/y6_publish.png)

### Ý 7: Worker chạy độc lập, kết nối RabbitMQ, khai báo và lắng nghe `exam.rooms`
- `Worker/Program.cs` chạy độc lập với `BackgroundService`, kết nối RabbitMQ trên `localhost`, chủ động gọi `QueueDeclareAsync` trên `exam.rooms` nên có thể khởi động trước Server gRPC.

![Ý 7 - Worker kết nối RabbitMQ và khai báo exam.rooms](images/y7_worker.png)

### Ý 8 & Kết quả chạy thực tế toàn hệ thống (Worker, Server gRPC, Client)
- Consumer trong `Worker` giải mã nội dung JSON và ghi 1 dòng ra console cho mỗi phiếu gồm mã phiếu, mã phòng và số bàn: `[TICKET] 2B01CDED | RoomCode=P201 | DeskCount=30` (trùng khớp mã phiếu `2B01CDED` trả về tại Client).

![Ý 8 - Kết quả chạy thực tế Worker, Server và Client](images/y3_y6_y7_y8_run_demo.jpg)

---

## Phần nâng cao

### Ý 9: Đặt deadline 3 giây tại Client và phân biệt `DeadlineExceeded` với `InvalidArgument`
- Tại `Client/Program.cs`, lời gọi `PrepareExamRoomAsync` đặt `deadline: DateTime.UtcNow.AddSeconds(3)`.
- Khi bắt `RpcException`, phân biệt rõ `StatusCode.DeadlineExceeded` (lỗi hết hạn quá 3 giây) với `StatusCode.InvalidArgument` (lỗi dữ liệu không hợp lệ).

![Ý 9 - Deadline 3 giây và phân biệt RpcException](images/y9_deadline.png)

### Ý 10: Tắt `auto-ack`, chỉ `ack` sau khi ghi xong và từ chối JSON sai cú pháp với `requeue=false`
- Tại `Worker/Program.cs`, đặt `autoAck: false` trong `BasicConsumeAsync`.
- Với phiếu hợp lệ: chỉ gọi `BasicAckAsync(ea.DeliveryTag, multiple: false)` sau khi đã ghi xong ra console.
- Với JSON sai cú pháp: bắt `JsonException` và gọi `BasicRejectAsync(ea.DeliveryTag, requeue: false)` để bỏ qua thông điệp lỗi và tiếp tục nhận các phiếu hợp lệ kế tiếp.

![Ý 10 - Tắt auto-ack và xử lý JSON sai cú pháp](images/y10_manual_ack.png)

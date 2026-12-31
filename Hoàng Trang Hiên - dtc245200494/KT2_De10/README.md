# Bài kiểm tra số 2 — Mã đề 10: Giao nước uống

- **Học phần:** Phát triển ứng dụng phân tán
- **Lớp:** CNTT K23C
- **Sinh viên:** Hoàng Trang Hiên
- **MSSV:** `dtc245200494`
- **Mã đề:** `De10`

## Kiến trúc và cấu trúc Solution

Hệ thống gồm 3 project độc lập và 1 tệp hợp đồng `.proto` dùng chung trong [Test02Starter.slnx](Test02Starter.slnx):

```text
KT2_De10/
├── Test02Starter.slnx
├── Protos/
│   └── water.proto                        # Hợp đồng gRPC dùng chung (unary RPC RequestWater)
├── Server/
│   ├── Server.csproj                      # Sinh mã server stub từ ../Protos/water.proto
│   ├── Program.cs                         # Cấu hình Kestrel HTTP/2 (localhost:5150), AddGrpc & MapGrpcService
│   ├── Models/WaterOrderMessage.cs        # Mô hình thông điệp JSON
│   ├── Messaging/RabbitMqPublisher.cs     # Khai báo queue office.water & publish với publisher confirms
│   └── Services/WaterDeliveryService.cs   # Xử lý RPC RequestWater, kiểm tra đầu vào, sinh mã phiếu
├── Client/
│   ├── Client.csproj                      # Sinh mã client stub từ ../Protos/water.proto
│   └── Program.cs                         # Nhận địa điểm & số bình, đặt deadline 3s, phân biệt RpcException
└── Worker/
    ├── Worker.csproj
    ├── Program.cs                         # Generic Host chạy WaterOrderWorker độc lập
    ├── Models/WaterOrderMessage.cs        # Mô hình giải mã JSON
    └── WaterOrderWorker.cs                # Khai báo office.water, consume (autoAck: false), ack/reject
```

## Tóm tắt các yêu cầu đã hoàn thành (10/10)

1. **Hợp đồng `.proto` dùng chung:** Định nghĩa unary RPC `RequestWater(location: string, bottles: int32) -> (ticket_id: string)` trong `Protos/water.proto`.
2. **Dịch vụ gRPC (`Server`):** Cấu hình sinh lớp cơ sở `WaterService.WaterServiceBase`, tạo `WaterDeliveryService`, đăng ký `AddGrpc()` và ánh xạ `MapGrpcService<WaterDeliveryService>()`.
3. **Ứng dụng máy khách (`Client`):** Nhận địa điểm giao và số bình từ tham số dòng lệnh (hoặc nhập trực tiếp từ bàn phím), gọi `RequestWater` qua `WaterService.WaterServiceClient` và hiển thị mã phiếu nhận được.
4. **Kiểm tra dữ liệu tại máy chủ:** Từ chối với mã gRPC `InvalidArgument` trước khi gửi RabbitMQ nếu địa điểm giao trống/chỉ chứa khoảng trắng hoặc số bình `< 1`.
5. **Sinh mã phiếu & đóng gói JSON:** Yêu cầu hợp lệ được cấp mã phiếu `Guid` mới, tạo thông điệp JSON gồm `TicketId`, `Location`, `Bottles` và trả chính mã phiếu này trong phản hồi gRPC.
6. **Gửi thông điệp RabbitMQ:** Khai báo hàng đợi `office.water`, gửi qua default exchange (`""`) với `routingKey = "office.water"` (bật publisher confirmations) và chỉ trả phản hồi thành công sau khi thao tác gửi hoàn tất.
7. **Worker độc lập:** Kết nối RabbitMQ, tự khai báo `office.water` (có thể khởi động trước `Server`) và đăng ký `AsyncEventingBasicConsumer`.
8. **Xử lý phiếu tại Worker:** Giải mã JSON và ghi đúng một dòng ra console gồm mã phiếu, địa điểm giao và số bình.
9. **Nâng cao — Deadline & xử lý lỗi tại Client:** Đặt deadline **3 giây** cho lời gọi `RequestWaterAsync`; bắt `RpcException` và hiển thị thông báo phân biệt rõ `DeadlineExceeded` với `InvalidArgument`.
10. **Nâng cao — Manual Ack & xử lý JSON lỗi tại Worker:** Tắt `autoAck` (`autoAck: false`); chỉ gửi `BasicAckAsync` sau khi ghi console thành công; bắt `JsonException` với JSON sai cú pháp và gọi `BasicRejectAsync(..., requeue: false)` để tiếp tục nhận các phiếu kế tiếp.

## Yêu cầu môi trường

- .NET 10 SDK
- RabbitMQ đang chạy trên `localhost:5672` (tài khoản mặc định `guest`/`guest`)

## Hướng dẫn build và chạy

### 1. Restore và build solution

```bash
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

### 2. Chạy các thành phần (3 cửa sổ terminal)

**Terminal 1 — Worker** *(có thể khởi động trước Server)*:

```bash
dotnet run --project Worker --no-build
```

**Terminal 2 — Server gRPC** *(lắng nghe tại `http://localhost:5150`, hỗ trợ đổi cổng qua biến môi trường `GRPC_PORT`)*:

```bash
dotnet run --project Server --no-build
```

**Terminal 3 — Client** *(truyền tham số dòng lệnh hoặc bỏ trống để nhập tay)*:

```bash
dotnet run --project Client --no-build -- "Tòa A - Phòng 301" 5
```

## Hướng dẫn kiểm thử nhanh

- **Dữ liệu không hợp lệ (`InvalidArgument`):**

```bash
dotnet run --project Client --no-build -- "" 3
dotnet run --project Client --no-build -- "   " 3
dotnet run --project Client --no-build -- "Phòng 101" 0
dotnet run --project Client --no-build -- "Phòng 101" -2
```

- **Hết thời hạn 3 giây (`DeadlineExceeded`):**

```bash
python3 -c 'import socket,time; s=socket.socket(); s.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1); s.bind(("127.0.0.1",5199)); s.listen(1); c,_=s.accept(); time.sleep(5); c.close(); s.close()' &
sleep 0.5
dotnet run --project Client --no-build -- "Phòng D5" 4 "http://localhost:5199"
```

- **JSON sai cú pháp (`autoAck: false`, `requeue: false`):**

```bash
curl -u guest:guest -H "content-type:application/json" -X POST \
  http://localhost:15672/api/exchanges/%2f/amq.default/publish \
  -d '{"properties":{},"routing_key":"office.water","payload":"{broken json!","payload_encoding":"string"}'

dotnet run --project Client --no-build -- "Phòng thí nghiệm C4" 10
```

## Kết quả kiểm thử (Ảnh minh chứng)

### 1. Luồng hợp lệ End-to-End (Yêu cầu 1–8)
Worker khởi động trước Server, lắng nghe `office.water`; Client gửi yêu cầu và nhận mã phiếu trùng khớp với thông điệp Worker in ra:

![Luồng hợp lệ Client - Server - Worker](images/01-valid-flow.png)

### 2. Kiểm thử dữ liệu không hợp lệ `InvalidArgument` (Yêu cầu 4, 9)
Địa điểm rỗng, chỉ chứa khoảng trắng hoặc số bình `< 1` bị Server trả lỗi `InvalidArgument` trước khi gửi lên RabbitMQ (Worker không nhận thêm tin nhắn):

![Kiểm thử InvalidArgument](images/02-invalid-argument.jpg)

### 3. Kiểm thử Deadline 3 giây (`DeadlineExceeded`) và JSON sai cú pháp với `autoAck: false`, `requeue: false` (Yêu cầu 9, 10)
Client phân biệt rõ lỗi quá hạn 3 giây (`DeadlineExceeded`) với `InvalidArgument`; Worker bắt lỗi JSON sai cú pháp, từ chối với `requeue=false` và tiếp tục xử lý phiếu hợp lệ kế tiếp bình thường:

![Kiểm thử DeadlineExceeded và JSON sai cú pháp](images/03-deadline-and-malformed-json.png)

### 4. Trạng thái hàng đợi `office.water` trên RabbitMQ Management UI (Yêu cầu 6, 7, 10)
Hàng đợi `office.water` (`durable`, `running`) có `Ready = 0`, `Unacked = 0`, `Total = 0` sau khi xử lý xong các phiếu hợp lệ và từ chối thông điệp JSON lỗi với `requeue=false`:

![Hàng đợi office.water trên RabbitMQ](images/04-rabbitmq-queue.jpg)

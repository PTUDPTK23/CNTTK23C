# Bài kiểm tra số 2 — Mã đề 10: Giao nước uống

Giải nén toàn bộ gói rồi mở `Test02Starter.slnx`. Solution gồm 3 project (`Server`, `Client`, `Worker`) và tệp hợp đồng gRPC dùng chung `water.proto`.

## Yêu cầu môi trường

- .NET 10 SDK
- RabbitMQ đang chạy trên `localhost`
- NuGet sử dụng thư mục `offline-feed` đi kèm (đã cấu hình trong `NuGet.Config`)

## Cấu trúc solution

- `water.proto`: Hợp đồng gRPC dùng chung (`WaterService.RequestWater`), được tham chiếu tương đối từ cả `Server.csproj` và `Client.csproj`.
- `Server/`: gRPC server chạy trên `http://localhost:5000` (HTTP/2).
  - Validate `location` (không rỗng/khoảng trắng) và `quantity >= 1`, sai trả `InvalidArgument`.
  - Sinh mã phiếu `W-XXXXXXXX`, tạo JSON và gửi vào queue `office.water` (`durable: true`) qua default exchange bằng `RabbitMQ.Client 7.1.2` (async API) rồi mới trả reply gRPC.
- `Client/`: Ứng dụng console nhận địa điểm và số bình từ tham số dòng lệnh hoặc nhập tay.
  - Gọi `RequestWater` với `deadline` 3 giây.
  - Bắt `RpcException` phân biệt rõ `DeadlineExceeded` và `InvalidArgument`.
- `Worker/`: Ứng dụng console chạy độc lập, tự khai báo queue `office.water` cùng thông số với Server (có thể khởi động trước Server).
  - Dùng `AsyncEventingBasicConsumer` với `autoAck: false`.
  - Phiếu hợp lệ: in 1 dòng gồm mã phiếu, địa điểm, số bình rồi `BasicAckAsync`.
  - JSON lỗi cú pháp hoặc thiếu trường: bắt lỗi và `BasicRejectAsync(..., requeue: false)` để không bị kẹt.

## Build solution

Trong thư mục `Test02Starter`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

## Thứ tự chạy 3 project

Mở 3 terminal tại thư mục chứa `Test02Starter.slnx` (đảm bảo RabbitMQ đang chạy trên `localhost`):

1. Chạy **Worker** (có thể bật trước hoặc sau Server đều được):
   ```powershell
   dotnet run --project Worker
   ```
2. Chạy **Server**:
   ```powershell
   dotnet run --project Server
   ```
3. Chạy **Client**:
   ```powershell
   dotnet run --project Client -- "Phòng A101" 3
   ```

## Cách test 3 case

1. **Gửi bình thường**:
   ```powershell
   dotnet run --project Client -- "Phòng A101" 3
   ```
   - Client in mã phiếu `W-...`.
   - Server in log đã gửi phiếu.
   - Worker in: `[Worker] Phiếu: W-... | Địa điểm: Phòng A101 | Số bình: 3` và ack.

2. **Gửi sai dữ liệu**:
   ```powershell
   dotnet run --project Client -- "   " 2
   dotnet run --project Client -- "Phòng B202" 0
   ```
   - Client in thông báo `Lỗi dữ liệu (InvalidArgument): ...`.
   - Server trả lỗi trước khi gửi message vào RabbitMQ.

3. **Gửi JSON lỗi vào queue `office.water`**:
   - Vào RabbitMQ Management UI (hoặc publish trực tiếp) gửi chuỗi `{bad json` vào queue `office.water`.
   - Worker bắt `JsonException`, in log lỗi và gọi `BasicRejectAsync(..., requeue: false)`.
   - Gửi lại 1 phiếu hợp lệ từ Client, Worker vẫn nhận và xử lý bình thường.

## Ảnh minh chứng

### Yêu cầu 1 — File `.proto` dùng chung
![Yêu cầu 1 - water.proto](images/yc1-proto.jpg)

### Yêu cầu 2 — Cấu hình Server sinh class từ `.proto` & đăng ký gRPC
![Yêu cầu 2 - Server.csproj và Program.cs](images/yc2-server-grpc.jpg)

### Yêu cầu 3 — Client gọi `RequestWater` và in mã phiếu
![Yêu cầu 3 - Client gửi yêu cầu và nhận mã phiếu](images/yc3-client-request.jpg)

### Yêu cầu 4 — Validate dữ liệu đầu vào trước khi gửi RabbitMQ
![Yêu cầu 4 - Lỗi InvalidArgument](images/yc4-validate.jpg)

### Yêu cầu 5 — Sinh mã phiếu, tạo JSON và trả đúng mã phiếu
![Yêu cầu 5 - Sinh mã phiếu và JSON](images/yc5-ticket-json.jpg)

### Yêu cầu 6 — Khai báo queue `office.water` và publish qua default exchange
![Yêu cầu 6 - QueueDeclareAsync và BasicPublishAsync](images/yc6-rabbitmq-publish.jpg)

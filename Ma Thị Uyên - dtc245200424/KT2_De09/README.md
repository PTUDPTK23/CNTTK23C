# Bài kiểm tra số 2 — Đề 09

Hệ thống gồm 3 project .NET 10: **Client** (gRPC console), **Server** (gRPC + RabbitMQ publisher) và **Worker** (RabbitMQ consumer). Server nhận yêu cầu giao nước qua RPC `RequestWater`, kiểm tra dữ liệu, sinh mã phiếu, gửi JSON vào hàng đợi `office.water`; Worker đọc hàng đợi, in phiếu ra console và ack thủ công.

## Các yêu cầu đã thực hiện

1. `Protos/water.proto`: unary RPC `RequestWater(WaterRequest) returns (WaterReply)`; request có `location` (string) và `bottles` (int32), reply có `ticket_code` (string).
2. Server dùng `Grpc.Tools` sinh lớp cơ sở, `WaterDeliveryService` kế thừa `WaterDelivery.WaterDeliveryBase`, đăng ký `AddGrpc()` và `MapGrpcService<WaterDeliveryService>()`.
3. Client nhận địa điểm và số bình từ tham số dòng lệnh; nếu thiếu thì hỏi nhập tay; gọi `RequestWater` và in mã phiếu.
4. Server trả `InvalidArgument` nếu địa điểm rỗng/chỉ có khoảng trắng hoặc số bình `< 1`, kiểm tra trước khi gửi RabbitMQ.
5. Với yêu cầu hợp lệ, Server sinh mã phiếu mới `W-<guid>`, tạo JSON `{ "ticketCode", "location", "bottles" }` và trả đúng mã phiếu đó trong reply.
6. Server khai báo queue `office.water` (`durable=true, exclusive=false, autoDelete=false`), gửi qua default exchange với routing key `office.water`, bật publisher confirm và chỉ trả reply sau khi gửi xong.
7. Worker chạy độc lập, khai báo queue `office.water` cùng thông số với Server nên có thể khởi động trước Server, rồi đăng ký consumer.
8. Consumer parse JSON và in một dòng gồm mã phiếu, địa điểm, số bình.
9. Client đặt deadline 3 giây; bắt `RpcException` và in thông báo riêng cho `DeadlineExceeded` và `InvalidArgument`.
10. Worker tắt auto-ack; phiếu hợp lệ chỉ ack sau khi in; JSON lỗi cú pháp bị reject với `requeue=false` để worker tiếp tục nhận phiếu kế tiếp.

Toàn bộ code RabbitMQ dùng API async của `RabbitMQ.Client` 7.1.2 (`CreateConnectionAsync`, `CreateChannelAsync`, `BasicPublishAsync`, `AsyncEventingBasicConsumer`, `BasicAckAsync`, `BasicRejectAsync`...).

## Yêu cầu môi trường

- .NET 10 SDK
- RabbitMQ đang chạy trên `localhost:5672` (mặc định `guest` / `guest`); Management plugin (cổng `15672`) dùng để test JSON lỗi.

Kiểm tra nhanh:

```powershell
Test-NetConnection localhost -Port 5672
```

Nếu chưa có RabbitMQ và máy có Docker:

```powershell
docker ps -a --filter "name=rabbitmq"
# Nếu container rabbitmq đã tồn tại và đang stopped:
docker start rabbitmq
# Nếu chưa có thì tạo mới:
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Chờ RabbitMQ khởi động xong (khoảng 30–45 giây) rồi chạy Worker.

## Build

Tại thư mục chứa solution:

```powershell
cd "C:\Users\MyPC\Documents\Test02Starter"
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

NuGet chỉ dùng thư mục `offline-feed` đi kèm, không cần mạng.

## Thứ tự chạy 3 project

Mở 3 cửa sổ PowerShell tại thư mục solution:

**Cửa sổ 1 — Worker** (có thể chạy trước hoặc sau Server):

```powershell
dotnet run --project Worker
```

Thấy `Worker đang chờ phiếu trên hàng đợi office.water...` là sẵn sàng.

**Cửa sổ 2 — Server** (HTTP/2 tại `http://localhost:5000`):

```powershell
dotnet run --project Server
```

**Cửa sổ 3 — Client:**

```powershell
dotnet run --project Client -- "Sảnh A - Tầng 1" 5
```

Không truyền tham số thì Client sẽ hỏi địa điểm và số bình:

```powershell
dotnet run --project Client
```

## Kiểm thử 3 trường hợp

### 1. Gửi bình thường

```powershell
dotnet run --project Client -- "Sảnh A - Tầng 1" 5
```

- Client in `Mã phiếu: W-...`.
- Worker in `Phiếu W-... | Địa điểm: Sảnh A - Tầng 1 | Số bình: 5` (cùng mã phiếu).

### 2. Gửi sai dữ liệu

```powershell
dotnet run --project Client -- "   " 5
dotnet run --project Client -- "Sảnh A" 0
```

- Client in lỗi `InvalidArgument` (địa điểm trống hoặc số bình < 1).
- Không có thông điệp nào được gửi vào RabbitMQ nên Worker không in thêm.

### 3. Gửi JSON lỗi vào queue

Giữ Worker đang chạy, gửi thông điệp lỗi cú pháp trực tiếp vào `office.water` qua RabbitMQ Management `http://localhost:15672` (`guest` / `guest`): **Queues** → `office.water` → **Publish message** → payload `{bad json` (routing key `office.water`) → **Publish message**.

Hoặc dùng PowerShell:

```powershell
$headers = @{ Authorization = "Basic " + [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("guest:guest")) }
$body = @{ properties = @{}; routing_key = "office.water"; payload = "{bad json"; payload_encoding = "string" } | ConvertTo-Json -Compress
Invoke-RestMethod -Method Post -Uri "http://localhost:15672/api/exchanges/%2F/amq.default/publish" -Headers $headers -ContentType "application/json" -Body $body
```

- Worker in `[Lỗi] JSON không hợp lệ: ... -> reject (requeue=false).`
- Thông điệp lỗi bị loại khỏi queue, Worker không bị kẹt; gửi tiếp yêu cầu hợp lệ ở mục 1 sẽ thấy Worker xử lý bình thường.

### (Tùy chọn) Kiểm tra deadline 3 giây

Dừng Server rồi chạy Client sẽ nhận lỗi kết nối (`Unavailable`), không phải `DeadlineExceeded`. Để test đúng `DeadlineExceeded`, cần một endpoint nhận kết nối nhưng không trả lời (ví dụ server giả treo phản hồi); Client sẽ in `Lỗi: yêu cầu quá thời hạn 3 giây (DeadlineExceeded).` sau 3 giây.

## Cấu hình tùy chọn

- Đổi cổng Server: `dotnet run --project Server -- --Port 5001` (hoặc biến môi trường `Port`).
- Đổi địa chỉ Server cho Client: đặt biến môi trường `WATER_GRPC_ADDRESS` (mặc định `http://localhost:5000`).
- Đổi host/port RabbitMQ cho Server: `RabbitMq__HostName`, `RabbitMq__Port`.

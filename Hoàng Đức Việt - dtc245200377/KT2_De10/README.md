# Bài kiểm tra số 2 — Mã đề 10 (Giao nước uống)

- **Sinh viên:** Hoàng Đức Việt
- **MSSV:** `dtc245200377`
- **Cấu hình dịch vụ:**
  - Server gRPC (Kestrel HTTP/2): `http://localhost:5102`
  - Hàng đợi RabbitMQ: `office.water` (`durable: true`, default exchange `""`)
  - Build kiểm tra: `dotnet restore Test02Starter.slnx` và `dotnet build Test02Starter.slnx --no-restore` đạt **0 Warning(s), 0 Error(s)**.

---

## I. Minh chứng triển khai theo 10 yêu cầu (YC1 – YC10)

### YC1 — Hợp đồng `.proto` dùng chung và cấu hình sinh mã Server/Client
- Tạo thư mục `Protos/` và tệp `Protos/water.proto` (`syntax = "proto3";`, `option csharp_namespace = "WaterDelivery.Grpc";`, `package water;`) với service `WaterService`, RPC unary `RequestWater(RequestWaterRequest) returns (RequestWaterReply)`.
- Cấu hình `<Protobuf Include="..\Protos\water.proto" GrpcServices="Server" />` trong `Server/Server.csproj` và `GrpcServices="Client"` trong `Client/Client.csproj`.

![YC1 - Hợp đồng Protos/water.proto và cấu trúc solution](anh/01_yc1_proto_va_solution.png)
*Hình 1 (YC1): Nội dung `Protos/water.proto` và cấu trúc solution `Test02Starter.slnx` gồm `Client`, `Server`, `Worker`, `Protos`.*

---

### YC2 — Dịch vụ `WaterGrpcService` và cấu hình Kestrel HTTP/2
- Tạo lớp `WaterGrpcService` kế thừa `WaterService.WaterServiceBase` trong `Server/Services/WaterGrpcService.cs`.
- Trong `Server/Program.cs`: cấu hình Kestrel lắng nghe `HttpProtocols.Http2` trên cổng `http://localhost:5102`, đăng ký `AddGrpc()`, ánh xạ `MapGrpcService<WaterGrpcService>()` và ghi chú địa chỉ `http://localhost:5102` tại `Client/Program.cs`.

![YC2 - Cấu hình Kestrel HTTP/2 và gRPC trong Server/Program.cs](anh/02_yc2_server_program.jpg)
*Hình 2 (YC2): `Server/Program.cs` cấu hình Kestrel HTTP/2 tại cổng `5102`, gọi `AddGrpc()` và `MapGrpcService<WaterGrpcService>()`.*

---

### YC3 — Client nhận tham số `args`, tạo kênh gRPC và gọi `RequestWaterAsync` với deadline 3 giây
- `Client/Program.cs` nhận địa điểm giao và số bình từ `args`, tạo `GrpcChannel.ForAddress("http://localhost:5102")`, gọi `RequestWaterAsync` với `deadline: DateTime.UtcNow.AddSeconds(3)` và in mã phiếu `reply.OrderId` nhận được.

![YC3 & YC9 - Client/Program.cs gọi RequestWaterAsync và xử lý RpcException](anh/05_yc3_9_client_program.jpg)
*Hình 3 (YC3 & YC9): `Client/Program.cs` (dòng 35–49) tạo kênh gRPC tới cổng `5102`, gọi `RequestWaterAsync` với deadline 3 giây và in mã phiếu.*

---

### YC4 — Kiểm tra dữ liệu đầu vào trước khi gửi RabbitMQ
- Tại `WaterGrpcService.RequestWater`, nếu `delivery_location` trống/chỉ chứa khoảng trắng hoặc `bottles < 1` thì ném `RpcException` với `StatusCode.InvalidArgument` trước khi kết nối hay gửi thông điệp lên RabbitMQ.

![YC4 - Kiểm tra InvalidArgument trong WaterGrpcService](anh/03_yc4_5_6_water_service_1.jpg)
*Hình 4 (YC4): `Server/Services/WaterGrpcService.cs` (dòng 22–32) kiểm tra `IsNullOrWhiteSpace(request.DeliveryLocation)` và `request.Bottles < 1`, ném `StatusCode.InvalidArgument` trước bước gửi RabbitMQ.*

---

### YC5 — Sinh mã phiếu mới, tạo JSON và trả về `RequestWaterReply`
- Với yêu cầu hợp lệ, sinh mã phiếu `Guid.NewGuid().ToString("N")`, tạo payload JSON gồm `OrderId`, `DeliveryLocation`, `Bottles` và trả về đúng `orderId` trong `RequestWaterReply`.

### YC6 — Khai báo hàng đợi `office.water` (`durable: true`) và `await BasicPublishAsync`
- Khai báo hàng đợi `office.water` với `durable: true`, gửi JSON qua default exchange `""` với routing key `office.water` và `await channel.BasicPublishAsync(...)` hoàn tất trước khi trả phản hồi thành công về cho Client.

![YC5 & YC6 - Sinh mã phiếu, gửi RabbitMQ bằng BasicPublishAsync và trả Reply](anh/04_yc5_6_water_service_2.jpg)
*Hình 5 (YC5 & YC6): `Server/Services/WaterGrpcService.cs` (dòng 39–68) khai báo `office.water` (`durable: true`), `await BasicPublishAsync` qua exchange `""` và trả về `RequestWaterReply` chứa `OrderId`.*

---

### YC7 — Worker kết nối RabbitMQ, khai báo `office.water` (`durable: true`), `autoAck: false`
- `Worker/Program.cs` kết nối RabbitMQ trên `localhost`, khai báo hàng đợi `office.water` giống hệt Server (`durable: true`, `exclusive: false`, `autoDelete: false`), tắt auto-ack (`autoAck: false`) trong `BasicConsumeAsync` và giữ tiến trình bằng `Console.ReadLine()`.

![YC7 - Worker khai báo hàng đợi và đăng ký consumer](anh/06_yc7_worker_1.jpg)
*Hình 6 (YC7): `Worker/Program.cs` (dòng 22–62) khai báo `office.water` (`durable: true`), tiêu thụ với `autoAck: false` và giữ tiến trình bằng `Console.ReadLine()`.*

---

### YC8 — Worker giải mã JSON và in 1 dòng ra console
- Trong `consumer.ReceivedAsync`, giải mã JSON thành `WaterOrderMessage` và in 1 dòng gồm mã phiếu, địa điểm giao và số bình.

![YC8 & YC10 - Worker giải mã JSON, BasicAckAsync và BasicNackAsync](anh/07_yc8_10_worker_2.jpg)
*Hình 7 (YC8 & YC10): `Worker/Program.cs` (dòng 34–54) giải mã JSON, in 1 dòng thông tin phiếu, gọi `BasicAckAsync` sau khi ghi xong và bắt `JsonException`/dữ liệu rỗng gọi `BasicNackAsync(..., requeue: false)`.*

---

### YC9 — Client phân biệt `DeadlineExceeded` và `InvalidArgument`
- Trong `Client/Program.cs` (dòng 51–60 ở **Hình 3**), khối `catch (RpcException ex)` phân biệt rõ:
  - `StatusCode.DeadlineExceeded`: thông báo lỗi hết hạn 3 giây.
  - `StatusCode.InvalidArgument`: thông báo lỗi dữ liệu đầu vào không hợp lệ từ Server.

---

### YC10 — Manual Ack (`BasicAckAsync`) và xử lý lỗi JSON (`BasicNackAsync`, `requeue: false`)
- Trong `Worker/Program.cs` (dòng 35–54 ở **Hình 7**):
  - Chỉ gọi `await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);` sau khi in thông tin phiếu thành công.
  - Nếu JSON `null`, thiếu trường hợp lệ hoặc sai cú pháp (`catch (JsonException ex)`), gọi `await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);` để loại bỏ bản tin lỗi và tiếp tục nhận phiếu kế tiếp.

---

## II. Kết quả kiểm thử

| Ca kiểm thử | Thao tác thực hiện | Kết quả quan sát được | Minh chứng |
|---|---|---|---|
| **KT1 — Đặt nước hợp lệ** | `dotnet run --project Client --no-build -- "Phòng 302" 5` | Client nhận mã phiếu `c7bb7521c17b477ca16367342b4d6519`; Server ghi HTTP/2 POST `200` (`10.7036ms`); Worker in 1 dòng phiếu và `BasicAckAsync` | Hình 8, 9, 10 |
| **KT2 — Địa điểm trống/khoảng trắng (`InvalidArgument`)** | `dotnet run --project Client --no-build -- "   " 2` | Server ném `InvalidArgument` trước khi gửi RabbitMQ; Client in `Lỗi dữ liệu không hợp lệ (InvalidArgument): Địa điểm giao nước không được để trống hoặc chỉ chứa khoảng trắng.` | Hình 10 |
| **KT3 — Số bình `< 1` (`InvalidArgument`)** | `dotnet run --project Client --no-build -- "Phòng 302" 0` | Server ghi log `Error status code 'InvalidArgument'` (`0.5124ms`); Client in `Lỗi dữ liệu không hợp lệ (InvalidArgument): Số bình nước phải lớn hơn hoặc bằng 1.` | Hình 9, 10 |
| **KT4 — JSON sai cú pháp trên RabbitMQ (`BasicNackAsync`)** | Đưa thông điệp sai cú pháp JSON vào hàng đợi `office.water` (`DeliveryTag=2`, `DeliveryTag=3`) | Worker bắt `JsonException`, in thông báo lỗi, gọi `BasicNackAsync(..., requeue: false)` và tiếp tục chạy nhận bản tin kế tiếp không bị dừng | Hình 11 |
| **KT5 — Hết hạn `DeadlineExceeded` (3 giây)** | Kiểm tra trên mã nguồn (`deadline: DateTime.UtcNow.AddSeconds(3)` + `catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)`) | Đã cài đặt xử lý phân biệt rõ `DeadlineExceeded` trong `Client/Program.cs` | Hình 3 |

### Ảnh chụp màn hình kết quả kiểm thử

![KQ1 - Terminal Worker nhận đơn hợp lệ](anh/08_kq_worker_hop_le.png)
*Hình 8: Terminal `Worker` khởi động lắng nghe hàng đợi `office.water`, giải mã JSON và in 1 dòng đơn hàng hợp lệ `c7bb7521c17b477ca16367342b4d6519 | Phòng 302 | 5`.*

![KQ2 - Terminal Server log gRPC HTTP/2](anh/09_kq_server_log.png)
*Hình 9: Terminal `Server` ghi log xử lý HTTP/2 gRPC cho yêu cầu hợp lệ (`10.7036ms`) và yêu cầu không hợp lệ `InvalidArgument` (`Số bình nước phải lớn hơn hoặc bằng 1.`).*

![KQ3 - Terminal Client chạy 3 ca kiểm thử](anh/10_kq_client_3_ca.jpg)
*Hình 10: Terminal `Client` chạy thành công ca hợp lệ (`"Phòng 302" 5`) nhận mã phiếu và 2 ca báo lỗi `InvalidArgument` (`"   " 2`, `"Phòng 302" 0`).*

![KQ4 - Terminal Worker xử lý lỗi JSON và tiếp tục chạy](anh/11_kq_worker_loi_json.png)
*Hình 11: Terminal `Worker` bắt `JsonException` ở `DeliveryTag=2` và `DeliveryTag=3`, gọi `BasicNackAsync(..., requeue: false)` và tiếp tục lắng nghe các thông điệp kế tiếp.*

---

## III. Lệnh chạy kiểm tra

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Mở 3 terminal trong thư mục chứa `Test02Starter.slnx` (yêu cầu RabbitMQ chạy trên `localhost:5672`):

```powershell
# Terminal 1 - Worker
dotnet run --project Worker --no-build

# Terminal 2 - Server
dotnet run --project Server --no-build

# Terminal 3 - Client
dotnet run --project Client --no-build -- "Phòng 302" 5
```

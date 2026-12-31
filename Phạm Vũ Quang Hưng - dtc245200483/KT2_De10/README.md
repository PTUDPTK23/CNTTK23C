# Bài kiểm tra số 2 — Mã đề 10: Giao nước uống

- **Họ và tên**: Phạm Vũ Quang Hưng
- **MSSV**: DTC245200483
- **Môn học**: Phát triển ứng dụng phân tán (CNTT K23C)

## 1. Cấu trúc solution & cách chạy

Solution `Test02Starter.slnx` gồm:
- `Protos/water.proto`: Hợp đồng gRPC dùng chung.
- `Server/`: Dịch vụ gRPC (`http://localhost:5101`, HTTP/2) nhận yêu cầu và đẩy phiếu vào RabbitMQ (`office.water`).
- `Client/`: Ứng dụng console gọi RPC `RequestWater` (deadline 3 giây).
- `Worker/`: Dịch vụ nền kết nối RabbitMQ, lắng nghe `office.water`, giải mã JSON và in phiếu ra console.

### Lệnh build và chạy (cần RabbitMQ chạy trên `localhost:5672`)
```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore

# Cửa sổ 1: Worker (có thể bật trước Server)
dotnet run --project Worker --no-build

# Cửa sổ 2: Server gRPC
dotnet run --project Server --no-build

# Cửa sổ 3: Client console
dotnet run --project Client --no-build -- "Phong A101" 5
```

---

## 2. Chi tiết thực hiện & minh chứng từng câu (Câu 1 – Câu 10)

### Câu 1 — Định nghĩa hợp đồng `.proto` dùng chung
- **Đã làm**: Tạo [Protos/water.proto](Protos/water.proto) với `service WaterDeliveryService`, RPC unary `RequestWater (RequestWaterRequest) returns (RequestWaterReply)`. `RequestWaterRequest` có `delivery_location` (`string = 1`) và `bottle_count` (`int32 = 2`); `RequestWaterReply` có `ticket_code` (`string = 1`).
- **Kiểm tra**: Chạy `dotnet build Test02Starter.slnx --no-restore` để `Grpc.Tools` sinh mã C# cho cả hai phía (`0 Error(s)`).

![Câu 1](anh/cau01.png)

### Câu 2 — Cấu hình máy chủ gRPC
- **Đã làm**: Khai báo `<Protobuf Include="..\Protos\water.proto" GrpcServices="Server" />` trong [Server/Server.csproj](Server/Server.csproj); tạo `WaterDeliveryGrpcService` kế thừa `WaterDeliveryService.WaterDeliveryServiceBase` trong [Server/Services/WaterDeliveryGrpcService.cs](Server/Services/WaterDeliveryGrpcService.cs); cấu hình Kestrel `HttpProtocols.Http2`, `builder.Services.AddGrpc()`, `app.MapGrpcService<WaterDeliveryGrpcService>()` trong [Server/Program.cs](Server/Program.cs).
- **Kiểm tra**: Chạy `dotnet run --project Server --no-build`, máy chủ lắng nghe tại `http://localhost:5101`.

![Câu 2](anh/cau02.png)

### Câu 3 — Ứng dụng console máy khách
- **Đã làm**: Khai báo `<Protobuf Include="..\Protos\water.proto" GrpcServices="Client" />` trong [Client/Client.csproj](Client/Client.csproj); trong [Client/Program.cs](Client/Program.cs) đọc địa điểm giao và số bình từ `args` (hoặc nhập tương tác khi không truyền `args`), tạo `GrpcChannel.ForAddress`, gọi `RequestWaterAsync` qua `WaterDeliveryServiceClient` và hiển thị mã phiếu nhận được.
- **Kiểm tra**: Chạy `Client.exe "Phong A101" 5` và `Client.exe "Hoi truong B" 12`.

![Câu 3](anh/cau03.png)

### Câu 4 — Kiểm tra dữ liệu đầu vào tại máy chủ (`InvalidArgument`)
- **Đã làm**: Trong `WaterDeliveryGrpcService.RequestWater`, kiểm tra `string.IsNullOrWhiteSpace(request.DeliveryLocation)` và `request.BottleCount < 1`; nếu vi phạm thì ném ngay `RpcException(new Status(StatusCode.InvalidArgument, ...))` **trước** khi sinh mã phiếu hoặc gửi thông điệp lên RabbitMQ.
- **Kiểm tra**: Gửi `"" 3`, `"   " 2`, `"Phong C" 0`, `"Phong C" -2` đều nhận `InvalidArgument` và hàng đợi không có thông điệp mới.

![Câu 4](anh/cau04.png)

### Câu 5 — Sinh mã phiếu, đóng gói JSON và trả đúng mã phiếu
- **Đã làm**: Với yêu cầu hợp lệ, máy chủ sinh mã phiếu duy nhất dạng `WP-<yyyyMMddHHmmss>-<6 hex>`, tạo `WaterTicketMessage(TicketCode, DeliveryLocation, BottleCount)` tuần tự hóa thành JSON gửi sang RabbitMQ và trả đúng `ticketCode` đó trong `RequestWaterReply`.
- **Kiểm tra**: Đối chiếu mã phiếu in ra ở `Client` khớp với mã phiếu ghi log tại `Server`.

![Câu 5](anh/cau05.png)

### Câu 6 — Khai báo hàng đợi `office.water` và gửi qua default exchange
- **Đã làm**: Trong [Server/Services/RabbitMqWaterPublisher.cs](Server/Services/RabbitMqWaterPublisher.cs), gọi `QueueDeclareAsync("office.water", durable: true, exclusive: false, autoDelete: false, arguments: null)` và `await channel.BasicPublishAsync(exchange: string.Empty, routingKey: "office.water", ...)`. Máy chủ chỉ trả `RequestWaterReply` sau khi thao tác `PublishAsync` hoàn tất.
- **Kiểm tra**: Tắt `Worker`, chạy `Client.exe "Phong H101" 3`, kiểm tra `rabbitmqctl list_queues` thấy `office.water` có `Ready = 1`.

![Câu 6](anh/cau06.png)

### Câu 7 — Worker độc lập khởi động trước dịch vụ gRPC
- **Đã làm**: Tạo `WaterConsumerWorker : BackgroundService` trong [Worker/WaterConsumerWorker.cs](Worker/WaterConsumerWorker.cs) kết nối RabbitMQ trên `localhost`, tự khai báo `office.water` cùng tham số `durable: true, exclusive: false, autoDelete: false` trước khi gọi `BasicConsumeAsync`, nhờ đó khởi động trước `Server` không bị lỗi không tìm thấy hàng đợi.
- **Kiểm tra**: Chạy `Worker` khi `Server` chưa bật, kiểm tra `rabbitmqctl list_queues` thấy `consumers = 1`, sau đó mới bật `Server`.

![Câu 7](anh/cau07.png)

### Câu 8 — Giải mã JSON và ghi 1 dòng ra console tại consumer
- **Đã làm**: Trong `ReceivedAsync`, giải mã `ea.Body.Span` thành `WaterTicketMessage` và in 1 dòng ra console gồm đủ 3 thông tin: `Ma phieu: ... | Dia diem giao: ... | So binh: ...`.
- **Kiểm tra**: Quan sát STDOUT của `Worker` in đúng 1 dòng cho mỗi phiếu hợp lệ.

![Câu 8](anh/cau08.png)

### Câu 9 (Nâng cao) — Deadline 3 giây tại máy khách & phân biệt `RpcException`
- **Đã làm**: Trong [Client/Program.cs](Client/Program.cs), đặt `deadline: DateTime.UtcNow.AddSeconds(3)` cho `RequestWaterAsync` và tách riêng nhánh `catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)` với `StatusCode.InvalidArgument`.
- **Kiểm tra**: So sánh lỗi khi gọi server giả lập trễ 5 giây (ngắt sau ~3 giây với `DeadlineExceeded`) và khi gửi dữ liệu sai (`InvalidArgument`).

![Câu 9](anh/cau09.png)

### Câu 10 (Nâng cao) — Tắt auto-ack, ack sau khi ghi xong, `requeue=false` khi JSON lỗi
- **Đã làm**: Đặt `autoAck: false` trong `BasicConsumeAsync`; chỉ gọi `await channel.BasicAckAsync(ea.DeliveryTag, multiple: false)` sau khi `Console.WriteLine` hoàn tất. Khi gặp `JsonException` (hoặc payload `null`/thiếu trường), ghi log lỗi và gọi `await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false)` để bỏ thông điệp lỗi và tiếp tục nhận phiếu kế tiếp.
- **Kiểm tra**: Chèn `{ bad json`, `null`, `{}` vào `office.water`, sau đó gửi tiếp `"Phong D303" 7` -> `Worker` từ chối 3 thông điệp lỗi và vẫn nhận, in và ack `"Phong D303" 7` bình thường (`Ready = 0, Unacked = 0`).

![Câu 10](anh/cau10.png)

---

## 3. Tổng hợp kiểm thử & phá thử

| STT | Tình huống kiểm thử / phá thử | Dự đoán | Kết quả chạy thật | Giải thích |
|---|---|---|---|---|
| 1 | `Client.exe "Phong A101" 5` khi đủ `Server` + `Worker` | Thành công, nhận mã phiếu, `Worker` in 1 dòng | Nhận `WP-...`, `Worker` in đúng 1 dòng, `Ready=0, Unacked=0` | Luồng gRPC -> RabbitMQ -> Worker hoạt động đồng bộ |
| 2 | Gửi `"" 3`, `"   " 2`, `"Phong C" 0`, `"Phong C" -2` | Trả `InvalidArgument`, không đẩy lên RabbitMQ | `Client` báo `InvalidArgument`, `office.water` vẫn `0` | Validate chạy trước `PublishAsync` tại `Server` |
| 3 | Nhập số bình không phải số nguyên (`"Phong A101" abc`) | Báo lỗi nhập liệu, không gọi `Server` | In `Loi nhap lieu: So binh phai la so nguyen.` | `int.TryParse` chặn ở `Client` |
| 4 | Gọi tới server trễ 5 giây với deadline 3 giây | Cắt ở giây thứ 3, báo `DeadlineExceeded` | Ngắt sau ~3 giây với `DeadlineExceeded` | `deadline: DateTime.UtcNow.AddSeconds(3)` phát huy tác dụng |
| 5 | Tắt `Server` rồi chạy `Client` | Không kết nối được, hết hạn 3s báo `DeadlineExceeded` | Báo `DeadlineExceeded` sau 3 giây | `Grpc.Net.Client` thử kết nối lại tới khi hết deadline |
| 6 | Tắt `Worker`, chạy `Client.exe "Phong H101" 3`, rồi bật lại `Worker` | Hàng đợi giữ 1 việc (`Ready=1`), bật `Worker` tự xử lý | `Ready=1` khi tắt; bật `Worker` in phiếu và về `Ready=0` | Queue `durable: true` + `Persistent = true` |
| 7 | Bật `Worker` trước `Server` | Kết nối bình thường, `consumers=1` | `office.water` được khai báo, `consumers=1`, không lỗi | Cả `Worker` và `Server` đều gọi `QueueDeclareAsync` cùng tham số |
| 8 | Đẩy `{ bad json`, `null`, `{}` vào queue rồi gửi `"Phong D303" 7` | `Worker` từ chối JSON hỏng (`requeue=false`) và xử lý tiếp phiếu sau | `Worker` báo lỗi 3 thông điệp hỏng, vẫn in & ack `"Phong D303" 7` | `autoAck: false` + `BasicNackAsync(..., requeue: false)` tránh kẹt vòng lặp |

![Phá thử](anh/phathu.png)

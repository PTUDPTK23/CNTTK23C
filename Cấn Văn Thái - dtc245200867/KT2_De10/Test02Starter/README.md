# Bài kiểm tra số 2 – Hệ thống giao nước uống (Mã đề 10 – `Test02Starter`)

**Học phần:** Phát triển ứng dụng phân tán – Bài thực hành C#/.NET  
**Kiến trúc:** gRPC (`Server` – `Client`, HTTP/2, Protobuf) + RabbitMQ (`office.water`, `Worker` bất đồng bộ)  
**Thư viện chính:** `Grpc.AspNetCore`, `Grpc.Net.Client`, `Grpc.Tools`, `RabbitMQ.Client` `7.1.2`, `System.Text.Json`

---

## 1. Cấu trúc solution & cấu hình

```text
Test02Starter/
├── anh/                                     # Ảnh chụp màn hình kiểm thử
│   ├── YC1.png
│   ├── YC2.png
│   ├── YC3,YC5,YC8.png
│   ├── YC4.png
│   ├── YC6.png
│   ├── YC9.png
│   └── YC10.png
├── protos/
│   └── water.proto                          # Hợp đồng gRPC dùng chung (YC1)
├── Server/
│   ├── Server.csproj                        # GrpcServices="Server" (YC2)
│   ├── Program.cs                           # Đăng ký gRPC, HTTP/2, RabbitMQ, ánh xạ dịch vụ
│   └── Services/
│       └── WaterDeliveryServiceImpl.cs      # Validation, sinh mã phiếu, publish JSON (YC4, YC5, YC6)
├── Client/
│   ├── Client.csproj                        # GrpcServices="Client"
│   └── Program.cs                           # Nhập liệu, gọi stub, deadline 3s, bắt lỗi (YC3, YC9)
├── Worker/
│   ├── Worker.csproj
│   └── Program.cs                           # Tự khai báo queue, autoAck: false, ACK/NACK (YC7, YC8, YC10)
├── offline-feed/                            # Gói NuGet offline
├── README.md
└── Test02Starter.slnx
```

### Lệnh khôi phục, build và chạy

```powershell
# Khôi phục và build toàn bộ solution tại thư mục Test02Starter
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore

# Mở 3 Terminal song song tại Test02Starter và chạy lần lượt:
# Terminal 1 (Trái – Worker chạy trước)
dotnet run --project Worker

# Terminal 2 (Giữa – Server)
dotnet run --project Server

# Terminal 3 (Phải – Client)
dotnet run --project Client
```

---

## 2. Cấu hình địa chỉ RabbitMQ

| Môi trường chạy RabbitMQ | Giá trị `HostName` trong `Server/Program.cs` và `Worker/Program.cs` |
| :--- | :--- |
| Chạy trên Windows / Docker Desktop | `"localhost"` |
| Chạy trên Docker máy ảo Ubuntu | `"192.168.119.128"` |

---

## 3. Chi tiết triển khai & Kết quả kiểm thử (YC1 – YC10)

### YC1 – Hợp đồng `.proto` dùng chung
* **Nội dung triển khai:** `protos/water.proto` dùng `syntax = "proto3"`, `option csharp_namespace = "OfficeWater"`, `package officewater`, định nghĩa RPC unary `RequestWater (RequestWaterRequest) returns (RequestWaterReply)` với các trường `location = 1`, `quantity = 2`, `ticket_id = 1`.
* **Lưu ý:** Không thay đổi số thứ tự trường sau khi đã sử dụng vì Protobuf định danh trường trên đường truyền bằng số thứ tự.
* **Kết quả kiểm thử:** `dotnet build` thành công cả 3 project (`Worker`, `Client`, `Server`), 0 lỗi.

![YC1 - Hợp đồng proto và dotnet build](anh/YC1.png)

---

### YC2 – Cấu hình Server sinh lớp cơ sở, đăng ký & ánh xạ gRPC (HTTP/2)
* **Nội dung triển khai:**
  * `Server/Server.csproj` khai báo `<Protobuf Include="..\protos\water.proto" GrpcServices="Server" />`.
  * `Server/Program.cs` cấu hình Kestrel chạy `HttpProtocols.Http2` trên cổng `5000`, gọi `builder.Services.AddGrpc()`, đăng ký `IConnection` RabbitMQ dạng Singleton và ánh xạ `app.MapGrpcService<WaterDeliveryServiceImpl>()`.
* **Kết quả kiểm thử:** Khi mở trình duyệt vào `http://localhost:5000`, màn hình hiển thị `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` (đúng hành vi của endpoint chỉ hỗ trợ HTTP/2 cho gRPC).

![YC2 - Server gRPC HTTP/2](anh/YC2.png)

---

### YC3, YC5, YC8 – Luồng hợp lệ, sinh mã phiếu nhất quán & Worker in 1 dòng
* **Nội dung triển khai:**
  * **YC3:** `Client/Client.csproj` khai báo `<Protobuf Include="..\protos\water.proto" GrpcServices="Client" />`; `Client/Program.cs` nhập địa điểm, số bình, gọi qua stub `WaterDeliveryServiceClient` và in mã phiếu trả về.
  * **YC5:** Server sinh duy nhất 1 `ticketId` (`WATER-XXXXXXXX`), dùng chung mã đó cho cả payload JSON (`WaterOrderMessage`) gửi vào RabbitMQ và `RequestWaterReply` trả về cho Client.
  * **YC8:** Worker giải mã byte UTF-8 JSON thành `WaterOrderMessage` và in đúng 1 dòng gồm mã phiếu, địa điểm và số bình.
* **Kết quả kiểm thử:** Cả 3 Terminal (`Client`, `Server`, `Worker`) hiển thị cùng một mã phiếu **`WATER-3E91C7E2`** (`Phong 302`, `2` bình).

![YC3, YC5, YC8 - Luồng hợp lệ khớp mã trên 3 Terminal](anh/YC3,YC5,YC8.png)

---

### YC4 – Kiểm tra đầu vào tại Server, trả `InvalidArgument`
* **Nội dung triển khai:** Server kiểm tra `string.IsNullOrWhiteSpace(request.Location)` và `request.Quantity < 1`, ném `RpcException(new Status(StatusCode.InvalidArgument, ...))` ngay trước khi gửi thông điệp vào RabbitMQ.
* **Kết quả kiểm thử:**
  * Địa điểm rỗng `""`, số bình `1` → Client nhận `[InvalidArgument]: Dia diem giao khong duoc de trong hoac chi chua khoang trang.`, Worker không in thêm.
  * Địa điểm `PHONG101`, số bình `0` → Client nhận `[InvalidArgument]: So binh nuoc phai lon hon hoac bang 1.`, Worker không in thêm.

![YC4 - Kiểm tra đầu vào trả InvalidArgument](anh/YC4.png)

---

### YC6 – Khai báo hàng đợi bền `office.water` và gửi qua Default Exchange (`""`)
* **Nội dung triển khai:** Server khai báo `office.water` với `durable: true, exclusive: false, autoDelete: false` và gửi JSON với `Persistent = true` qua Default Exchange (`exchange: string.Empty`, `routingKey: "office.water"`). Chỉ trả `RequestWaterReply` sau khi `await channel.BasicPublishAsync(...)` hoàn tất.
* **Kết quả kiểm thử:** Khi tắt `Worker` và gửi 2 phiếu hợp lệ từ `Client` (`WATER-1F8B5554`, `WATER-E6927E31`), Client vẫn nhận mã phiếu bình thường; RabbitMQ Management (`http://192.168.119.128:15672`) hiển thị `office.water` có `Features: D` (durable), `Ready = 2`, `Total = 2`.

![YC6 - Hàng đợi bền office.water trên RabbitMQ](anh/YC6.png)

---

### YC7 – Worker độc lập, khởi động trước dịch vụ gRPC
* **Nội dung triển khai:** Worker tự gọi `QueueDeclareAsync` với tham số giống hệt Server (`durable: true, exclusive: false, autoDelete: false`) để tránh lỗi `406 PRECONDITION_FAILED` và có thể khởi động trước khi bật Server.
* **Kết quả kiểm thử:** Tắt `Server`, xóa hàng đợi `office.water` cũ trên RabbitMQ, bật `Worker` trước → Worker chạy bình thường, in `[Worker] Dang lang nghe 'office.water' ...` và tự tạo lại hàng đợi.

![YC7 - Worker khởi động trước Server](anh/YC7.png)

---

### YC9 – Deadline 3 giây & phân biệt lỗi `RpcException`
* **Nội dung triển khai:** Client đặt `deadline: DateTime.UtcNow.AddSeconds(3)` khi gọi `RequestWaterAsync` và bắt riêng từng `StatusCode` (`DeadlineExceeded`, `InvalidArgument`, `Unavailable`).
* **Kết quả kiểm thử:** Khi tạm thêm `await Task.Delay(4000);` trong `WaterDeliveryServiceImpl.RequestWater`, Client in `Loi [DeadlineExceeded]: Yeu cau da het han cho (qua 3 giay).` *(đã xóa dòng `Task.Delay` sau khi test xong)*.

![YC9 - Deadline 3 giây](anh/YC9.png)

---

### YC10 – Tắt `autoAck`, xử lý JSON lỗi với `requeue: false`
* **Nội dung triển khai:**
  * Worker đặt `autoAck: false` và `BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)`.
  * Phiếu hợp lệ: chỉ gọi `BasicAckAsync` sau khi ghi xong ra console (`at-least-once`).
  * JSON sai cú pháp (`JsonException`): bắt lỗi, ghi log và gọi `BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false)` để bỏ thông điệp hỏng, tránh lặp vô hạn làm kẹt hàng đợi.
* **Kết quả kiểm thử:** Gửi payload hỏng `{loi-json` qua RabbitMQ Management → Worker in `[LOI JSON] Bo qua thong diep hong...` mà không crash, ngay sau đó vẫn nhận và xử lý bình thường phiếu hợp lệ kế tiếp.

![YC10 - Xử lý JSON lỗi và tiếp tục chạy](anh/YC10.png)
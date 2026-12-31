# Báo cáo & Kết quả kiểm thử — Bài kiểm tra số 2 (Mã đề 10)

**Chủ đề:** Giao nước uống (gRPC + RabbitMQ, C#/.NET 10)

## 1. Bảng tổng hợp kết quả theo yêu cầu (1 → 10)

| Câu | Nội dung yêu cầu | Tệp thực hiện | Trạng thái |
| --- | --- | --- | --- |
| 1 | Định nghĩa RPC unary `RequestWater` trong file `.proto` dùng chung (`location`, `bottles` → `ticket_id`) | `Contracts/water.proto` | Đạt |
| 2 | Cấu hình Server sinh lớp cơ sở từ `.proto`, kế thừa, đăng ký gRPC & ánh xạ dịch vụ trong `Program.cs` | `Server/Server.csproj`, `Server/Services/WaterService.cs`, `Server/Program.cs` | Đạt |
| 3 | Ứng dụng console Client nhận địa điểm & số bình từ dòng lệnh, gọi `RequestWater`, hiển thị mã phiếu | `Client/Program.cs` | Đạt |
| 4 | Server trả lỗi `InvalidArgument` nếu địa điểm rỗng/khoảng trắng hoặc số bình `< 1` trước khi gửi thông điệp | `Server/Services/WaterService.cs` | Đạt |
| 5 | Yêu cầu hợp lệ → sinh mã phiếu mới, tạo JSON chứa mã phiếu, địa điểm, số bình và trả đúng mã đó | `Server/Services/WaterService.cs` | Đạt |
| 6 | Khai báo hàng đợi `office.water`, gửi qua default exchange (`""`) với routing key `office.water`, chỉ trả lời sau khi gửi xong | `Server/Services/WaterService.cs` | Đạt |
| 7 | Worker chạy độc lập, đăng ký consumer trên `office.water`, khởi động trước Server được | `Worker/Program.cs` | Đạt |
| 8 | Giải mã JSON và ghi 1 dòng ra console cho mỗi phiếu gồm mã phiếu, địa điểm giao và số bình | `Worker/Program.cs` | Đạt |
| 9 | *(Nâng cao)* Client đặt deadline 3 giây, bắt `RpcException` phân biệt `DeadlineExceeded` và `InvalidArgument` | `Client/Program.cs` | Đạt |
| 10 | *(Nâng cao)* Tắt auto-ack; ack sau khi ghi xong; bắt lỗi JSON sai cú pháp và từ chối với `requeue=false` để tiếp tục nhận phiếu kế tiếp | `Worker/Program.cs` | Đạt |

---

## 2. Khởi động RabbitMQ & Build solution

```powershell
docker run --rm -d -p 5672:5672 -p 15672:15672 --name rabbitmq rabbitmq:3-management
cd "C:\Users\Dell 9370\Downloads\Test02Starter\Test02Starter"
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

**Kết quả thực tế:**
- `Restore complete (1.7s)`
- `Worker net10.0 succeeded (0.6s)`
- `Client net10.0 succeeded (0.8s)`
- `Server net10.0 succeeded (1.2s)`
- `Build succeeded in 1.9s`

![Khởi động RabbitMQ và build solution](screenshots/01-build-and-rabbitmq.png)

---

## 3. Chạy Worker (khởi động trước Server — Câu 7, 8, 10)

```powershell
cd "C:\Users\Dell 9370\Downloads\Test02Starter\Test02Starter"
dotnet run --project Worker
```

**Kết quả thực tế:**
- Worker tự khai báo `office.water` và lắng nghe trước khi Server chạy:
  `Worker đang lắng nghe hàng đợi 'office.water'. Nhấn Ctrl+C để dừng...`
- Nhận và in các phiếu hợp lệ:
  - `Phiếu: W-BC771609 | Địa điểm: Phong A101 | Số bình: 5`
  - `Phiếu: W-EF40F888 | Địa điểm: Phong A101 | Số bình: 5`
- Bắt lỗi JSON sai cú pháp và từ chối với `requeue=false`:
  - `[TỪ CHỐI] JSON sai cú pháp ('b' is an invalid start of a property name. Expected a '"'. Path: $ | LineNumber: 0 | BytePositionInLine: 1.): {bad json`
- Tiếp tục nhận phiếu hợp lệ kế tiếp bình thường:
  - `Phiếu: W-09466FCC | Địa điểm: Nha B2 | Số bình: 10`

![Log chạy Worker và xử lý JSON sai cú pháp](screenshots/02-worker-log.png)

---

## 4. Chạy Server gRPC (Câu 2)

```powershell
cd "C:\Users\Dell 9370\Downloads\Test02Starter\Test02Starter"
dotnet run --project Server
```

**Kết quả thực tế:**
- `Now listening on: http://localhost:5000`
- `Application started. Press Ctrl+C to shut down.`
- `Content root path: C:\Users\Dell 9370\Downloads\Test02Starter\Test02Starter\Server`

![Log chạy Server gRPC](screenshots/03-server-log.png)

---

## 5. Kiểm thử lỗi dữ liệu `InvalidArgument` (Câu 4 & 9)

```powershell
cd "C:\Users\Dell 9370\Downloads\Test02Starter\Test02Starter"

# Địa điểm rỗng ""
cmd /c 'dotnet run --project Client -- "" 5'

# Địa điểm chỉ có khoảng trắng
dotnet run --project Client -- "   " 3

# Số bình nhỏ hơn 1
dotnet run --project Client -- "Phong A101" 0
dotnet run --project Client -- "Phong A101" -2
```

**Kết quả thực tế:**
- `""` và `"   "` → `Lỗi dữ liệu (InvalidArgument): Địa điểm giao không được để trống hoặc chỉ chứa khoảng trắng.`
- `0` và `-2` → `Lỗi dữ liệu (InvalidArgument): Số bình phải lớn hơn hoặc bằng 1.`

![Kiểm thử InvalidArgument ở Client](screenshots/04-client-invalid-argument.png)

---

## 6. Kiểm thử yêu cầu hợp lệ & lỗi `DeadlineExceeded` (Câu 3, 5, 6, 9)

```powershell
cd "C:\Users\Dell 9370\Downloads\Test02Starter\Test02Starter"
dotnet run --project Client -- "Phong A101" 5
```

**Kết quả thực tế:**
- Khi RabbitMQ đang chạy: trả mã phiếu hợp lệ `Mã phiếu: W-46CF144E`.
- Khi dừng RabbitMQ (`docker stop rabbitmq`): quá 3 giây trả lỗi `Lỗi hết hạn (DeadlineExceeded): Lời gọi vượt quá thời gian chờ 3 giây.`

![Kiểm thử DeadlineExceeded và gửi hợp lệ](screenshots/05-client-deadline-and-valid.png)

![Kiểm thử riêng DeadlineExceeded sau khi dừng RabbitMQ](screenshots/07-deadline-exceeded.jpg)

---

## 7. Kiểm thử JSON sai cú pháp & trạng thái hàng đợi `office.water` (Câu 10)

```powershell
# Gửi JSON sai cú pháp trực tiếp vào office.water
docker exec rabbitmq rabbitmqadmin publish exchange=amq.default routing_key=office.water payload="{bad json"

# Gửi tiếp phiếu hợp lệ để kiểm tra Worker không bị kẹt
dotnet run --project Client -- "Nha B2" 10

# Kiểm tra hàng đợi (phải về 0 / 0 / 0)
docker exec rabbitmq rabbitmqctl list_queues name messages messages_ready messages_unacknowledged
```

**Kết quả thực tế:**
- `Message published`
- Gửi tiếp `"Nha B2" 10` → `Mã phiếu: W-CB4CD19C`
- Hàng đợi sau khi xử lý cả hai lần kiểm tra:

```text
name          messages  messages_ready  messages_unacknowledged
office.water  0         0               0
```

![Kiểm thử JSON lỗi và kiểm tra hàng đợi office.water](screenshots/06-malformed-json-and-queue.jpg)

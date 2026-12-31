# Bài kiểm tra số 2 — Mã đề 09 (Chuẩn bị phòng thi)

- **Họ và tên:** Nguyễn Trọng Nhuận
- **Mã sinh viên:** `dtc245200568`
- **Lớp:** CNTT K23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây

---

Solution .NET 10 gồm 3 project (`Server`, `Worker`, `Client`) và hợp đồng gRPC dùng chung tại `Protos/exam_room.proto`, đáp ứng đầy đủ 10 yêu cầu (8 yêu cầu cơ bản + 2 yêu cầu nâng cao).

## Cấu trúc chính

- `Protos/exam_room.proto`: Định nghĩa dịch vụ `ExamRoomService` với RPC unary `PrepareExamRoom(PrepareExamRoomRequest) returns (PrepareExamRoomReply)` (`room_code`, `desk_count` -> `ticket_id`).
- `Server/`:
  - `Services/ExamRoomGrpcService.cs`: Kế thừa `ExamRoomService.ExamRoomServiceBase`, kiểm tra dữ liệu đầu vào (`InvalidArgument` nếu mã phòng trống/chỉ khoảng trắng hoặc số bàn `< 1`, trước khi gửi thông điệp), sinh mã phiếu `PT-<guid>`, gửi JSON qua RabbitMQ và trả về đúng mã phiếu đó.
  - `Services/RabbitMqPublisher.cs`: Khai báo hàng đợi `exam.rooms` (`durable: true`) và gửi thông điệp JSON qua default exchange (`""`) với routing key `exam.rooms`, bật publisher confirmations (`publisherConfirmationsEnabled: true`, `publisherConfirmationTrackingEnabled: true`) để chỉ trả phản hồi sau khi broker xác nhận.
  - `Models/ExamRoomTicketMessage.cs`: Bản tin JSON gồm `ticketId`, `roomCode`, `deskCount`.
  - `Program.cs` & `appsettings.json`: Cấu hình Kestrel mặc định HTTP/2 (cleartext `http://localhost:5000`), nạp cấu hình RabbitMQ (`localhost:5672`), đăng ký `AddGrpc()` và ánh xạ `ExamRoomGrpcService`.
- `Worker/`:
  - `ExamRoomWorker.cs`: `BackgroundService` chạy độc lập (có thể khởi động trước `Server`, tự thử kết nối lại mỗi 2 giây nếu RabbitMQ chưa sẵn sàng), tự khai báo `exam.rooms`, tắt `auto-ack` (`autoAck: false`), giải mã JSON và ghi đúng một dòng ra console cho mỗi phiếu rồi mới gửi `BasicAckAsync`. Với JSON sai cú pháp hoặc thiếu trường/số bàn `< 1`, bắt lỗi và từ chối bằng `BasicRejectAsync(..., requeue: false)` để tiếp tục nhận phiếu kế tiếp.
  - `Models/ExamRoomTicketMessage.cs`: Model giải mã JSON độc lập với `Server` và `.proto`.
  - `Program.cs` & `appsettings.json`: Nạp cấu hình RabbitMQ và đăng ký `ExamRoomWorker`.
- `Client/`:
  - `Program.cs`: Nhận `<mã_phòng> <số_bàn> [địa_chỉ_server]` từ dòng lệnh, gọi `PrepareExamRoom` với deadline 3 giây, hiển thị mã phiếu nhận được và phân biệt `DeadlineExceeded` (exit `2`) với `InvalidArgument` (exit `3`) khi bắt `RpcException`.
- `anh/`: 23 ảnh chụp màn hình minh chứng kiểm thử.

## Khôi phục gói và build

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

*(Ghi chú: Bản gốc sử dụng thư mục `offline-feed` qua `NuGet.Config`; khi clone từ GitHub không kèm `offline-feed/`, có thể dùng nguồn NuGet mặc định `https://api.nuget.org/v3/index.json`.)*

## Chạy thử và kiểm thử (yêu cầu RabbitMQ trên `localhost:5672`)

Mở 3 terminal riêng (có thể khởi động `Worker` trước `Server`):

1. **Worker:**
   ```powershell
   dotnet run --project Worker --no-build
   ```
2. **Server** (mặc định `http://localhost:5000`, HTTP/2):
   ```powershell
   dotnet run --project Server --no-build
   ```
3. **Client:**
   - Hợp lệ (exit `0`):
     ```powershell
     dotnet run --project Client --no-build -- P101 25
     ```
   - Kiểm tra lỗi `InvalidArgument` (exit `3`):
     ```powershell
     dotnet run --project Client --no-build -- "   " 10
     cmd /c 'dotnet run --project Client --no-build -- "" 10'
     dotnet run --project Client --no-build -- P101 0
     dotnet run --project Client --no-build -- P101 -3
     ```
   - Có thể chỉ định URL server khác qua tham số thứ 3 hoặc biến môi trường `GRPC_SERVER_URL`.
   - Kiểm tra JSON lỗi cú pháp (`requeue=false`): bơm `{bad json` vào hàng đợi `exam.rooms` qua RabbitMQ Management (`http://localhost:15672`, tài khoản `guest`/`guest`), sau đó gửi tiếp `P303 15` để xác nhận Worker vẫn nhận bình thường.
   - Lưu ý trên máy hiện tại nếu thiếu `Microsoft.NETCore.App 10.0.15` (chỉ có `10.0.11` và `11.0.0`), chạy `Server`/`Worker` với `$env:DOTNET_ROLL_FORWARD = "Major"` hoặc cờ `dotnet --roll-forward Major`.

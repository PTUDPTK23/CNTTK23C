# Bài kiểm tra số 2 – Mã đề 09: Chuẩn bị phòng thi

## 1. Thông tin sinh viên
- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Mã sinh viên:** DTC245200428
- **Lớp:** CNTTK23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Bài kiểm tra số 2**
- **Mã đề:** 09 – Chuẩn bị phòng thi

## 2. Mô tả ngắn gọn chức năng chương trình
Chương trình mô phỏng quy trình chuẩn bị phòng thi:
- `Client` nhận mã phòng và số bàn từ dòng lệnh, gửi yêu cầu qua gRPC (deadline 3 giây) và hiển thị mã phiếu nhận về.
- `Server` kiểm tra dữ liệu đầu vào (`InvalidArgument` nếu mã phòng trống/chỉ có khoảng trắng hoặc số bàn nhỏ hơn 1), sinh mã phiếu `Guid`, đóng gói JSON UTF-8 và gửi vào hàng đợi `exam.rooms` trên RabbitMQ với publisher confirms.
- `Worker` chạy độc lập, nhận thông điệp từ `exam.rooms`, giải mã JSON, in thông tin phiếu ra console và dùng `autoAck: false` (gửi `BasicAckAsync` khi hợp lệ, `BasicRejectAsync` với `requeue: false` nếu JSON sai cú pháp).

## 3. Cấu trúc Client, Server và Worker
- `Protos/examroom.proto`: Hợp đồng gRPC (`proto3`, `ExamRoomService.PrepareExamRoom`).
- `Client/`: Ứng dụng console gọi gRPC và xử lý `RpcException` (`DeadlineExceeded`, `InvalidArgument`, `Unavailable`).
- `Server/`: Dịch vụ gRPC (`Services/ExamRoomGrpcService.cs`, `Program.cs`) lắng nghe HTTP/2 tại `http://localhost:5000` và đẩy thông điệp vào RabbitMQ.
- `Worker/`: Dịch vụ nền `BackgroundService` (`Worker.cs`, `Program.cs`) tiêu thụ hàng đợi `exam.rooms`.

## 4. Yêu cầu môi trường
- .NET 10 SDK (`net10.0`).
- RabbitMQ trên `127.0.0.1:5672` (hoặc container `rabbitmq:3-management`, giao diện quản trị `http://localhost:15672`).
- Thư mục `offline-feed` và `NuGet.Config` đi kèm.

## 5. Hướng dẫn build và chạy
> Hướng dẫn gốc của giáo viên: Giải nén toàn bộ gói rồi mở `Test02Starter.slnx`. Máy cần có .NET 10 SDK và RabbitMQ trên localhost. NuGet sử dụng thư mục `offline-feed` đi kèm.

Tại thư mục chứa `Test02Starter.slnx`:
```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Chạy trên 3 cửa sổ Terminal độc lập (khởi động Worker trước Server):
```powershell
# Terminal 1 - Worker
dotnet run --project Worker --no-build

# Terminal 2 - Server
dotnet run --project Server --no-build

# Terminal 3 - Client
dotnet run --project Client --no-build -- A101 30
```

## 6. Một số câu lệnh kiểm thử
```powershell
# Yêu cầu hợp lệ
dotnet run --project Client --no-build -- B202 40
dotnet run --project Client --no-build -- C303 50

# Dữ liệu không hợp lệ (trả về InvalidArgument)
dotnet run --project Client --no-build -- "   " 30
dotnet run --project Client --no-build -- A101 0
dotnet run --project Client --no-build -- A101 -10
```

## 7. Kết quả thực tế ngắn gọn
- Build solution sạch với 0 cảnh báo, 0 lỗi.
- Sau khi chuyển cấu hình RabbitMQ sang `127.0.0.1`, kết nối và xử lý phiếu nhanh hơn rõ rệt so với `localhost` (không bị trễ phân giải tên miền).
- Các ca kiểm thử hợp lệ, `InvalidArgument`, chạy Worker độc lập trước/sau Server, `DeadlineExceeded` (3 giây) và từ chối JSON sai cú pháp (`requeue: false`) đều hoạt động đúng yêu cầu đề bài.

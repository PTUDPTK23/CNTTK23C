# Bài kiểm tra số 2 — Mã đề 09: Chuẩn bị phòng thi

Giải nén toàn bộ gói rồi mở `Test02Starter.slnx`. Bài làm nằm trong ba project `Client`, `Server`, `Worker` và dùng chung một hợp đồng `.proto`.

Máy cần có .NET 10 SDK và RabbitMQ trên `localhost` (mặc định `guest` / `guest`, cổng `5672`). Trong thư mục chứa solution, chạy:

    dotnet restore Test02Starter.slnx
    dotnet build Test02Starter.slnx --no-restore

NuGet sử dụng thư mục `offline-feed` đi kèm. Nộp toàn bộ mã nguồn của solution theo đề.

## Cách chạy

Mở ba terminal tại thư mục chứa solution:

    # Terminal 1 — worker có thể chạy trước dịch vụ gRPC
    dotnet run --project Worker

    # Terminal 2 — dịch vụ gRPC, mặc định http://localhost:5200
    dotnet run --project Server

    # Terminal 3 — máy khách: <mã phòng> <số bàn> [địa chỉ máy chủ]
    dotnet run --project Client -- P101 30

Có thể đổi địa chỉ máy chủ gRPC bằng tham số thứ ba của `Client` hoặc biến môi trường `EXAM_SERVER_URL`. Máy chủ có thể đổi cổng bằng `--urls` hoặc `ASPNETCORE_URLS`; cấu hình RabbitMQ dùng khóa `RabbitMQ:HostName` (biến môi trường `RabbitMQ__HostName`).

Ví dụ kết quả:

    # Client
    Ma phieu: 145e15ab0df148ad8f31af2450f92b84

    # Worker
    [TICKET] TicketId=145e15ab0df148ad8f31af2450f92b84 | RoomCode=P101 | DeskCount=30

## Nội dung đã hiện thực

- `Client/Protos/exam_room.proto`: hợp đồng dùng chung, RPC unary `PrepareExamRoom`; request có `room_code`, `desk_count`, reply có `ticket_id`.
- `Server`: sinh lớp cơ sở từ `.proto` (`GrpcServices="Server"`), `ExamRoomPreparerService` kế thừa lớp cơ sở, đăng ký `AddGrpc()` / `MapGrpcService`.
  - Kiểm tra mã phòng rỗng hoặc chỉ khoảng trắng, số bàn `< 1` → `InvalidArgument` trước khi gửi RabbitMQ.
  - Sinh mã phiếu mới bằng GUID, tạo JSON `{ TicketId, RoomCode, DeskCount }`, khai báo hàng đợi `exam.rooms` (durable) và gửi qua default exchange với routing key `exam.rooms`; bật publisher confirm và chỉ trả lời sau khi gửi hoàn tất.
- `Client`: nhận mã phòng, số bàn từ dòng lệnh, gọi stub với deadline 3 giây; phân biệt thông báo `DeadlineExceeded` và `InvalidArgument`.
- `Worker`: `BackgroundService` độc lập, tự kết nối RabbitMQ, khai báo và consume `exam.rooms` với `autoAck: false`.
  - JSON hợp lệ: ghi một dòng gồm mã phiếu, mã phòng, số bàn rồi mới `BasicAck`.
  - JSON sai cú pháp/thiếu trường: bắt lỗi, `BasicNack` với `requeue: false`, worker tiếp tục nhận phiếu kế tiếp.

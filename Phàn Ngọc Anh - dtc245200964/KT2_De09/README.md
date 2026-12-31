# KT2 - De09: Chuẩn bị phòng thi

- Sinh viên: Phàn Ngọc Anh
- MSSV: DTC245200964
- Lớp: CNTT K23C

## Cấu trúc thư mục
- `Protos/exam_room.proto`: Định nghĩa gRPC service `ExamRoomService` (`PrepareExamRoom`)
- `Server/`: Dịch vụ gRPC chạy trên cổng 5000 (HTTP/2), kiểm tra dữ liệu và gửi thông điệp JSON vào hàng đợi `exam.rooms`
- `Client/`: Ứng dụng máy khách gọi gRPC với deadline 3 giây
- `Worker/`: Tiến trình nền lắng nghe hàng đợi `exam.rooms`, xử lý và ack thủ công

## Cách chạy
```bash
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Chạy trên 3 cửa sổ terminal:
1. Worker: `dotnet run --project Worker --no-build`
2. Server: `dotnet run --project Server --no-build`
3. Client: `dotnet run --project Client --no-build -- P101 30`

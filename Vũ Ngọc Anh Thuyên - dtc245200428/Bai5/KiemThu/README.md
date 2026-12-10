# Thư mục Kiểm thử (`KiemThu`)

Thư mục này được giữ chỗ cho file kiểm thử tự động `KichBanTest.cs` (24 ca kiểm thử của giảng viên, nếu được cung cấp).

## Trạng thái hiện tại
- File gốc `KichBanTest.cs` của giảng viên **chưa tồn tại** trong workspace khi khởi tạo bài tập.
- Khi có file `KichBanTest.cs` từ giảng viên, đặt trực tiếp vào thư mục này (`Bai5/KiemThu/KichBanTest.cs`) và chạy theo tài liệu hướng dẫn:

```powershell
dotnet run KichBanTest.cs -- calc
dotnet run KichBanTest.cs -- edusubmit
```

## Bộ kiểm thử thay thế (tự động)
Trong lúc chưa có `KichBanTest.cs`, sử dụng script `TuKiemThu.ps1` (trong thư mục này) để kiểm tra tự động toàn bộ các luồng của `CalcGrpc` và `GrpcSubmissionSystem` (bao gồm cả **BT1 GetSubmissionHistory** và các ca lỗi).

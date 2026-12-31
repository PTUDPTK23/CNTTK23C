# Đề 10 – Giao nước uống

Dương Minh Quang · DTC245200225 · CNTT K23C

Cần .NET 10 SDK và RabbitMQ đang chạy ở `localhost:5672`.
Từ thư mục chứa `Test02Starter.slnx`, chạy

```powershell
dotnet build Test02Starter.slnx
```

Chạy mỗi lệnh dưới đây trong một terminal riêng. Khi Worker đã chờ phiếu và Server đã lắng nghe trên cổng 5010, chạy Client.

```powershell
dotnet run --project Worker --no-build
dotnet run --project Server --no-build
dotnet run --project Client --no-build -- "Văn phòng khoa" 3
```

Mã phiếu trên Client và Worker phải trùng nhau. Thử đổi số bình thành 0 để kiểm tra lỗi `InvalidArgument`.

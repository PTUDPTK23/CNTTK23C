# Bài kiểm tra số 2 - Mã đề 10

Solution gồm console Client, gRPC Server và RabbitMQ Worker. Server nhận yêu cầu tại
`http://localhost:5000` qua HTTP/2; RabbitMQ dùng `localhost`, queue `office.water`.

## Khôi phục và build

Chạy tại thư mục chứa `Test02Starter.slnx`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

NuGet được cấu hình chỉ dùng thư mục `offline-feed`.

## Chạy

Khởi động RabbitMQ trên localhost, sau đó mở ba terminal tại thư mục solution:

```powershell
dotnet run --project .\Worker\Worker.csproj
dotnet run --project .\Server\Server.csproj
dotnet run --project .\Client\Client.csproj -- "Phòng 101" 5
```

Client in mã phiếu khi thành công. Nếu thiếu tham số hoặc số bình không phải số nguyên,
Client in hướng dẫn sử dụng.

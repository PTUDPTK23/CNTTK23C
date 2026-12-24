# TaskQueueDemo

Demo task queue dùng .NET Worker Service và RabbitMQ.Client 7.2.2.

## Tạo khung solution bằng CLI

Chạy các lệnh sau trong thư mục `Bai6\TaskQueueDemo`:

```powershell
dotnet new sln -n TaskQueueDemo
dotnet new classlib -n Messaging.Contracts -o src\Messaging.Contracts
dotnet new console -n MessageSender -o src\MessageSender
dotnet new worker -n TaskProcessor -o src\TaskProcessor

dotnet sln add src\Messaging.Contracts\Messaging.Contracts.csproj
dotnet sln add src\MessageSender\MessageSender.csproj
dotnet sln add src\TaskProcessor\TaskProcessor.csproj

dotnet add src\MessageSender\MessageSender.csproj reference src\Messaging.Contracts\Messaging.Contracts.csproj
dotnet add src\TaskProcessor\TaskProcessor.csproj reference src\Messaging.Contracts\Messaging.Contracts.csproj
dotnet add src\MessageSender\MessageSender.csproj package RabbitMQ.Client --version 7.2.2
dotnet add src\TaskProcessor\TaskProcessor.csproj package RabbitMQ.Client --version 7.2.2
```

## Chạy

Khởi động RabbitMQ trước, sau đó chạy processor:

```powershell
dotnet run --project src\TaskProcessor
```

Gửi 5 task mặc định:

```powershell
dotnet run --project src\MessageSender
```

Các ví dụ gửi tùy chỉnh:

```powershell
dotnet run --project src\MessageSender -- 3 gap 3
dotnet run --project src\MessageSender -- 1 tam-thoi
dotnet run --project src\MessageSender -- hong
```

`hong` gửi một payload JSON lỗi; processor ghi cảnh báo và từ chối message
không phát lại (`requeue: false`). RabbitMQ host mặc định là `localhost`;
ghi đè bằng biến môi trường `RabbitMQ__HostName`. Tham số worker có thể
được chỉnh trong `src\TaskProcessor\appsettings.json`.

# Bài 6 - Hàng đợi RabbitMQ và Worker Service

Workspace này gồm hai solution hoàn chỉnh:

- `TaskQueueDemo/`: minh họa Producer, Consumer, ACK/NACK và Prefetch.
- `EduSubmit/`: hệ thống nộp bài/chấm bài bất đồng bộ bằng ASP.NET Core và RabbitMQ.

## Yêu cầu môi trường

- .NET SDK 10 trở lên.
- Docker Desktop.
- RabbitMQ image `rabbitmq:3-management`.

## Chạy RabbitMQ

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Mở [http://localhost:15672](http://localhost:15672/) với `guest` / `guest`.

## Build

```powershell
dotnet restore .\TaskQueueDemo\TaskQueueDemo.slnx --source https://api.nuget.org/v3/index.json
dotnet build .\TaskQueueDemo\TaskQueueDemo.slnx --no-restore

dotnet restore .\EduSubmit\AsyncQueueSubmissionSystem.slnx --source https://api.nuget.org/v3/index.json
dotnet build .\EduSubmit\AsyncQueueSubmissionSystem.slnx --no-restore
```

Chi tiết chạy từng project nằm trong README của hai solution.

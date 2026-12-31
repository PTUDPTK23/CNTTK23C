# WaterDelivery

Bài kiểm tra số 2 - mã đề 10: gRPC unary kết hợp RabbitMQ.

## Chạy

```powershell
docker compose up -d
dotnet build WaterDelivery.slnx
dotnet run --project src/Water.Worker
dotnet run --project src/Water.Grpc
dotnet run --project src/Water.Client -- "Toa A" 5
```

Client đặt deadline 3 giây, server trả `InvalidArgument` nếu địa điểm rỗng hoặc số bình nhỏ hơn 1. Worker dùng manual ack; JSON lỗi sẽ bị nack với `requeue=false`.

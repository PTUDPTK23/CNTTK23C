# Bài kiểm tra số 2 — Mã đề 10 (Giao nước uống)

- **Sinh viên:** Lương Hải Anh (dtc245200257)
- **Công nghệ:** .NET 10, gRPC, RabbitMQ.Client 7.1.2

## Cách chạy

1. Đảm bảo RabbitMQ đang chạy trên localhost:5672.
2. Build solution:
   `powershell
   dotnet build Test02Starter.slnx
   `
3. Chạy Worker (có thể khởi động trước Server):
   `powershell
   dotnet run --project Worker
   `
4. Chạy gRPC Server:
   `powershell
   dotnet run --project Server
   `
5. Chạy Client:
   `powershell
   dotnet run --project Client -- "Phong 302 - Toa A" 5
   `

## Ảnh kết quả kiểm thử

### 1. Client: Yêu cầu hợp lệ & kiểm tra InvalidArgument
![Client Valid and InvalidArgument](./screenshots/test1_client_valid_invalid.png)

### 2. Worker: Khởi động trước Server, giải mã JSON, Manual Ack & từ chối JSON lỗi (equeue=false)
![Worker JSON Decode and Ack/Nack](./screenshots/test2_worker_ack_nack.png)

### 3. Client Deadline 3 giây (DeadlineExceeded) & Server HTTP/2
![Client 3s DeadlineExceeded and Server](./screenshots/test3_deadline_server.png)

# Bài 6 – RabbitMQ và Worker Service

## 1. Giới thiệu

Bài tập xây dựng ứng dụng xử lý công việc bất đồng bộ sử dụng RabbitMQ làm hệ thống hàng đợi thông điệp.

Hệ thống gồm ba project:

- **Messaging.Contracts:** Chứa cấu trúc thông điệp và tên hàng đợi dùng chung.
- **MessageSender:** Ứng dụng gửi công việc vào RabbitMQ.
- **TaskProcessor:** Worker Service nhận và xử lý công việc từ hàng đợi.

Công nghệ sử dụng:

- .NET 10
- C#
- RabbitMQ
- RabbitMQ.Client 7.2.2
- Docker

## 2. Cấu trúc project

```text
TaskQueueDemo/
├── TaskQueueDemo.slnx
├── README.md
└── src/
    ├── Messaging.Contracts/
    │   └── TaskMessage.cs
    ├── MessageSender/
    │   ├── Program.cs
    │   └── MessageSender.csproj
    └── TaskProcessor/
        ├── Program.cs
        ├── QueueWorker.cs
        ├── appsettings.json
        └── TaskProcessor.csproj
```

## 3. Khởi chạy RabbitMQ bằng Docker

Sử dụng Docker để chạy RabbitMQ Management:

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Thông tin truy cập RabbitMQ Management:

- Địa chỉ: http://localhost:15672
- Username: guest
- Password: guest
- AMQP Port: 5672
- Management Port: 15672

## 4. Tạo Solution và các project

Tạo Solution `TaskQueueDemo.slnx` và ba project:

- Messaging.Contracts: Class Library.
- MessageSender: Console Application.
- TaskProcessor: Worker Service.

Thêm các project vào Solution và thiết lập tham chiếu đến `Messaging.Contracts`.

Cài đặt thư viện RabbitMQ.Client phiên bản 7.2.2 cho hai project MessageSender và TaskProcessor.

## 5. Xây dựng Messaging.Contracts

Tạo file `TaskMessage.cs` để định nghĩa tên hàng đợi và cấu trúc thông điệp dùng chung.

```csharp
namespace Messaging.Contracts;

public static class QueueNames
{
    public const string TaskQueue = "demo.task.queue";
}

public sealed record TaskMessage(
    string TaskId,
    string TaskName,
    int Priority,
    DateTimeOffset CreatedAt);
```

Thông điệp gồm mã công việc, tên công việc, độ ưu tiên và thời gian tạo.

## 6. Xây dựng MessageSender

MessageSender thực hiện các nhiệm vụ:

- Kết nối đến RabbitMQ.
- Khai báo hàng đợi `demo.task.queue`.
- Tạo thông điệp công việc.
- Chuyển đổi thông điệp sang định dạng JSON.
- Gửi thông điệp vào hàng đợi thông qua Default Exchange.
- Đánh dấu thông điệp Persistent để hỗ trợ lưu trữ bền vững.

Chương trình hỗ trợ gửi nhiều công việc và gửi thông điệp phục vụ kiểm thử ACK/NACK.

Các lệnh chạy:

Gửi 5 công việc:

```powershell
dotnet run --project src/MessageSender -- 5
```

Gửi một công việc tạm thời để kiểm tra NACK và requeue:

```powershell
dotnet run --project src/MessageSender -- 1 tam-thoi
```

Gửi thông điệp JSON không hợp lệ:

```powershell
dotnet run --project src/MessageSender -- hong
```

## 7. Xây dựng TaskProcessor

TaskProcessor sử dụng Worker Service và BackgroundService để nhận thông điệp từ RabbitMQ.

Các nhiệm vụ chính:

- Kết nối đến RabbitMQ.
- Khai báo hàng đợi cần nhận thông điệp.
- Tạo AsyncEventingBasicConsumer.
- Nhận và giải mã thông điệp JSON thành TaskMessage.
- Xử lý công việc.
- Gửi ACK khi xử lý thành công.
- Gửi NACK khi thông điệp không hợp lệ hoặc cần thử lại.

Worker sử dụng `autoAck: false` để chủ động xác nhận thông điệp sau khi xử lý.

## 8. Xử lý ACK và NACK

Hệ thống sử dụng cơ chế xác nhận thông điệp:

- **ACK:** Xác nhận xử lý thành công, RabbitMQ loại bỏ thông điệp khỏi hàng đợi.
- **NACK với requeue = true:** Đưa thông điệp trở lại hàng đợi để thử xử lý lại.
- **NACK với requeue = false:** Không đưa thông điệp trở lại hàng đợi.

Các trường hợp đã thực hiện:

1. Gửi công việc bình thường và xác nhận Worker xử lý thành công.
2. Gửi công việc tạm thời, Worker thực hiện NACK và đưa thông điệp trở lại hàng đợi.
3. Gửi thông điệp JSON không hợp lệ, Worker thực hiện NACK với `requeue = false`.

## 9. Cấu hình Worker và vòng đời kết nối

Cấu hình được đặt trong file `src/TaskProcessor/appsettings.json`:

```json
{
  "RabbitMQ": {
    "HostName": "localhost"
  },
  "Worker": {
    "Name": "W1",
    "DelaySeconds": 2,
    "PrefetchCount": 1
  }
}
```

Các thông số:

- `RabbitMQ:HostName`: Địa chỉ RabbitMQ.
- `Worker:Name`: Tên Worker.
- `Worker:DelaySeconds`: Thời gian xử lý mỗi công việc.
- `Worker:PrefetchCount`: Số lượng thông điệp Worker nhận trước khi xác nhận.

Có thể ghi đè cấu hình bằng biến môi trường:

```powershell
$env:RabbitMQ__HostName="10.0.0.5"
```

Có thể thay đổi tên Worker khi chạy:

```powershell
dotnet run --project src/TaskProcessor -- --Worker:Name=W2
```

Connection được đăng ký Singleton để sử dụng trong vòng đời ứng dụng. Worker sử dụng cấu hình được cung cấp và đóng tài nguyên khi ứng dụng dừng.

## 10. Kiểm thử nhiều Worker và Prefetch

Chạy Worker thứ nhất:

```powershell
dotnet run --project src/TaskProcessor
```

Chạy Worker thứ hai ở một cửa sổ PowerShell khác:

```powershell
dotnet run --project src/TaskProcessor -- --Worker:Name=W2
```

Gửi 5 công việc:

```powershell
dotnet run --project src/MessageSender -- 5
```

Kết quả kiểm thử:

- Hai Worker cùng nhận công việc từ hàng đợi.
- Các công việc được phân phối cho cả W1 và W2.
- PrefetchCount được đặt bằng 1.
- Các công việc được xử lý và xác nhận bằng ACK.
- Sau khi xử lý xong, số lượng Ready và Unacked trong RabbitMQ đều bằng 0.

## 11. Phá thử TaskQueueDemo

Mục đích: kiểm tra hành vi của RabbitMQ và Worker khi cấu hình sai hoặc xảy ra sự cố.

| Tình huống | Dự đoán | Kết quả | Giải thích |
|---|---|---|---|
| Đặt `autoAck: true`, dừng Worker khi đang xử lý | Thông điệp có thể bị mất. | Thông điệp bị mất sau khi Worker dừng, số lượng Ready giảm. | RabbitMQ xóa thông điệp ngay khi giao cho Consumer. |
| Quên gọi `BasicAckAsync` | Unacked tăng và thông điệp chưa được xác nhận. | Unacked tăng lên 1. Khi dừng Worker, thông điệp được đưa lại hàng đợi Ready. | RabbitMQ chờ Consumer xác nhận xử lý. |
| Receiver khai báo sai tên hàng đợi | Worker không nhận được thông điệp từ hàng đợi chính. | Worker chờ nhận thông điệp ở hàng đợi mới, trong khi hàng đợi chính vẫn còn thông điệp. | Khai báo tên khác có thể tạo ra một hàng đợi mới. |
| Khai báo lại hàng đợi với `durable: false` | RabbitMQ phát sinh lỗi 406. | Xuất hiện lỗi `PRECONDITION_FAILED`, Worker không thể khai báo lại hàng đợi với cấu hình khác. | Các tham số khai báo hàng đợi phải tương thích với hàng đợi đã tồn tại. |

## 12. Kết quả đã thực hiện

- Tạo Solution và ba project theo yêu cầu.
- Cấu hình RabbitMQ chạy bằng Docker.
- Xây dựng cấu trúc thông điệp dùng chung.
- Kết nối MessageSender với RabbitMQ.
- Khai báo hàng đợi và gửi thông điệp JSON.
- Xây dựng Worker Service nhận và xử lý thông điệp.
- Thực hiện ACK và NACK.
- Kiểm thử thông điệp hợp lệ và không hợp lệ.
- Cấu hình Worker thông qua appsettings.json.
- Kiểm thử hai Worker cùng xử lý công việc với PrefetchCount = 1.
- Hoàn thiện bảng phân tích các tình huống phá thử RabbitMQ.

## 13. Cách chạy chương trình

**Bước 1:** Khởi chạy RabbitMQ bằng Docker.

**Bước 2:** Mở Terminal tại thư mục TaskQueueDemo và build Solution:

```powershell
dotnet build TaskQueueDemo.slnx
```

**Bước 3:** Chạy Worker:

```powershell
dotnet run --project src/TaskProcessor
```

**Bước 4:** Mở Terminal khác và gửi công việc:

```powershell
dotnet run --project src/MessageSender -- 5
```

**Bước 5:** Theo dõi kết quả xử lý trong Terminal của Worker và RabbitMQ Management tại http://localhost:15672.

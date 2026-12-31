# TaskQueueDemo – RabbitMQ Task Queue

## 1. Thông tin bài thực hành

- **Học phần:** Phát triển ứng dụng phân tán
- **Bài:** Bai6 – Message Queue
- **Phần:** PI 6.2 – TaskQueueDemo
- **Sinh viên:** Chu Thị Thảo
- **Mã sinh viên:** dtc245200040
- **Lớp:** CNTTK23C

## 2. Mục tiêu

Xây dựng ứng dụng xử lý công việc bất đồng bộ sử dụng RabbitMQ làm Message Broker.

Ứng dụng gồm:
- `MessageSender`: tạo và gửi message vào RabbitMQ.
- `TaskProcessor`: Worker nhận và xử lý message.
- `Messaging.Contracts`: định nghĩa cấu trúc message dùng chung.

Các nội dung thực hành:
- Gửi message JSON qua RabbitMQ.
- Sử dụng message persistent và queue durable.
- Xử lý message bằng `BackgroundService`.
- Sử dụng `AsyncEventingBasicConsumer`.
- ACK khi xử lý thành công.
- NACK với `requeue = true` khi xảy ra lỗi tạm thời.
- NACK với `requeue = false` khi message JSON không hợp lệ.
- Cấu hình Prefetch và chạy nhiều Worker cùng tiêu thụ một Queue.

## 3. Cấu trúc dự án

```text
TaskQueueDemo/
├── TaskQueueDemo.slnx
├── src/
│   ├── Messaging.Contracts/
│   │   ├── Messaging.Contracts.csproj
│   │   └── TaskMessage.cs
│   ├── MessageSender/
│   │   ├── MessageSender.csproj
│   │   └── Program.cs
│   └── TaskProcessor/
│       ├── TaskProcessor.csproj
│       ├── Program.cs
│       ├── Worker.cs
│       └── appsettings.json
└── README.md
```

## 4. Công nghệ sử dụng

- .NET 10
- C#
- RabbitMQ 4 – Management
- RabbitMQ.Client 7.2.2
- Docker
- Visual Studio Code

## 5. Kiến trúc và luồng xử lý

Ứng dụng hoạt động theo luồng:

1. `MessageSender` tạo đối tượng `TaskMessage`.
2. Message được chuyển thành JSON và mã hóa UTF-8.
3. `MessageSender` gửi message đến Queue `demo.task.queue` thông qua default exchange.
4. RabbitMQ lưu message trong Queue và phân phối cho các Worker đang hoạt động.
5. `TaskProcessor` nhận message, xử lý công việc và gửi ACK hoặc NACK về RabbitMQ.

### Các thành phần

| Thành phần | Chức năng |
|---|---|
| Messaging.Contracts | Chứa QueueNames và TaskMessage |
| MessageSender | Tạo và publish message |
| TaskProcessor | Nhận và xử lý message |
| RabbitMQ | Lưu trữ, phân phối message |

### Cấu trúc TaskMessage

Message gồm các thuộc tính:

- `TaskId`: mã định danh công việc.
- `TaskName`: tên công việc.
- `Priority`: mức ưu tiên từ 1 đến 3.
- `CreatedAt`: thời điểm tạo message.

## 6. Cài đặt và chạy chương trình

### 6.1. Khởi động RabbitMQ bằng Docker

```powershell
docker run -d --name bai6-rabbitmq `
  -p 5672:5672 `
  -p 15672:15672 `
  rabbitmq:4-management
```

Nếu container đã tồn tại và đang dừng:

```powershell
docker start bai6-rabbitmq
```

Kiểm tra RabbitMQ:

```powershell
docker exec bai6-rabbitmq rabbitmq-diagnostics ping
```

Kết quả mong đợi:

```text
Ping succeeded
```

RabbitMQ Management:

- URL: http://localhost:15672
- Username: `guest`
- Password: `guest`

### 6.2. Build solution

Tại thư mục `TaskQueueDemo`:

```powershell
dotnet build .\TaskQueueDemo.slnx
```

Kết quả mong đợi: `Build succeeded`.

### 6.3. Chạy MessageSender

```powershell
dotnet run --project .\src\MessageSender\MessageSender.csproj
```

Chương trình gửi 5 message vào Queue `demo.task.queue`.

### 6.4. Chạy TaskProcessor

Mở một cửa sổ PowerShell khác:

```powershell
dotnet run --project .\src\TaskProcessor\TaskProcessor.csproj
```

Worker kết nối RabbitMQ và bắt đầu nhận message.

### 6.5. Chạy hai Worker

Mở thêm một cửa sổ PowerShell và chạy:

```powershell
dotnet run --project .\src\TaskProcessor\TaskProcessor.csproj
```

Hai Worker cùng tiêu thụ Queue `demo.task.queue`. RabbitMQ phân phối message cho các consumer đang hoạt động.

## 7. Cấu hình Worker

File `src/TaskProcessor/appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.Hosting.Lifetime": "Information"
    }
  },
  "RabbitMQ": {
    "HostName": "localhost",
    "WorkerName": "Worker-1",
    "DelaySeconds": 2,
    "PrefetchCount": 1
  }
}
```

| Cấu hình | Ý nghĩa |
|---|---|
| HostName | Địa chỉ RabbitMQ |
| WorkerName | Tên Worker |
| DelaySeconds | Thời gian xử lý mặc định |
| PrefetchCount | Số message tối đa Worker nhận trước khi ACK |

## 8. Cơ chế ACK và NACK

### 8.1. ACK khi xử lý thành công

Khi xử lý message thành công, Worker gọi:

```csharp
await channel.BasicAckAsync(
    deliveryTag: eventArgs.DeliveryTag,
    multiple: false,
    cancellationToken: stoppingToken);
```

RabbitMQ xóa message khỏi Queue sau khi nhận ACK.

### 8.2. NACK khi JSON không hợp lệ

Khi không thể deserialize JSON, Worker gọi:

```csharp
await channel.BasicNackAsync(
    deliveryTag: eventArgs.DeliveryTag,
    multiple: false,
    requeue: false,
    cancellationToken: stoppingToken);
```

Message bị từ chối và không được đưa trở lại Queue.

### 8.3. NACK khi xảy ra lỗi tạm thời

Khi xử lý xảy ra lỗi tạm thời, Worker gọi:

```csharp
await channel.BasicNackAsync(
    deliveryTag: eventArgs.DeliveryTag,
    multiple: false,
    requeue: true,
    cancellationToken: stoppingToken);
```

Message được RabbitMQ đưa trở lại Queue để có thể được xử lý lại.

**Lưu ý:** Trong thử nghiệm `REQUEUE-TEST`, lỗi giả lập luôn xảy ra nên message có thể được nhận lại liên tục. Cần dừng Worker sau khi quan sát được việc nhận lại message.

## 9. Kiểm thử Priority

Message có thuộc tính `Priority` với các mức từ 1 đến 3.

Worker áp dụng thời gian xử lý:
- Priority 3: 1 giây.
- Priority 1 và 2: sử dụng `DelaySeconds` (mặc định 2 giây).

Kết quả log đã quan sát cho thấy các mức Priority được ghi nhận và thời gian xử lý thay đổi tương ứng.

**Lưu ý:** Đây là thử nghiệm thay đổi thời gian xử lý theo Priority trong Worker, không phải cơ chế RabbitMQ tự sắp xếp thứ tự message theo độ ưu tiên.

## 10. Kết quả kiểm thử

| STT | Nội dung kiểm thử | Kết quả mong đợi |
|---|---|---|
| 1 | Gửi 5 message hợp lệ | Queue có 5 message Ready |
| 2 | Chạy Worker xử lý message | Ready = 0, Unacked = 0 |
| 3 | Chạy hai Worker | Hai Consumer cùng hoạt động |
| 4 | Kiểm thử Priority | Log thể hiện Priority và thời gian xử lý tương ứng |
| 5 | Gửi JSON không hợp lệ | Worker NACK với requeue = false |
| 6 | Gửi REQUEUE-TEST | Worker NACK với requeue = true, message được nhận lại |

## 11. Thí nghiệm “Phá thử”

| STT | Thí nghiệm | Hiện tượng quan sát | Nguyên nhân |
|---|---|---|---|
| 1 | Bật `autoAck = true`, sau đó dừng Worker khi đang xử lý | Message có thể bị mất dù công việc chưa hoàn thành | RabbitMQ tự ACK khi giao message |
| 2 | Không gửi ACK sau khi xử lý thành công | Message ở trạng thái Unacked; khi consumer mất kết nối, message được đưa lại Queue | RabbitMQ chưa nhận ACK |
| 3 | Khai báo sai tên Queue | Message không được Worker nhận từ Queue mong muốn | Tên Queue không khớp |
| 4 | Khai báo Queue với thuộc tính durable không giống Queue đã tồn tại | RabbitMQ có thể báo lỗi `PRECONDITION_FAILED` – mã 406 | Không thể khai báo lại Queue với thuộc tính không tương thích |
| 5 | Gửi message persistent vào Queue durable rồi khởi động lại RabbitMQ | Message chưa được ACK có thể vẫn còn sau khi broker khởi động lại | Queue durable và message persistent hỗ trợ lưu trữ bền vững |

Các thí nghiệm trong bảng là nội dung phân tích cơ chế RabbitMQ; chỉ đánh dấu đã thực hiện đối với những thí nghiệm có ảnh hoặc log minh chứng thực tế.

## 12. Kết luận

Đã xây dựng ứng dụng TaskQueueDemo sử dụng RabbitMQ để gửi và xử lý message bất đồng bộ.

Qua bài thực hành, ứng dụng đã triển khai được:
- Publisher gửi message JSON.
- Worker nhận và xử lý message bất đồng bộ.
- ACK khi xử lý thành công.
- NACK với hai chế độ requeue khác nhau.
- Prefetch và nhiều Worker cùng tiêu thụ một Queue.
- Thử nghiệm thay đổi thời gian xử lý theo Priority.

Bài thực hành giúp hiểu rõ hơn cơ chế Message Queue, xác nhận xử lý message và khả năng phục hồi khi Worker gặp lỗi.

## 13. Danh sách ảnh minh chứng

Ảnh minh chứng được lưu tại thư mục `../images/`.

| STT | Tên ảnh | Nội dung |
|---|---|---|
| 1 | P2_01_ProjectStructure.png | Cấu trúc Solution và Project |
| 2 | P2_02_ProjectReferences.png | Tham chiếu giữa các Project |
| 3 | P2_03_RabbitMQPackage.png | Cài đặt RabbitMQ.Client |
| 4 | P2_04_SolutionBuild.png | Kết quả Build Solution |
| 5 | P2_05_TaskMessageContract.png | Cấu trúc TaskMessage |
| 6 | P2_06_DockerRabbitMQ.png | Khởi động RabbitMQ bằng Docker |
| 7 | P2_07_RabbitMQManagement.png | Giao diện RabbitMQ Management |
| 8 | P2_08_MessageSender.png | MessageSender gửi message |
| 9 | P2_09_QueueReady5.png | Queue có 5 message |
| 10 | P2_10_TaskProcessorWorker.png | Worker nhận và xử lý message |
| 11 | P2_11_QueueAfterProcessing.png | Queue sau khi xử lý |
| 12 | P2_12_QueueReady10.png | Queue có 10 message |
| 13 | P2_13_Worker1.png | Worker 1 hoạt động |
| 14 | P2_14_Worker2.png | Worker 2 hoạt động |
| 15 | P2_15_TwoWorkersQueueEmpty.png | Hai Worker xử lý Queue |
| 16 | P2_16_PriorityProcessingCode.png | Code xử lý Priority |
| 17 | P2_17_PriorityProcessingResult.png | Kết quả xử lý Priority |
| 18 | P2_18_InvalidJsonPublished.png | Gửi JSON không hợp lệ |
| 19 | P2_19_InvalidJsonNack.png | Worker NACK JSON lỗi |
| 20 | P2_20_QueueAfterInvalidNack.png | Queue sau NACK không requeue |
| 21 | P2_21_RequeueTrue.png | Queue sau NACK requeue=true |


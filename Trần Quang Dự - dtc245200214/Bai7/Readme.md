# Bài 7 — Event-Driven Architecture với RabbitMQ & SignalR (.NET 10)

- **Sinh viên:** Trần Quang Dự
- **MSSV:** `dtc245200214`
- **Lớp:** CNTT K23C — Trường Đại học Công Nghệ Thông Tin và Truyền Thông (ICTU)
- **Môi trường:** .NET 10, RabbitMQ 3.13.7 (Management UI `http://localhost:15672`), ASP.NET Core SignalR, VS Code REST Client (`requests.http`)

## 1. Cấu trúc thư mục

```text
Bai7/
├── README.md
├── anh/
│   ├── B1.png
│   ├── B2.png
│   ├── B3.png
│   ├── B3 (2).png
│   ├── B4.png
│   ├── B5.png
│   ├── B6.png
│   ├── B6 (2).png
│   ├── E1.png
│   ├── E2.png
│   ├── E5.png
│   ├── E8.jpg
│   ├── E8 (2).jpg
│   └── E8 (3).jpg
├── PubSubDemo/
│   └── src/
│       ├── EventContracts/
│       ├── EventPublisher/
│       └── EventSubscriber/
└── EventDrivenNotificationSystem/
    ├── EventDrivenNotificationSystem.slnx
    ├── requests.http
    └── src/
        ├── EduSubmit.Contracts/
        ├── Submission.Api/          # http://localhost:5200
        ├── Grading.Worker/          # RabbitMQ consumer + publisher
        ├── Notification.Api/        # http://localhost:5300 + /hubs/submissions
        └── Submission.RealtimeClient/
```

## 2. Phần A — PubSubDemo (Topic Exchange & Wildcard Binding)

- **Exchange:** `demo.events` (`topic`, `durable: true`)
- **Routing keys:** `order.created`, `order.paid`, `order.shipped`, `user.registered`, `user.updated`
- **Queues & bindings:**
  - `demo.subscriber.hash` → `#`
  - `demo.subscriber.order.star` → `order.*`
  - `demo.subscriber.user.star` → `user.*`

### Chạy nhanh PubSubDemo

```powershell
Set-Location "C:\Users\Tran Quang Du\Documents\CNTTK23C\Trần Quang Dự - dtc245200214\Bai7\PubSubDemo"
dotnet build
dotnet run --project src/EventSubscriber
dotnet run --project src/EventPublisher
```

## 3. Phần B — EventDrivenNotificationSystem (EduSubmit 7.3 — E1 đến E8)

- **Luồng xử lý:**
  1. `Submission.Api` (`5200`) nhận `POST /api/submissions`, trả `202 Accepted` (`Processing`) và đẩy job vào queue `edusubmit.grading.jobs`.
  2. `Grading.Worker` nhận job, chấm điểm (~2s), publish `SubmissionGradedEvent` lên exchange `edusubmit.submission.events` với routing key `submission.graded`, rồi `ACK`.
  3. `Notification.Api` (`5300`) bind queue `edusubmit.notifications.submission-graded` vào `edusubmit.submission.events`, lưu vào `NotificationStore`, phục vụ `GET /api/submissions/{id}/notifications`, và broadcast sự kiện `SubmissionGraded` qua SignalR hub `/hubs/submissions`.
  4. `Submission.RealtimeClient` kết nối SignalR và hiển thị kết quả chấm điểm theo thời gian thực.

### Chạy 4 thành phần & kiểm thử `requests.http`

```powershell
Set-Location "C:\Users\Tran Quang Du\Documents\CNTTK23C\Trần Quang Dự - dtc245200214\Bai7\EventDrivenNotificationSystem"
dotnet run --project src/Submission.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Notification.Api
dotnet run --project src/Submission.RealtimeClient
```

## 4. Ảnh minh chứng & giải thích chi tiết

| Tệp ảnh | Giai đoạn | Giải thích minh chứng |
| --- | --- | --- |
| `anh/B1.png` | PubSub | RabbitMQ Management (`3.13.7`, `rabbit@rmq-dtc245200214`) khởi động cùng terminal VS Code |
| `anh/B2.png` | PubSub | Build `net10.0` thành công, in `demo.events`, 5 routing keys và `EventId` mẫu |
| `anh/B3.png` | PubSub | Code `EventPublisher` khai báo exchange `topic` durable và chạy thành công |
| `anh/B3 (2).png` | PubSub | Danh sách Exchanges hiển thị `demo.events` (`topic`, `D`) |
| `anh/B4.png` | PubSub | Publisher phát đủ 5 sự kiện `order.*` và `user.*` |
| `anh/B5.png` | PubSub | Tab Connections hiển thị các subscriber `dtc245200214` đang hoạt động |
| `anh/B6 (2).png` | PubSub | Bindings của `demo.events` tới `#`, `order.*`, `user.*` |
| `anh/B6.png` | PubSub | Chạy đồng thời nhiều subscriber và publisher nhận đúng sự kiện |
| `anh/E1.png` | E1 | Solution `EventDrivenNotificationSystem.slnx` (5 project `net10.0`) build thành công (`1.4s`), cấu hình `RabbitMq:HostName = "localhost"` trong `appsettings.json` |
| `anh/E2.png` | E2 | Hợp đồng `Messages.cs` (`SubmissionNotification`) & `StudentInfo.cs` (`dtc245200214`), build toàn bộ solution pass (`3.8s`) |
| `anh/E5.png` | E5 | Exchange `edusubmit.submission.events` (`topic`, `D`) xuất hiện trên RabbitMQ Management cùng `demo.events` |
| `anh/E8.jpg` | E8 | `POST /api/submissions` trả `202 Accepted` (`#21401`, `Processing`); SignalR client (`ConnectionId: M61SrCNV7x-WAcmlxvqEFyw`) nhận realtime `Score=8, Status=Graded` |
| `anh/E8 (2).jpg` | E8 | `GET /api/submissions/{id}` tại `Submission.Api` (`2ms`) vẫn giữ `Processing` (tách biệt API vs event), client nhận thêm `#21402` |
| `anh/E8 (3).jpg` | E8 | `GET /api/submissions/{id}/notifications` tại `Notification.Api` (`19ms`) trả `200 OK` (`score: 8`, `status: "Graded"`) |
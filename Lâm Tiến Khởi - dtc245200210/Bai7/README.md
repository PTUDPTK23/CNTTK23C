# Bài 7 – Event-driven và pub/sub với RabbitMQ

**Họ tên:** Lâm Tiến Khởi – **MSSV:** DTC245200210 – **Lớp:** CNTT K23C
**Môn:** Phát triển ứng dụng phân tán – GV: TS. Dương Thu Mây

## 1. Môi trường thực hiện

- Windows 11, PowerShell 5.1, Windows Terminal, Microsoft Edge, VS Code + extension **REST Client**.
- .NET SDK 10.0.115 (cùng các bản 10.0.201, 10.0.404), C#.
- Docker Desktop + RabbitMQ `rabbitmq:3-management` (RabbitMQ 3.13.7), container `edusubmit-rabbitmq`, hostname `rmq-dtc245200210`, cổng 5672 và 15672.
- Thư viện: `RabbitMQ.Client` 7.2.2 (Publisher, Subscriber, Submission.Api, Grading.Worker, Notification.Api, Analytics.Worker) và `Microsoft.AspNetCore.SignalR.Client` 10.0.15 (Submission.RealtimeClient).
- Cổng HTTP: Submission.Api `http://localhost:5200`, Notification.Api `http://localhost:5300`.

## 2. Cấu trúc thư mục

```text
Bai7/
├── PubSubDemo/                     (Phần 2 – PI 7.2)
│   ├── PubSubDemo.slnx
│   └── src/{EventContracts, EventPublisher, EventSubscriber}
├── EventDrivenNotificationSystem/  (Phần 3 + BT1 – PI 7.3)
│   ├── EventDrivenNotificationSystem.slnx
│   ├── requests.http
│   └── src/{EduSubmit.Contracts, Submission.Api, Grading.Worker,
│            Notification.Api, Submission.RealtimeClient, Analytics.Worker}
├── anh/                            (ảnh minh chứng, mỗi ảnh ≤ 1 MB)
└── README.md
```

## 3. Bước 0 – Bật RabbitMQ mang MSSV (`rmq-dtc245200210`)

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200210 --rm `
  -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
```

Trang quản trị: <http://localhost:15672> (guest / guest).

![B1](anh/B1.png)

## 4. Nhật ký từng bước – PubSubDemo

| Bước | Nội dung | Kết quả thực tế |
|---|---|---|
| P1 | Tạo `PubSubDemo.slnx` + 3 project `EventContracts`, `EventPublisher`, `EventSubscriber`; thêm reference và gói `RabbitMQ.Client` 7.2.2 | `dotnet build`: 0 Warning(s), 0 Error(s); solution có đủ 3 project |
| P2 | `StudentInfo.cs` (`Mssv = "dtc245200210"`), `EventContracts.cs` (`demo.events`, 5 routing key, `DemoEvent`), publisher tạm | Chạy 2 lần đều in `[dtc245200210] Exchange se dung: demo.events`, `So routing key: 5`; EventId lần 1 `EVT-0210-2ecc70`, lần 2 `EVT-0210-927830` (6 ký tự sau khác nhau) |
| P3 | Publisher khai báo topic exchange `demo.events` (durable=true, autoDelete=false), giữ chương trình bằng `Console.ReadLine()` | P3-1 in `Da khai bao exchange demo.events (topic)`; P3-2 Exchanges có `demo.events / topic / durable`; P3-3 Connections có `EventPublisher-dtc245200210`; P3-4 sửa tạm sang `Fanout` → `406 PRECONDITION_FAILED - inequivalent arg 'type' for exchange 'demo.events' ... received 'fanout' but current is 'topic'`; P3-5 dừng broker → `BrokerUnreachableException: None of the specified endpoints were reachable`; đã hoàn nguyên `Topic`, bật lại broker và kiểm tra lại thành công |
| P4 | Publisher phát 5 sự kiện JSON UTF-8 (`MessageId = EventId`, `Type = routingKey`, `Persistent = true`, `mandatory = false`) | 5 dòng `Da phat` lúc 17:15:02: `EVT-0210-3b553f` (order.created, 155 byte), `EVT-0210-0bb672` (order.paid, 149), `EVT-0210-d16cb4` (order.shipped, 155), `EVT-0210-7cfb09` (user.registered, 159), `EVT-0210-0b7a12` (user.updated, 152). Tab Queues: 0 hàng đợi. Exchange không giữ tin nên 5 sự kiện này mất hẳn, không nhận lại được về sau |
| P5 | Subscriber tạo queue riêng `demo.subscriber.{pattern}` (`durable=false`, `exclusive=true`, `autoDelete=true`), bind theo mẫu, chưa consume; chạy `order.*` và `#` rồi publisher | 2 binding trên `demo.events`: `demo.subscriber.order.star` ← `order.*`, `demo.subscriber.hash` ← `#`; sau khi phát: `demo.subscriber.order.star` Ready 3, `demo.subscriber.hash` Ready 5, Consumers 0. Bấm Enter đóng hai subscriber → cả hai queue biến mất (`[]`) |
| P6 | Subscriber dùng `AsyncEventingBasicConsumer`, `autoAck: false`, mô phỏng xử lý 500 ms, `BasicAckAsync` khi xong, dữ liệu hỏng thì `BasicNackAsync(requeue: false)` | Chạy 4 cửa sổ lúc 17:20:46–48: publisher phát 5 sự kiện `EVT-0210-8e98d8` (order.created), `EVT-0210-7b9e9c` (order.paid), `EVT-0210-deea97` (order.shipped), `EVT-0210-e880da` (user.registered), `EVT-0210-0d2104` (user.updated). `order.*` nhận đúng 3 tin order với cùng 3 EventId; `user.*` nhận đúng 2 tin user với cùng 2 EventId; `#` nhận đủ 5 tin, trùng EventId với hai cửa sổ kia. Trang `demo.events` → Bindings có 3 dòng `#`, `order.*`, `user.*`; node `rabbit@rmq-dtc245200210` |

### Ảnh minh chứng PubSubDemo

![B2 – 4 cửa sổ pub/sub](anh/B2.png)

*B2: bốn cửa sổ `order.*` (3 tin), `user.*` (2 tin), `#` (5 tin) và publisher (5 tin) cùng mã `EVT-0210-…`, đủ `[dtc245200210]`.*

![B3 – Bindings của demo.events](anh/B3.png)

*B3: Exchanges → `demo.events` → Bindings có đúng 3 dòng `#`, `order.*`, `user.*` khi 3 subscriber còn chạy; góc phải `rabbit@rmq-dtc245200210`.*

*README được cập nhật dần theo từng bước.*

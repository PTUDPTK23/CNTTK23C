# Bài 7 – Hoàn thiện luồng hệ thống với Event-driven và Pub/Sub

- **MSSV:** dtc245200637
- **Mã bài nộp:** `63701` (4 số cuối MSSV × 100 + 1)
- **Dấu hiệu chính chủ trong mọi ảnh:** `dtc245200637`, `EVT-0637-…`, `rabbit@rmq-dtc245200637`

## Cấu trúc

```
Bai7/
├── PubSubDemo/                  (StudentInfo.Mssv = dtc245200637)
├── EventDrivenNotificationSystem/
│   ├── src/                     (Submission.Api, Grading.Worker, Notification.Api,
│   │                             Analytics.Worker, Submission.RealtimeClient, EduSubmit.Contracts)
│   └── requests.http            (9 ca, có 200 / 202 / 400 / 404)
├── README.md
├── Bai7.docx                    (báo cáo đầy đủ nội dung + 13 ảnh)
├── Bai7.pdf                     (bản PDF của Bai7.docx)
└── anh/
    ├── B1.png … B6.png, B7.png
    └── PT1.png, PT2a.png, PT2b.png, PT3.png, PT4a.png, PT4b.png
```

## Cách chạy

```powershell
# RabbitMQ mang MSSV
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200637 -p 5672:5672 -p 15672:15672 rabbitmq:3-management

# PubSubDemo
cd PubSubDemo
dotnet build
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventSubscriber -- "user.*"
dotnet run --project src/EventSubscriber -- "#"
dotnet run --project src/EventPublisher

# EduSubmit
cd EventDrivenNotificationSystem
dotnet build
dotnet run --project src/Submission.Api          # :5200
dotnet run --project src/Notification.Api        # :5300
dotnet run --project src/Grading.Worker
dotnet run --project src/Submission.RealtimeClient
```

## Ảnh các bước

| Ảnh | Bước | Nội dung |
|-----|------|----------|
| ![B1](anh/B1.png) | Bước 0 | Lệnh `docker run --hostname rmq-dtc245200637` và trang Overview `rabbit@rmq-dtc245200637` |
| ![B2](anh/B2.png) | PubSubDemo | 4 cửa sổ: publisher + `order.*` + `user.*` + `#`, mã `EVT-0637-…` |
| ![B3](anh/B3.png) | Bindings | Exchanges → `demo.events` → 3 dòng binding |
| ![B4](anh/B4.png) | EduSubmit 7.3 | 4 cửa sổ; client in `SignalR: submission 63701 da cham xong, score=8` |
| ![B5](anh/B5.png) | Connections | `Grading.Worker - dtc245200637`, `Notification.Api - dtc245200637` |
| ![B6](anh/B6.png) | requests.http | Ca 5 trả `200 OK` – `63701`, `score: 8`, `status: Graded` |
| ![B7](anh/B7.png) | BT1 | Analytics.Worker nhận cả `submission.received` và `submission.graded` (bài 63702) |

## 4 ca phá thử

| Ca | Dự đoán trước khi chạy | Kết quả thật (số liệu của em) | Giải thích | Ảnh |
|----|------------------------|-------------------------------|------------|------|
| PT1 | `order.*` không nhận khóa 3 cấp `order.created.v2`; `order.#` và `#` nhận | Publisher phát `EVT-0637-8e47aa key=order.created.v2` (164 byte). `order.*` không có dòng mới. `order.#` và `#` đều nhận `[order.created.v2] v1.0`. | `*` khớp đúng một từ nên `order.*` chỉ khớp khóa 2 cấp; `#` khớp nhiều từ nên khớp cả 3 cấp. Không binding nào khớp thì exchange bỏ sự kiện, không báo lỗi. | ![PT1](anh/PT1.png) |
| PT2 | Tắt Notification.Api: sự kiện nằm chờ trong hàng đợi bền; bật lại nhận đủ 2 | Queues: `edusubmit.notifications.submission-graded` Ready 2, Consumers 0; worker đã chấm 63703, 63704. Bật lại Notification.Api nhận đủ 2 sự kiện và lưu vào store. | Hàng đợi `durable: true`, `autoDelete: false` vẫn tồn tại và vẫn được bind khi dịch vụ tắt, nên exchange tiếp tục đưa sự kiện vào. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Worker gõ sai `routingKey: "submission.grade"`: worker vẫn in "Da phat", không lỗi; client hết 15 giây chờ | Worker: `Da cham submission 63715: score=8. Da phat event submission.graded.` Client: `Dang theo doi submission:63715…` rồi `Qua thoi gian cho thong bao SubmissionGraded.` Notification.Api không có dòng "Nhan event" cho 63715. | Không binding nào khớp `submission.grade` (thiếu chữ `d`) → exchange bỏ sự kiện; `mandatory: false` nên publisher không biết. Đây là cái giá "khó theo dõi" của EDA. Phòng tránh: dùng hằng trong Contracts. | ![PT3](anh/PT3.png) |
| PT4 | `dup` có `TryAdd`: xử lý 1 lần, bỏ qua bản trùng. Bỏ `TryAdd`: xử lý 2 lần | PT4a: `Nhan: EVT-0637-581576 … (lan 1)` rồi `Bo qua trung lap: EVT-0637-581576` (publisher phát 2 lần cùng EventId). PT4b: `Nhan: EVT-0637-6ad091 … (lan 1)` và `Nhan: EVT-0637-6ad091 … (lan 2 - TRUNG)`. | RabbitMQ giao "ít nhất một lần" nên có thể trùng. `ConcurrentDictionary.TryAdd(EventId)` nhớ sự kiện đã xử lý và vẫn ack bản trùng. Bỏ `TryAdd` thì xử lý trùng lặp. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

## Ba câu giải thích

### 1. Sự kiện khác yêu cầu thế nào? Vì sao Grading.Worker không gọi Notification.Api bằng HTTP?

- **Yêu cầu** là mệnh lệnh "hãy làm", điểm–điểm, người gửi biết URL và chờ phản hồi.
- **Sự kiện** là sự thật "đã xảy ra" (thì quá khứ, ví dụ `SubmissionGraded`), bắn và quên, người phát không biết ai nhận.
- Luồng thật của em với bài **63715** (PT3) và **63701** (B4):
  `RealtimeClient → POST :5200/api/submissions → Submission.Api → queue edusubmit.grading.jobs → Grading.Worker chấm (score=8) → exchange edusubmit.submission.events (topic) key submission.graded → queue edusubmit.notifications.submission-graded → Notification.Api → SignalR nhóm submission:63701 → client`.
- Nếu worker gọi HTTP tới Notification.Api thì worker phải biết địa chỉ, phải chờ, và khi Notification.Api tắt (PT2) thì worker lỗi hoặc mất kết quả. Với pub/sub, lúc Notification.Api tắt, 2 sự kiện của 63703 và 63704 vẫn nằm chờ (Ready 2) và được xử lý khi bật lại.

### 2. Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.

- Bài 6: nhiều worker dùng **chung** một hàng đợi → mỗi job chỉ đến **một** worker (chia việc).
- Bài 7: mỗi subscriber tạo **hàng đợi riêng** và bind vào exchange → mỗi hàng đợi khớp nhận **một bản sao**.
- B2: publisher phát 5 sự kiện; `order.*` nhận 3 (order.created, order.paid, order.shipped), `user.*` nhận 2 (user.registered, user.updated), `#` nhận đủ 5.
- PT1: `EVT-0637-8e47aa` với khóa `order.created.v2` đến cả `order.#` và `#`, còn `order.*` không nhận — các bên nhận bản sao độc lập theo mẫu binding của mình, không tranh nhau.

### 3. Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.

- Worker chấm xong `PublishGradedEventAsync` rồi mới `BasicAckAsync` job. Nếu tiến trình sập giữa hai bước, job chưa ack sẽ được giao lại, chấm lại và phát lại. Kết quả là **có thể trùng** sự kiện, nhưng **không mất** kết quả. Làm ngược lại (ack trước, phát sau) có thể mất kết quả.
- RabbitMQ giao "ít nhất một lần": subscriber phải **idempotent** — nhớ `EventId` đã xử lý và bỏ qua bản trùng (vẫn ack).
- PT4: PT4a `EVT-0637-581576` gửi 2 lần nhưng chỉ xử lý 1 lần, lần sau in `Bo qua trung lap`. PT4b khi bỏ khối `TryAdd`, `EVT-0637-6ad091` bị xử lý 2 lần (`lan 1` và `lan 2 - TRUNG`). Trong hệ thống thật cần lưu `EventId` vào CSDL/Redis có TTL.

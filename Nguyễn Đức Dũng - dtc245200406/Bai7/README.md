# Bài 7 — Event-driven & Pub/Sub — MSSV dtc245200406 — Nguyễn Đức Dũng

- MSSV: `dtc245200406` (mã bài nộp bắt đầu từ `40601`)
- RabbitMQ: container `edusubmit-rabbitmq`, hostname `rmq-dtc245200406`, trang quản trị `http://localhost:15672` — node `rabbit@rmq-dtc245200406`
- Thư mục: `PubSubDemo/` (demo pub/sub), `EventDrivenNotificationSystem/` (EduSubmit 7.3 + BT1 Analytics.Worker), `anh/` (ảnh chụp)

## 1. Ảnh các bước

| Ảnh | Bước | Nội dung trong ảnh |
|---|---|---|
| ![B1](anh/B1.png) | Bước 0 — RabbitMQ | Cửa sổ PowerShell chạy `docker rm -f edusubmit-rabbitmq` và `docker run ... --hostname rmq-dtc245200406`; trang Overview hiển thị `rabbit@rmq-dtc245200406`. |
| ![B2](anh/B2.png) | PubSubDemo | 4 cửa sổ: `EventPublisher` phát 5 sự kiện + 3 subscriber `order.*`, `user.*`, `#`; log có mã `EVT-0406-...` và `[dtc245200406]`. |
| ![B3](anh/B3.png) | Bindings | Exchanges → `demo.events` (Type = topic, durable = true), bảng Bindings 3 dòng: `demo.subscriber.hash ← #`, `demo.subscriber.order.star ← order.*`, `demo.subscriber.user.star ← user.*`; góc phải `rabbit@rmq-dtc245200406`. |
| ![B4](anh/B4.png) | EduSubmit 7.3 chạy | 4 cửa sổ: `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient`. Client nộp `40601` lúc 15:46:21, worker chấm lúc 15:46:24 (`score=8. Da phat event submission.graded`), Notification.Api nhận và gửi SignalR lúc 15:46:24, client nhận `SignalR: submission 40601 da cham xong, score=8`. |
| ![B5](anh/B5.png) | Connections | Tab Connections có 3 kết nối: `Submission.Api-dtc245200406`, `Grading.Worker-dtc245200406`, `Notification.Api-dtc245200406`; góc phải `rabbit@rmq-dtc245200406`. |
| ![B6](anh/B6.png) | requests.http | VS Code: bên trái `requests.http`, bên phải phản hồi Ca 5 `GET :5300/api/submissions/40601/notifications`: `200 OK`, `submissionId: 40601`, `studentId: dtc245200406`, `score: 8`, `status: Graded`. Ca 4 (`GET :5200/api/submissions/40601`) vẫn trả `Processing`. |
| ![B7](anh/B7.png) | BT1 — Analytics.Worker | Analytics.Worker nhận đủ 2 loại sự kiện cho bài `40605`: `16:03:32.864 submission.received` và `16:03:34.886 submission.graded` (`Score: 8`), thống kê `da nhan 1 bai, da cham 1 bai`. Worker, client và Notification.Api không bị sửa. |

## 2. Bốn ca phá thử

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1 | PubSubDemo: thêm subscriber `order.#` (và `#`), phát `order.created.v2` | `order.*` KHÔNG nhận (chỉ khớp đúng 2 cấp), `order.#` và `#` nhận, `user.*` không nhận | Publisher lúc 15:58:45 phát `EVT-0406-3cbff7 key=order.created.v2 (164 byte)`; `order.#` và `#` in `Nhan: EVT-0406-3cbff7 [order.created.v2] v1.0`; cửa sổ `order.*` không có dòng mới | `*` khớp đúng MỘT từ giữa hai dấu chấm: `order.created.v2` có 3 cấp nên `order.*` không khớp. `#` khớp không hoặc nhiều từ nên vẫn nhận. Đổi cấu trúc routing key có thể âm thầm cắt subscriber cũ, không lỗi, không cảnh báo | ![PT1](anh/PT1.png) |
| PT2 | Tắt Notification.Api, nộp 2 bài (`40602`, `40603`), rồi bật lại Notification.Api | Sự kiện không mất vì hàng đợi bền vẫn được bind; nằm chờ trong hàng đợi tới khi có consumer | PT2a: worker chấm `40602` lúc 15:50:15 và `40603` lúc 15:50:17 (`score=5`, `Da phat event submission.graded`). Tab Queues: `edusubmit.notifications.submission-graded` có **Consumers 0, Ready 2, Unacked 0, Total 2**. PT2b: bật lại Notification.Api lúc 15:53:44, nhận cả 2 sự kiện: `submission 40602 score=5 -> da gui SignalR nhom submission:40602` và `submission 40603 score=5 -> da gui SignalR nhom submission:40603`; hàng đợi về Ready 0, Consumers 1 | Hàng đợi `durable: true, exclusive: false, autoDelete: false` vẫn tồn tại và vẫn được bind khi dịch vụ tắt, nên exchange tiếp tục đưa sự kiện vào. Đây là chỗ pub/sub tách được cả thời gian (khác hàng đợi tạm của PubSubDemo) | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Grading.Worker sửa TẠM `routingKey: "submission.grade"` (thiếu chữ `d`), build lại, nộp bài `40604` | Worker vẫn chấm và in "Da phat event"; không binding nào khớp nên RabbitMQ bỏ sự kiện, không báo lỗi; Notification.Api không nhận; client hết 15 giây chờ | Mã nguồn (VS Code) dòng 93: `routingKey: "submission.grade", // PT3: co tinh go thieu chu d`. Client 15:55:11 nộp `40604` (`Processing`), theo dõi `submission:40604`; worker 15:55:13 `Da cham submission 40604: score=8. Da phat event submission.graded.` (dòng in cứng vẫn ghi đúng tên); client 15 giây sau in `Qua thoi gian cho thong bao SubmissionGraded.`; cửa sổ Notification.Api không có dòng `Nhan event` nào cho `40604` | Không binding nào khớp `submission.grade` → exchange bỏ sự kiện; `mandatory: false` nên publisher không nhận cảnh báo. Log worker còn "nói dối" vì chuỗi in cứng khác khóa thật đã dùng. Đây là cái giá khó theo dõi của EDA. Phòng tránh: dùng hằng trong `MessagingNames`. Đã sửa lại đúng khóa và build lại sau khi chụp | ![PT3](anh/PT3.png) |
| PT4 | PubSubDemo chế độ `--dup`: phát cùng một `EventId` hai lần. PT4a có khối `TryAdd`; PT4b comment khối `TryAdd`, build lại và chạy lại | PT4a: lần đầu xử lý, lần sau bị bỏ qua; PT4b: xử lý hai lần cùng mã sự kiện | PT4a: publisher 16:00:17 và 16:00:18 phát `EVT-0406-86df9b key=order.paid (158 byte)`; subscriber in `Nhan: EVT-0406-86df9b [order.paid] v1.0 -Thanh toan don hang (lan 1)` rồi `Bo qua trung lap: EVT-0406-86df9b`. PT4b: publisher 16:02:07 phát `EVT-0406-be5412 key=order.paid` hai lần; subscriber in `Nhan: EVT-0406-be5412 ... (lan 1)` hai lần, không có dòng "Bo qua trung lap" | RabbitMQ chỉ hứa giao "ít nhất một lần" (ack thất lạc, mất mạng, broker khởi động lại → giao lại). Subscriber phải idempotent: nhớ `EventId` đã xử lý (`ConcurrentDictionary.TryAdd`) và vẫn ack khi trùng. Bỏ khối `TryAdd` thì xử lý trùng hai lần (ở đây thấy rõ 2 dòng `Nhan`). Đã khôi phục khối `TryAdd` và build lại sau khi chụp | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

## 3. Ba câu giải thích

### Câu 1 — Sự kiện khác yêu cầu thế nào? Vì sao Grading.Worker không gọi Notification.Api bằng HTTP?

- **Yêu cầu (request)** là mệnh lệnh "hãy làm", điểm–điểm, bên gửi biết địa chỉ bên nhận và chờ phản hồi. **Sự kiện (event)** là sự thật "đã xảy ra", tên ở thì quá khứ, bắn và quên; bên phát chỉ biết exchange + routing key, không biết ai nhận.
- `Grading.Worker` không gọi `Notification.Api` bằng HTTP vì worker chỉ phát `SubmissionGradedEvent` lên topic exchange `edusubmit.submission.events` với routing key `submission.graded` rồi ack job. Worker không cần biết `Notification.Api` tồn tại; `Notification.Api` tự tạo hàng đợi bền riêng và bind vào exchange. Nhờ vậy khi thêm `Analytics.Worker` (BT1) không phải sửa dòng nào ở worker hay API, và khi `Notification.Api` tắt thì sự kiện vẫn được hàng đợi bền giữ (PT2: Ready 2, Consumers 0; bật lại nhận đủ `40602`, `40603`).
- Luồng thật của em (bài `40601`, đo trong B4):

```
RealtimeClient --POST :5200/api/submissions--> Submission.Api (lưu 40601 = Processing, trả 202)
Submission.Api --job vào queue edusubmit.grading.jobs--> Grading.Worker
Grading.Worker chấm 40601 = 8 điểm (~2 giây), phát SubmissionGraded{40601, 8}
   --exchange edusubmit.submission.events, key submission.graded--> hàng đợi edusubmit.notifications.submission-graded
Notification.Api nhận, lưu NotificationStore, đẩy SignalR nhóm submission:40601
   --> RealtimeClient in: [dtc245200406] [15:46:24] SignalR: submission 40601 da cham xong, score=8
```

  Thời gian từ lúc nộp (15:46:21) tới lúc nhận điểm (15:46:24) khoảng 2–3 giây, bằng đúng thời gian worker chấm; không có vòng hỏi lại nào. `GET :5200/api/submissions/40601` vẫn trả `Processing` (nhất quán cuối cùng), còn `GET :5300/api/submissions/40601/notifications` trả `{"submissionId":40601,"studentId":"dtc245200406","score":8,"status":"Graded"}`.

### Câu 2 — Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.

- **Bài 6** (hàng đợi công việc): nhiều worker cùng lấy từ một hàng đợi → competing consumers, mỗi job chỉ đến ĐÚNG MỘT worker; mục đích là chia việc. Trong EduSubmit, `edusubmit.grading.jobs` có 1 consumer (`Grading.Worker`) ở B4/PT2a.
- **Bài 7** (pub/sub): mỗi subscriber tạo hàng đợi RIÊNG rồi bind theo mẫu; exchange sao chép sự kiện tới MỌI hàng đợi khớp, nên mỗi bên nhận một bản sao, không tranh nhau. Nhờ đó thêm bên nghe mới chỉ cần tạo hàng đợi riêng + bind, không sửa bên phát (BT1: Analytics.Worker có hàng đợi `edusubmit.analytics.submission-events` bind cả `submission.received` và `submission.graded`; worker và Notification.Api giữ nguyên).
- **B2**: 3 subscriber có 3 hàng đợi riêng (`demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash` — thấy trong B3), cùng 5 sự kiện publisher phát một lần: `order.*` nhận 3 sự kiện `order.*`, `user.*` nhận 2 sự kiện `user.*`, `#` nhận đủ 5.
- **PT1**: `order.created.v2` đến `order.#` (`EVT-0406-3cbff7`) và `#`, còn `order.*` không nhận vì `*` khớp đúng một từ. Mỗi subscriber nhận bản sao theo binding của mình.
- Nếu hai cửa sổ dùng chung một tên hàng đợi (bỏ `exclusive`) thì quay về kiểu Bài 6: hai bên chia nhau sự kiện; còn với `exclusive: true` thì cửa sổ thứ hai bị `RESOURCE_LOCKED`. Tên hàng đợi = danh tính của subscriber: khác tên → nhận bản sao, cùng tên → chia nhau.

### Câu 3 — Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.

- **Phát trước, ack sau**: `Grading.Worker` chấm xong → `BasicPublishAsync` sự kiện `submission.graded` → rồi mới `BasicAckAsync` job. Nếu tiến trình sập giữa chừng, job chưa được ack sẽ quay lại hàng đợi, được chấm lại và phát lại sự kiện → có thể TRÙNG nhưng không MẤT kết quả. Nếu làm ngược lại (ack trước, phát sau) mà sập ở giữa thì job đã bị xóa còn sự kiện chưa phát → "chấm rồi mà không ai biết". Chọn "có thể trùng" thay vì "có thể mất", rồi xử lý trùng ở bên nhận.
- **Ít nhất một lần** nghĩa là RabbitMQ có thể giao cùng một sự kiện hơn một lần (ack thất lạc, mất mạng, consumer quá thời gian, broker khởi động lại). Vì vậy subscriber phải **idempotent**: nhớ `EventId` đã xử lý và vẫn ack khi gặp trùng.
- **PT4a**: publisher phát cùng `EventId` `EVT-0406-86df9b` hai lần (16:00:17 và 16:00:18); subscriber có khối `TryAdd` in `Nhan: EVT-0406-86df9b` một lần (lần 1) rồi `Bo qua trung lap: EVT-0406-86df9b` ở lần 2.
- **PT4b**: comment khối `TryAdd`, build lại và chạy lại `--dup`: publisher phát `EVT-0406-be5412` hai lần lúc 16:02:07, subscriber in `Nhan: EVT-0406-be5412 ... (lan 1)` HAI lần → xử lý trùng. Vì vậy khối `TryAdd` là bắt buộc; trong hệ thống thật nên lưu `EventId` vào CSDL/Redis có TTL thay vì chỉ trong bộ nhớ như `ConcurrentDictionary`.

## 4. requests.http

`EventDrivenNotificationSystem/requests.http` có 11 ca (≥ 8 ca yêu cầu), gồm đủ 200, 202, 400, 404; mỗi ca có dòng `# Mong doi:`.

| # | Request | Kết quả thật |
|---|---|---|
| 1 | `GET :5200/` | 200, `{"service":"Submission.Api","student":"dtc245200406","status":"running"}` |
| 2 | `GET :5300/` | 200, `{"service":"Notification.Api","student":"dtc245200406","status":"running"}` |
| 3 | `POST :5200/api/submissions` | 202, `{"submissionId":40601,"status":"Processing"}` |
| 4 | `GET :5200/api/submissions/40601` | 200, `status: Processing` |
| 5 | `GET :5300/api/submissions/40601/notifications` | 200, `score: 8`, `status: Graded` (ảnh B6) |
| 6 | `GET :5300/api/submissions/99999/notifications` | 404 |
| 7 | `GET :5200/api/submissions/99999` | 404 |
| 8 | `POST :5200/api/submissions` JSON hỏng | 400 |
| 9 | `POST :5200/api/submissions` (lần 2 → `40602`) | 202, dùng cho PT2 |
| 10 | `GET :5300/api/submissions/40602/notifications` | 200, `score: 5`, `status: Graded` sau khi bật lại Notification.Api |
| 11 | `GET :5200/api/submissions/40602` | 200, vẫn `Processing` |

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
| P7 | Subscriber thêm `ConcurrentDictionary<string, byte> processedIds` + `TryAdd(evt.EventId, 0)` (trùng thì in `Bo qua trung lap`, ACK rồi return). Publisher hỗ trợ `all`, `dup`, `v2`, routing key tùy chọn + số lần gửi | `dup`: publisher phát 2 lần `EVT-0210-bda85c` key=order.paid (17:30:04); subscriber in `Nhan` một lần lúc 17:30:04 rồi `Bo qua trung lap: EVT-0210-bda85c` lúc 17:30:05 → ảnh `PT4a.png`. `v2`: phát `EVT-0210-aa7933` key=order.created (193 byte), subscriber cũ đọc được `[order.created] v2.0 - Don hang moi (phien ban 2.0, co Priority)` (bỏ qua trường lạ `Priority`). Mở cửa sổ `order.*` thứ hai khi cửa sổ đầu còn chạy → `RESOURCE_LOCKED - cannot obtain exclusive access to locked queue 'demo.subscriber.order.star'` |

### Ảnh minh chứng PubSubDemo

![B2 – 4 cửa sổ pub/sub](anh/B2.png)

*B2: bốn cửa sổ `order.*` (3 tin), `user.*` (2 tin), `#` (5 tin) và publisher (5 tin) cùng mã `EVT-0210-…`, đủ `[dtc245200210]`.*

![B3 – Bindings của demo.events](anh/B3.png)

*B3: Exchanges → `demo.events` → Bindings có đúng 3 dòng `#`, `order.*`, `user.*` khi 3 subscriber còn chạy; góc phải `rabbit@rmq-dtc245200210`.*

## 5. Bốn ca phá thử – dự đoán trước khi chạy

> Dự đoán dưới đây được ghi **trước** khi chạy thử từng ca và giữ nguyên, không sửa lại theo kết quả.

### PT1 – Routing key ba cấp `order.created.v2` với `order.*`, `order.#`, `#`

**Dự đoán trước:** Bật ba subscriber `order.*`, `order.#`, `#` rồi phát `order.created.v2` (3 từ ngăn bởi dấu chấm). `order.*` khớp đúng một từ sau `order.` nên **không nhận** tin này. `order.#` khớp 0 hoặc nhiều từ sau `order.` nên **có nhận**, `#` khớp mọi routing key nên **có nhận**. `order.#` và `#` nhận cùng một EventId `EVT-0210-xxxxxx` (bản sao do exchange chép cho từng queue), publisher in một dòng `Da phat ... key=order.created.v2`; tab Queues cho thấy `order.star` không tăng, hai queue còn lại mỗi queue nhận bản sao.

**Kết quả thực tế PT1:** Lúc 22:47:08 publisher phát `EVT-0210-130672` key=`order.created.v2` (162 byte). `order.*` (`demo.subscriber.order.star`) đang nghe nhưng không in dòng `Nhan` nào; `order.#` và `#` cùng nhận đúng `EVT-0210-130672 [order.created.v2] v1.0 - Su kien order.created.v2 #1`. Khớp dự đoán: `order.*` chỉ khớp đúng một từ sau `order.` nên không khớp key ba từ; `order.#` khớp phần còn lại gồm nhiều từ; `#` khớp mọi routing key. Exchange chép bản sao cho cả hai queue khớp mẫu.

![PT1 – order.created.v2 với order.*, order.#, #](anh/PT1.png)

### PT2 – Tắt Notification.Api, gửi ca 3 hai lần

**Dự đoán trước:** Queue bền `edusubmit.notifications.submission-graded` vẫn còn binding `submission.graded` nhưng **Consumers 0** khi Notification.Api tắt. Gửi ca 3 hai lần tạo hai job với hai ID khác nhau; Grading.Worker chấm xong cả hai, phát hai sự kiện `submission.graded`; topic exchange `edusubmit.submission.events` chép mỗi sự kiện vào queue nên queue **Ready 2, Consumers 0, Unacked 0** (sự kiện không mất như P4 vì đã có binding và queue bền giữ tin). Khi bật lại Notification.Api, BackgroundService nhận đủ hai sự kiện đúng hai SubmissionId, lưu thông báo rồi ACK nên **Ready về 0**; GET thông báo của cả hai ID trả 200 `Graded`.

**Kết quả thực tế PT2:** Dừng riêng tiến trình `Notification.Api` (PID 22092) trong khi `Submission.Api` và `Grading.Worker` vẫn chạy; gửi ca 3 hai lần lúc 23:35:30–35 nhận về `21002` và `21003`. Worker không báo lỗi, lần lượt in lúc 23:35:39 `Da cham submission 21002: score=8. Da phat event submission.graded.` và 23:35:42 `Da cham submission 21003: score=8. Da phat event submission.graded.`. Tab Queues lúc 23:37:07: `edusubmit.notifications.submission-graded` Ready **2**, Unacked 0, Consumers **0**; `edusubmit.grading.jobs` Ready 0, Consumers 1. `GET http://localhost:5300/...` không phản hồi khi dịch vụ tắt. Bật lại `Notification.Api` lúc 23:37:42: nhận đủ hai sự kiện `submission 21002 score=8 -> da gui SignalR nhom submission:21002` và `submission 21003 score=8 -> da gui SignalR nhom submission:21003`; hàng đợi về Ready **0**, Unacked 0, Consumers **1**; `GET /api/submissions/21002/notifications` trả `200` `{"submissionId":21002,"studentId":"dtc245200210","score":8,"status":"Graded","gradedAt":"2026-12-24T16:35:39.3892774+00:00"}`, tương tự `21003` score 8 `gradedAt` 16:35:42. Khớp dự đoán: khác P4-3 (phát khi chưa có queue/binding thì mất), ở đây queue bền đã bind sẵn nên giữ tin cho tới khi consumer trở lại.

![PT2a – Notification.Api tắt: queue edusubmit.notifications.submission-graded Ready 2, Consumers 0; worker đã phát sự kiện cho 21002 và 21003](anh/PT2a.png)

![PT2b – bật lại Notification.Api: nhận đủ 2 sự kiện 21002, 21003, gửi SignalR; queue Ready 0, Consumers 1](anh/PT2b.png)

### PT3 – Worker phát sai routing key `submission.grade`

**Dự đoán trước:** Chỉ đổi tạm routing key lúc publish ở Grading.Worker thành `submission.grade` (thiếu `d`), binding của Notification.Api vẫn là `submission.graded`; không có binding nào khớp `submission.grade`. Với `mandatory: false`, RabbitMQ bỏ message không báo lỗi nên worker vẫn in `Da phat ... key=submission.grade`. Notification.Api không nhận được sự kiện, không lưu thông báo, client không nhận SignalR và sau khoảng 15 giây in `Qua thoi gian cho thong bao SubmissionGraded`; Submission.Api vẫn `Processing`. Sau khi khôi phục `submission.graded`, chạy lại thì client nhận SignalR bình thường.

**Kết quả thực tế PT3:** Sửa tạm dòng 91 `routingKey: "submission.grade"` trong `Grading.Worker/Program.cs`, build lại riêng project worker (0 lỗi), chạy lại worker rồi chạy máy khách lúc 23:41:26. Máy khách nộp bài thành công (API trả `202`) và in `Da nop submission 21004, status=Processing`, `Dang theo doi submission:21004, cho toi da 15 giay...` rồi sau 15 giây in `Qua thoi gian cho thong bao SubmissionGraded.`. Worker lúc 23:41:28 vẫn in `Da cham submission 21004: score=8. Da phat event submission.graded.` và **không có dòng lỗi nào** (`mandatory: false` nên RabbitMQ không báo khi không có binding khớp `submission.grade`). `GET /api/submissions/21004` vẫn `Processing`; `GET :5300/api/submissions/21004/notifications` trả `404`; hàng đợi `edusubmit.notifications.submission-graded` Ready 0, Consumers 1 (sự kiện bị bỏ vì không binding nào khớp). Khớp dự đoán. Đã khôi phục ngay `routingKey: MessagingNames.SubmissionGradedRoutingKey` (`submission.graded`), build lại và chạy đúng ở CD1.

![PT3 – routingKey sai submission.grade: worker vẫn in Da phat, không lỗi; máy khách hết 15 giây chờ thông báo](anh/PT3.png)

### PT4 – Xử lý trùng với `dup`

**Dự đoán trước (PT4a – có `TryAdd`):** Publisher `dup` gửi hai message `order.paid` cùng một EventId. Subscriber nhận lần 1, in `Nhan`, xử lý 500 ms rồi ack; lần 2 `TryAdd` trả `false` nên in `Bo qua trung lap: EVT-0210-xxxxxx` cùng mã rồi ack ngay, chỉ có **một** dòng `Nhan` cho EventId đó.

**Dự đoán trước (PT4b – comment khối `if (!processedIds.TryAdd(...))`):** Subscriber không còn nhớ EventId nên xử lý cả hai message: in **hai** dòng `Nhan` cho cùng một EventId của lượt `dup` thứ hai và thực hiện xử lý hai lần (với thanh toán thật đây là nguy cơ trừ tiền/gửi hàng hai lần). Sau khi khôi phục khối `TryAdd`, `dup` lại chỉ còn một lần xử lý và một dòng `Bo qua trung lap`.

**Kết quả thực tế PT4a:** Lúc 17:30:04 publisher `dup` phát 2 lần cùng `EVT-0210-bda85c` key=order.paid (158 và 166 byte). Subscriber `order.*` lúc 17:30:04 in một dòng `Nhan: EVT-0210-bda85c [order.paid] v1.0 - Thanh toan don hang (lan 1)`, đến 17:30:05 in `Bo qua trung lap: EVT-0210-bda85c` → chỉ xử lý một lần, khớp dự đoán.

![PT4a – có TryAdd: bỏ qua trùng](anh/PT4a.png)

**Kết quả thực tế PT4b:** Tạm comment khối `if (!processedIds.TryAdd(...))` (cả `BasicAckAsync` và `return` bên trong), giữ ACK cuối, build lại và chạy subscriber `order.*` mới. Publisher `dup` lúc 22:48:27 phát 2 lần cùng `EVT-0210-5b448f` key=order.paid (158 và 166 byte). Subscriber in **hai** dòng `Nhan` cho cùng EventId: 22:48:27 `Thanh toan don hang (lan 1)` và 22:48:28 `Thanh toan don hang (lan 2 - TRUNG)` → xử lý hai lần, khớp dự đoán, đúng nguy cơ trừ tiền/gửi hàng hai lần. Sau khi khôi phục khối `TryAdd`, build lại (0 lỗi), chạy lại `dup` lúc 22:54:31 với `EVT-0210-8c79a0`: subscriber chỉ in một dòng `Nhan` lúc 22:54:31 rồi `Bo qua trung lap: EVT-0210-8c79a0` lúc 22:54:32.

![PT4b – không có TryAdd: xử lý hai lần cùng EventId](anh/PT4b.png)

## 6. Nhật ký từng bước – EduSubmit 7.3

| Bước | Nội dung | Kết quả thực tế |
|---|---|---|
| E1 | Tạo `EventDrivenNotificationSystem.slnx` gồm 5 project `EduSubmit.Contracts`, `Submission.Api` (cổng 5200), `Grading.Worker`, `Notification.Api` (cổng 5300), `Submission.RealtimeClient`; thêm reference, `RabbitMQ.Client` 7.2.2 cho 2 API + worker, `Microsoft.AspNetCore.SignalR.Client` 10.0.15 cho client; đặt `launchSettings.json` và `appsettings.json` | `dotnet build`: 0 Warning(s), 0 Error(s); `.slnx` có đủ 5 dự án |
| E2 | `StudentInfo.cs` (`Mssv = "dtc245200210"`, `SubmissionIdBase = 21000`, `Tag`), `Messages.cs` (`MessagingNames`, `SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionGradedEvent`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse`, `SubmissionNotification`) | `dotnet build`: 0 Warning(s), 0 Error(s) |
| E3 | `Submission.Api` (cổng 5200): lưu trạng thái `Processing` trong RAM, `POST /api/submissions` đẩy job persistent vào queue bền `edusubmit.grading.jobs` qua exchange mặc định rồi trả 202 kèm `Location`/`statusUrl`; `GET /` và `GET /api/submissions/{id}`; tạo `requests.http` (9 ca) cạnh `.slnx` | Ca 1: `200` body `Submission.Api (Bai 7) [dtc245200210] dang chay.`; Ca 3: `202 Accepted`, `Location: /api/submissions/21001`, body `{"submissionId":21001,"status":"Processing","statusUrl":"/api/submissions/21001"}`; Ca 4: `200` `{"submissionId":21001,"status":"Processing"}`; Ca 7: `404`; Ca 8 (JSON hỏng): `400`; tab Queues: `edusubmit.grading.jobs` Ready 1, Unacked 0, Consumers 0 (chưa bật worker) |
| E4 | `Grading.Worker` (như Bài 6): `AsyncEventingBasicConsumer` trên `edusubmit.grading.jobs`, `autoAck: false`, chấm theo độ dài đáp án, giả lập 2 giây, in log rồi ACK; chưa phát sự kiện | Job tồn từ E3 được nhận ngay: `[dtc245200210] [23:14:36] Da cham submission 21001: score=8. (Buoc 4: chua phat su kien)`; tab Queues: `edusubmit.grading.jobs` Ready 0, Unacked 0, Consumers 1; `GET http://localhost:5200/api/submissions/21001` vẫn `{"submissionId":21001,"status":"Processing"}` |
| E5 | `Grading.Worker`: khai báo exchange Topic bền `edusubmit.submission.events`, sau khi chấm tạo `SubmissionGradedEvent` và `PublishGradedEventAsync` (basicProperties `MessageId`, `Type = SubmissionGradedEvent`, `Persistent = true`, routing key `submission.graded`) **trước** rồi mới ACK job | Chạy lại worker, gửi ca 3 → 23:15:43 `[dtc245200210] [23:15:43] Da cham submission 21001: score=8. Da phat event submission.graded.`; tab Exchanges có `edusubmit.submission.events type=topic durable=True`; Bindings của exchange trống `(trong)`; tab Queues chỉ còn `edusubmit.grading.jobs` ready=0 consumers=1 → sự kiện phát khi chưa ai bind bị mất (như P4-3) |
| E6 | `Notification.Api` (cổng 5300, chưa SignalR): `NotificationStore` singleton + `RabbitMqGradedEventSubscriber` (`BackgroundService`, `ClientProvidedName = Notification.Api-dtc245200210`) khai báo exchange Topic bền, queue bền riêng `edusubmit.notifications.submission-graded`, bind `submission.graded`, deserialize `SubmissionGradedEvent`, lưu kho rồi ACK; log bằng `Console.WriteLine` bắt đầu `[dtc245200210]` (không có `info:` đứng trước) | Ca 2: `200` `{"service":"Notification.Api","student":"dtc245200210","status":"running"}`; Ca 3 → `202` bài `21001`; gửi ca 5 ngay lập tức: `404` (worker chưa chấm xong); sau 4 giây ca 5: `200` `{"submissionId":21001,"studentId":"dtc245200210","score":8,"status":"Graded","gradedAt":"2026-12-24T16:16:41.2705011+00:00"}`; ca 6: `404`; ca 4: vẫn `Processing`; ca 7: `404`; exchange `edusubmit.submission.events` có 1 binding `submission.graded -> edusubmit.notifications.submission-graded`; log notification: `[dtc245200210] [23:16:41] Nhan event submission.graded: submission 21001 score=8 -> da luu`; 2 queue bền `edusubmit.grading.jobs` (consumers=1) và `edusubmit.notifications.submission-graded` (consumers=1) |
| E7 | `Notification.Api`: thêm `AddSignalR()`, `MapHub<SubmissionHub>("/hubs/submissions")`, `SubmissionHub.WatchSubmission(id)` đưa kết nối vào nhóm `submission:{id}`, `SubmissionGroups`; subscriber inject `IHubContext<SubmissionHub>`, sau `store.Save` gửi `SubmissionGraded` tới nhóm rồi log `-> da gui SignalR nhom submission:{id}` | `dotnet build`: 0 Warning(s), 0 Error(s); ca 9 `POST /hubs/submissions/negotiate?negotiateVersion=1`: `200 OK` có `connectionId`, `connectionToken`, `availableTransports` (WebSockets, ServerSentEvents, LongPolling); `GET /hubs/submissions`: `400 Bad Request` (Connection ID required – hub không dùng như trang web thường) |
| E8 | `Submission.RealtimeClient`: mở `HubConnection` tới `http://localhost:5300/hubs/submissions` (tự kết nối lại), đăng ký `On<SubmissionNotification>("SubmissionGraded")` trước, `POST /api/submissions` tới 5200, `WatchSubmission(id)`, chờ tối đa 15 giây | Chạy 4 cửa sổ: API `[dtc245200210] [23:18:16] Nhan bai 21001, da day job vao hang doi`; Notification.Api `Ket noi ... theo doi submission:21001` và `[23:18:18] Nhan event submission.graded: submission 21001 score=8 -> da gui SignalR nhom submission:21001`; Grading.Worker `[23:18:18] Da cham submission 21001: score=8. Da phat event submission.graded.`; Client `[23:18:16] Da nop submission 21001, status=Processing`, `Dang theo doi submission:21001, cho toi da 15 giay...`, `[23:18:18] SignalR: submission 21001 da cham xong, score=8` (khoảng 2 giây sau khi nộp). Tab Connections có cả `Grading.Worker-dtc245200210` và `Notification.Api-dtc245200210` (ảnh B5) |
| E9 | Chạy lại 3 máy chủ (API/Notification/Worker) rồi gửi đủ 9 ca trong `requests.http` bằng REST Client (VS Code); ghi lại mã HTTP và body thực tế | Ca 1 `200` `Submission.Api (Bai 7) [dtc245200210] dang chay.`; Ca 2 `200` `{"service":"Notification.Api","student":"dtc245200210","status":"running"}`; Ca 3 `202` `{"submissionId":21001,"status":"Processing","statusUrl":"/api/submissions/21001"}`; Ca 4 `200` `{"submissionId":21001,"status":"Processing"}`; Ca 5 (sau ~4 giây) `200` `{"submissionId":21001,"studentId":"dtc245200210","score":8,"status":"Graded","gradedAt":"2026-12-24T16:22:44.7162663+00:00"}`; Ca 6 `404`; Ca 7 `404`; Ca 8 `400`; Ca 9 `200` (có `connectionId`, `connectionToken`, 3 transport) |

![B4 – 4 cửa sổ: nộp bài 21001, worker chấm và phát sự kiện, Notification.Api đẩy SignalR, client nhận kết quả](anh/B4.png)

![B5 – RabbitMQ Management, tab Connections: Grading.Worker-dtc245200210, Notification.Api-dtc245200210, cụm rabbit@rmq-dtc245200210](anh/B5.png)

![B6 – VS Code: requests.http bên trái, phản hồi ca 5 bên phải (200 OK, submissionId 21001, score 8, status Graded)](anh/B6.png)

### CD1 – Chạy đúng luồng EduSubmit từ đầu đến cuối sau khi khôi phục PT3

Sau khi khôi phục `routingKey: MessagingNames.SubmissionGradedRoutingKey` (`submission.graded`), dừng các tiến trình cũ, build lại cả hai solution (`PubSubDemo`: 0 Warning/0 Error; `EventDrivenNotificationSystem`: 0 Warning/0 Error) rồi chạy mới hoàn toàn 4 cửa sổ `Submission.Api` (5200), `Notification.Api` (5300), `Grading.Worker`, `Submission.RealtimeClient`. Lần chạy lúc 23:46:20–23:46:22 cho bài nộp đầu tiên **21001**: API nhận bài và đẩy job; worker chấm `score=8` và phát `submission.graded`; Notification.Api nhận sự kiện (score=8) và đẩy SignalR vào nhóm `submission:21001`; máy khách nhận `SignalR: submission 21001 da cham xong, score=8` sau khoảng 2 giây. Mã bài, thời điểm và điểm trên 4 cửa sổ khớp nhau.

![CD1 – chạy đúng từ đầu đến cuối sau khôi phục: 4 cửa sổ, submission 21001, worker score=8, Notification.Api gửi SignalR, client nhận score=8](anh/CD1.png)

## 7. BT1 (cộng điểm) – Analytics.Worker đếm bài đã nhận và đã chấm

- `EduSubmit.Contracts/Messages.cs`: thêm `SubmissionReceivedRoutingKey = "submission.received"`, `AnalyticsQueue = "edusubmit.analytics.submission-events"`, record `SubmissionReceivedEvent(SubmissionId, AssignmentId, StudentId, ReceivedAt)`.
- `Submission.Api`: sau khi đẩy job vào `edusubmit.grading.jobs`, khai báo exchange `edusubmit.submission.events` (Topic, bền) và phát thêm `SubmissionReceivedEvent` với routing key `submission.received` (`Persistent = true`, `MessageId = SubmissionId`, `Type = SubmissionReceivedEvent`); API vẫn không biết ai nhận.
- `Analytics.Worker` (project console mới, thêm vào solution, reference `EduSubmit.Contracts`, `RabbitMQ.Client` 7.2.2): `ClientProvidedName = Analytics.Worker-dtc245200210`, khai báo cùng exchange, tạo queue bền riêng `edusubmit.analytics.submission-events`, bind hai lần `submission.received` và `submission.graded`, đếm `receivedCount`/`gradedCount`, in nguyên JSON sự kiện kèm dòng `Thong ke: da nhan X bai, da cham Y bai`, ACK sau khi xử lý.
- **Không sửa `Grading.Worker` và `Notification.Api`** trong BT1. Build solution: 0 Warning(s), 0 Error(s).

Chạy (sau khi đã có broker và các dịch vụ chính):

```powershell
cd "EventDrivenNotificationSystem"
dotnet run --project src/Analytics.Worker
# cửa sổ khác: chạy Submission.Api, Notification.Api, Grading.Worker rồi nộp bài mới
```

**Kết quả thực tế:** Khởi động lại sạch API/Notification/Grading/Analytics rồi chạy `Submission.RealtimeClient` nộp bài đầu tiên **21001** lúc 23:49:57. Analytics.Worker đã bind sẵn hai key (`edusubmit.submission.events` → `edusubmit.analytics.submission-events`: `submission.graded`, `submission.received`), Connections có `Grading.Worker-dtc245200210`, `Analytics.Worker-dtc245200210`, `Notification.Api-dtc245200210`. Nhật ký Analytics.Worker:

- 23:49:57 `submission.received  {"SubmissionId":21001,"AssignmentId":1,"StudentId":"dtc245200210","ReceivedAt":"2026-12-24T16:49:57.1905732+00:00"}` → `Thong ke: da nhan 1 bai, da cham 0 bai`.
- 23:49:59 `submission.graded    {"SubmissionId":21001,"AssignmentId":1,"StudentId":"dtc245200210","Score":8,"Status":"Graded","GradedAt":"2026-12-24T16:49:59.2394654+00:00"}` → `Thong ke: da nhan 1 bai, da cham 1 bai`.

Cùng ID **21001**, điểm 8 khớp với log worker/Notification và SignalR của client; luồng chính không bị ảnh hưởng.

![B7 – Analytics.Worker in đủ submission.received và submission.graded cùng SubmissionId 21001, số đếm đã nhận 1 / đã chấm 0 rồi 1](anh/B7.png)

## 8. Lệnh chạy theo thứ tự

Tất cả lệnh chạy trong PowerShell tại thư mục `Bai7/`. Các cửa sổ phải được mở **theo đúng thứ tự** dưới đây (đợi dịch vụ trước in dòng “dang chay/nghe” rồi mới mở cửa sổ sau).

**Bước 0 – broker (giữ cửa sổ này mở suốt bài):**

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200210 --rm `
  -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
# Trình duyệt: http://localhost:15672 (guest / guest)
```

**Phần 2 – PubSubDemo:**

```powershell
cd PubSubDemo
dotnet build PubSubDemo.slnx

# Bốn cửa sổ (P6): mở 3 subscriber trước, đợi cả 3 báo đã bind và bắt đầu nghe rồi mới phát
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventSubscriber -- "user.*"
dotnet run --project src/EventSubscriber -- "#"
dotnet run --project src/EventPublisher

# P7 và các ca phá thử (chạy subscriber order.* trước, rồi publisher với tham số)
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventPublisher -- dup          # PT4a (có TryAdd) / PT4b (tạm bỏ khối TryAdd)
dotnet run --project src/EventPublisher -- v2           # payload v2 thêm trường Priority
dotnet run --project src/EventPublisher -- all          # phát lại 5 sự kiện
dotnet run --project src/EventPublisher -- order.created.v2   # PT1: cần thêm order.#, # và order.* đang nghe
```

**Phần 3 + BT1 – EventDrivenNotificationSystem (mỗi dòng một cửa sổ, theo thứ tự):**

```powershell
cd ..\EventDrivenNotificationSystem
dotnet build EventDrivenNotificationSystem.slnx

dotnet run --project src/Submission.Api            # cổng 5200
dotnet run --project src/Notification.Api          # cổng 5300
dotnet run --project src/Grading.Worker            # nghe edusubmit.grading.jobs
dotnet run --project src/Analytics.Worker          # BT1: nghe submission.received + submission.graded
dotnet run --project src/Submission.RealtimeClient # nộp bài 21001 và chờ SignalR tối đa 15 giây
```

Kiểm thử HTTP bằng VS Code + REST Client: mở `EventDrivenNotificationSystem/requests.http`, bấm **Send Request** cho từng ca (thứ tự 1 → 9; ca 5 chờ vài giây đến khi Graded). Có thể chạy cùng lúc nhiều cửa sổ; khi muốn ID quay lại 21001 thì dừng hết tiến trình ứng dụng (giữ broker) rồi khởi động lại `Submission.Api`.

## 9. Bảng tổng hợp ảnh minh chứng

Tất cả ảnh đều là ảnh chụp màn hình thật 1920 × 1080 (PNG, có thanh tác vụ và đồng hồ), mỗi tệp nhỏ hơn 1 MB và đều được nhúng trong README này.

| Ảnh | Nội dung minh chứng | Dung lượng |
|---|---|---|
| `anh/B1.png` | B0: lệnh `docker run ... --hostname rmq-dtc245200210` và RabbitMQ Management Overview có `rabbit@rmq-dtc245200210` | 379.558 byte |
| `anh/B2.png` | P6: 4 cửa sổ – publisher phát 5 sự kiện, `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5, cùng EventId `EVT-0210-…` | 341.045 byte |
| `anh/B3.png` | P6: `demo.events` → Bindings có đúng `#`, `order.*`, `user.*`, node `rabbit@rmq-dtc245200210` | 259.071 byte |
| `anh/B4.png` | E8: 4 cửa sổ luồng EduSubmit cho bài `21001` – API nhận bài, worker chấm `score=8` phát `submission.graded`, Notification.Api gửi SignalR nhóm `submission:21001`, client nhận `SignalR: submission 21001 da cham xong, score=8` | 332.269 byte |
| `anh/B5.png` | E8: tab Connections có `Grading.Worker-dtc245200210`, `Notification.Api-dtc245200210`, user guest, node `rabbit@rmq-dtc245200210` | 275.690 byte |
| `anh/B6.png` | E9: VS Code REST Client – `requests.http` bên trái, phản hồi ca 5 `HTTP/1.1 200 OK`, `submissionId: 21001`, `studentId: dtc245200210`, `score: 8`, `status: Graded` bên phải | 352.423 byte |
| `anh/CD1.png` | Chạy đúng từ đầu đến cuối sau khi khôi phục PT3: 4 cửa sổ mới cho bài `21001`, worker `score=8`, Notification.Api gửi SignalR, client nhận `score=8` | 326.453 byte |
| `anh/B7.png` | BT1: `Analytics.Worker` in `submission.received` và `submission.graded` cùng `SubmissionId: 21001`, `Score: 8`, số đếm `da nhan 1 bai, da cham 0 bai` rồi `da nhan 1 bai, da cham 1 bai`, có `[dtc245200210]` | 151.838 byte |
| `anh/PT1.png` | PT1: `EVT-0210-130672` key `order.created.v2` – `order.*` không nhận, `order.#` và `#` cùng nhận | 286.108 byte |
| `anh/PT2a.png` | PT2a: Notification.Api tắt – queue `edusubmit.notifications.submission-graded` Ready 2, Consumers 0; worker đã chấm và phát sự kiện cho `21002`, `21003` | 307.503 byte |
| `anh/PT2b.png` | PT2b: bật lại Notification.Api – nhận đủ sự kiện `21002`, `21003`, queue Ready 0, Consumers 1 | 305.494 byte |
| `anh/PT3.png` | PT3: dòng mã sai `routingKey: "submission.grade"`, worker vẫn in `Da phat`, client in `Qua thoi gian cho thong bao SubmissionGraded` | 420.743 byte |
| `anh/PT4a.png` | PT4a: có `TryAdd` – một dòng `Nhan` và `Bo qua trung lap` cùng EventId `EVT-0210-bda85c` | 236.549 byte |
| `anh/PT4b.png` | PT4b: bỏ khối `TryAdd` – hai dòng `Nhan` cho cùng EventId `EVT-0210-5b448f` | 227.182 byte |

## 10. Bảng request mong đợi / thực tế (`requests.http`, E9)

| Ca | Request | Mong đợi | Thực tế (chạy bằng VS Code REST Client lúc 23:22–23:33 ngày 24/12/2026) |
|---|---|---|---|
| 1 | `GET {{api}}/` | 200, có MSSV | `200` body `Submission.Api (Bai 7) [dtc245200210] dang chay.` |
| 2 | `GET {{noti}}/` | 200, có `"student":"dtc245200210"` | `200` `{"service":"Notification.Api","student":"dtc245200210","status":"running"}` |
| 3 | `POST {{api}}/api/submissions` (JSON bài làm) | 202 Processing, bài đầu 21001 | `202` `{"submissionId":21001,"status":"Processing","statusUrl":"/api/submissions/21001"}` |
| 4 | `GET {{api}}/api/submissions/{{id}}` | 200 Processing | `200` `{"submissionId":21001,"status":"Processing"}` |
| 5 | `GET {{noti}}/api/submissions/{{id}}/notifications` | 200 Graded, đúng submissionId, studentId, score | Ngay lúc đầu `404`; sau ~4 giây `200` `{"submissionId":21001,"studentId":"dtc245200210","score":8,"status":"Graded","gradedAt":"2026-12-24T16:22:44.7162663+00:00"}` (ảnh B6) |
| 6 | `GET {{noti}}/api/submissions/99999/notifications` | 404 | `404` |
| 7 | `GET {{api}}/api/submissions/99999` | 404 | `404` |
| 8 | `POST {{api}}/api/submissions` (JSON cố ý thiếu phần cuối) | 400 | `400` |
| 9 | `POST {{noti}}/hubs/submissions/negotiate?negotiateVersion=1` | 200, có connectionId và availableTransports | `200` JSON có `connectionId`, `connectionToken`, `availableTransports` gồm 3 transport (WebSockets, ServerSentEvents, LongPolling); token không đưa vào ảnh |

## 11. Bảng tổng hợp 4 ca phá thử

| Ca | Thao tác | Dự đoán trước | Kết quả thực | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1 | Ba subscriber `order.*`, `order.#`, `#` đang nghe; phát `order.created.v2` (3 từ) | `order.*` không nhận; `order.#` và `#` cùng nhận một EventId | Publisher phát `EVT-0210-130672` key `order.created.v2` (162 byte) lúc 22:47:08; `order.*` im lặng; `order.#` và `#` đều nhận `EVT-0210-130672 [order.created.v2] v1.0 - Su kien order.created.v2 #1` | `*` khớp đúng một từ sau `order.` (không khớp `created.v2` gồm 2 từ), `#` khớp 0 hoặc nhiều từ; exchange chép bản sao vào từng queue khớp mẫu | `anh/PT1.png` |
| PT2 | Chỉ tắt Notification.Api; gửi ca 3 hai lần (nhận `21002`, `21003`); đợi worker chấm xong cả hai; bật lại Notification.Api | Queue bền giữ 2 sự kiện: Ready 2, Consumers 0; bật lại thì nhận đủ 2, Ready về 0, GET cả hai ID trả 200 Graded | Lúc 23:35:39 và 23:35:42 worker phát sự kiện cho `21002`, `21003`; queue `edusubmit.notifications.submission-graded` Ready 2, Consumers 0 lúc 23:37:07; bật lại lúc 23:37:42 nhận đủ `21002`, `21003` score=8, gửi SignalR; Ready 0, Consumers 1; GET cả hai trả `200` Graded (`21002` `gradedAt` 16:35:39, `21003` 16:35:42) | Khác P4 (chưa có queue/binding nên exchange bỏ tin), ở đây queue bền đã bind `submission.graded` nên RabbitMQ giữ bản sao tới khi consumer trở lại; worker và API không hề bị ảnh hưởng | `anh/PT2a.png`, `anh/PT2b.png` |
| PT3 | Sửa tạm routing key publish của worker thành `submission.grade` (thiếu `d`), build lại riêng worker, chạy client mới (bài `21004`), chờ đủ 15 giây | Không binding nào khớp; `mandatory=false` nên worker vẫn in `Da phat`, không lỗi; Notification không nhận, client hết 15 giây chờ, API vẫn Processing | Worker lúc 23:41:28 vẫn in `Da cham submission 21004: score=8. Da phat event submission.graded.` không lỗi; client in `Qua thoi gian cho thong bao SubmissionGraded.`; API `21004` vẫn `Processing`; `GET :5300/.../21004/notifications` trả `404`; queue Ready 0, Consumers 1 | Topic exchange bỏ message không khớp binding nào; vì `mandatory=false` broker không trả lỗi cho publisher; sự kiện mất im lặng. Đã khôi phục `submission.graded`, build lại và chạy đúng ở CD1 (`21001` score=8) | `anh/PT3.png` |
| PT4a | Subscriber `order.*` có `TryAdd`; publisher `dup` gửi hai tin `order.paid` cùng EventId | Một dòng `Nhan`, lần hai in `Bo qua trung lap` rồi ACK ngay | Publisher phát 2 lần `EVT-0210-bda85c` (158 và 166 byte) lúc 17:30:04; subscriber in `Nhan` một lần lúc 17:30:04, `Bo qua trung lap: EVT-0210-bda85c` lúc 17:30:05 | `ConcurrentDictionary.TryAdd` trả `false` ở lần trùng nên bỏ qua, chỉ xử lý nghiệp vụ một lần; khôi phục xong chạy lại `EVT-0210-8c79a0` vẫn đúng 1 `Nhan` + 1 `Bo qua trung lap` | `anh/PT4a.png` |
| PT4b | Comment toàn bộ khối `if (!processedIds.TryAdd(...))`, giữ ACK cuối; chạy lại subscriber và `dup` | Cả hai tin cùng được xử lý: hai dòng `Nhan` cho cùng EventId | Publisher phát 2 lần `EVT-0210-5b448f` lúc 22:48:27; subscriber in hai dòng `Nhan` cho cùng ID: 22:48:27 `(lan 1)` và 22:48:28 `(lan 2 - TRUNG)`. Sau khi khôi phục khối `TryAdd` và build lại, `EVT-0210-8c79a0` chỉ xử lý một lần | Không còn bộ nhớ chống trùng nên mỗi lần giao tin đều chạy nghiệp vụ; với thanh toán/gửi hàng thật đây là nguy cơ trừ tiền hoặc gửi hàng hai lần. Vì vậy consumer phải idempotent | `anh/PT4b.png` |

## 12. Trả lời ba câu hỏi (theo số liệu thật của lần chạy này)

### Câu 1 – Yêu cầu khác sự kiện thế nào, vì sao Grading.Worker không gọi HTTP tới Notification.Api?

**Yêu cầu (request/command)** là lời nhờ một thành phần *cụ thể* làm một việc và chờ phản hồi; người gửi phải biết địa chỉ, phải xử lý lỗi/timeout, và hai bên gắn chặt nhau (nếu Notification.Api tắt thì lời gọi HTTP thất bại ngay). **Sự kiện (event)** là thông báo “một sự thật đã xảy ra” đã xong (ví dụ `SubmissionGradedEvent {SubmissionId: 21001, Score: 8}`) phát lên topic exchange `edusubmit.submission.events` với key `submission.graded`; người phát không biết và không cần biết ai đang nghe, không chờ ai trả lời.

`Grading.Worker` không gọi HTTP tới `Notification.Api` vì: (1) worker chỉ có nhiệm vụ chấm bài rồi công bố sự kiện, việc thông báo là mối quan tâm của dịch vụ khác; (2) nếu gọi HTTP trực tiếp, khi Notification.Api chết (như PT2) worker sẽ lỗi hoặc phải tự retry, còn với RabbitMQ queue bền `edusubmit.notifications.submission-graded` đã giữ 2 sự kiện cho `21002`, `21003` và trả về Ready 0 khi Notification.Api bật lại; (3) thêm dịch vụ mới không phải sửa worker: ở BT1 chỉ thêm `Analytics.Worker` tự bind queue riêng `edusubmit.analytics.submission-events` với `submission.received` + `submission.graded`, `Grading.Worker` và `Notification.Api` giữ nguyên mà vẫn nhận đủ 2 sự kiện cho cùng bài `21001` lúc 23:49:57 và 23:49:59.

Số liệu thật ở B4 (bài `21001`): 23:18:16 API nhận bài và trả `202` `Processing`; 23:18:18 worker chấm `score=8` và phát `submission.graded`; cùng lúc 23:18:18 Notification.Api lưu thông báo và gửi SignalR nhóm `submission:21001`; client nhận `SignalR: submission 21001 da cham xong, score=8` sau khoảng 2 giây. Trong khi đó `GET /api/submissions/21001` ở API vẫn chỉ trả `Processing` (kết quả đi theo sự kiện chứ không ghi ngược vào API).

```mermaid
sequenceDiagram
    autonumber
    participant C as Submission.RealtimeClient
    participant API as Submission.Api (:5200)
    participant JQ as Queue edusubmit.grading.jobs
    participant W as Grading.Worker
    participant EX as Exchange edusubmit.submission.events (topic)
    participant NQ as Queue edusubmit.notifications.submission-graded
    participant N as Notification.Api (:5300)
    participant HUB as SignalR Hub /hubs/submissions

    C->>API: POST /api/submissions (studentId "dtc245200210", assignmentId 1)
    API->>API: Interlocked.Increment -> submissionId 21001 (Processing)
    API->>JQ: Publish GradingJobMessage (submissionId 21001, Persistent=true)
    API-->>C: 202 Accepted {submissionId:21001, status:"Processing", statusUrl:"/api/submissions/21001"}
    C->>N: SignalR WatchSubmission(21001)
    N->>HUB: JoinGroup("submission:21001")
    JQ->>W: Deliver job (23:18:16)
    W->>W: Cham bai ~2 giay -> score=8
    W->>EX: Publish SubmissionGradedEvent {SubmissionId:21001, Score:8} key="submission.graded" (23:18:18)
    EX->>NQ: Khop binding "submission.graded" -> chep ban sao
    W->>JQ: BasicAck job
    NQ->>N: Deliver event (23:18:18)
    N->>N: NotificationStore.Save(21001, score=8, Graded)
    N->>HUB: Send "SubmissionGraded" to group "submission:21001"
    HUB-->>C: SubmissionGraded {submissionId:21001, score:8}
    N->>NQ: BasicAck event
    Note over C: 23:18:18 "SignalR: submission 21001 da cham xong, score=8"
```

*(BT1 bổ sung thêm nhánh: ngay sau khi đẩy job, `Submission.Api` phát `SubmissionReceivedEvent` key `submission.received` lên cùng exchange; `Analytics.Worker` nhận bản sao riêng mà không ảnh hưởng luồng trên.)*

### Câu 2 – Vì sao mỗi subscriber một queue riêng? So sánh với nhiều worker chung queue ở Bài 6

Với pub/sub, mỗi subscriber cần **queue riêng** để mỗi subscriber nhận **một bản sao** của mọi sự kiện khớp mẫu. Nếu nhiều subscriber dùng chung một queue, RabbitMQ sẽ phân phối mỗi message cho đúng **một** consumer (mô hình công việc – competing consumers), tức là subscriber này nhận thì subscriber kia không nhận.

**Số liệu B2 (P6):** publisher phát 5 sự kiện `EVT-0210-8e98d8` (order.created), `EVT-0210-7b9e9c` (order.paid), `EVT-0210-deea97` (order.shipped), `EVT-0210-e880da` (user.registered), `EVT-0210-0d2104` (user.updated). `order.*` nhận 3 tin order, `user.*` nhận 2 tin user, `#` nhận đủ 5 tin – tổng **10 lượt giao** từ 5 sự kiện; cùng một EventId (ví dụ `EVT-0210-8e98d8`) xuất hiện ở cả cửa sổ `order.*` và `#`. Nếu dùng chung queue thì tổng chỉ còn 5 lượt giao và mỗi mã chỉ hiện ở một cửa sổ. Tương tự ở PT1, key `order.created.v2` mang `EVT-0210-130672`: `order.*` nhận **0** tin, còn `order.#` (binding `order.#`) và `#` (binding `#`) mỗi queue nhận **1** bản sao cùng mã.

**So với Bài 6:** `edusubmit.grading.jobs` là hàng đợi công việc dùng chung cho các worker chấm bài – mỗi job chỉ cần một worker làm. Trong bài này E3 cho thấy `edusubmit.grading.jobs` Ready 1, Consumers 0; bật E4 thì Ready 0, Unacked 0, Consumers 1 và bài `21001` được chấm đúng một lần. Ở PT2, khi Notification.Api tắt, worker vẫn là consumer duy nhất của `edusubmit.grading.jobs` nên xử lý liền `21002`, `21003`; còn queue thông báo `edusubmit.notifications.submission-graded` đứng riêng với Ready 2, Consumers 0. Nhờ tách queue riêng mà sau này thêm `Analytics.Worker` (BT1) chỉ cần queue bền thứ ba `edusubmit.analytics.submission-events` bind `submission.received` + `submission.graded`, không giành mất sự kiện của Notification.Api: trong lần chạy BT1, Notification.Api vẫn báo `score=8` cho `21001` còn Analytics.Worker đếm `da nhan 1 bai, da cham 1 bai`.

### Câu 3 – Vì sao phát trước rồi mới ACK? Phân tích sập giữa chừng, giao ít nhất một lần, xử lý trùng và giới hạn lưu ID trong RAM

**Vì sao phát trước rồi mới ACK:** trong `Grading.Worker`, sau khi chấm xong (khoảng 2 giây), worker gọi `PublishGradedEventAsync(...)` lên `edusubmit.submission.events` rồi **mới** gọi `BasicAckAsync` cho job trong `edusubmit.grading.jobs` (E5). Nếu ACK job trước rồi mới phát, việc công bố kết quả không còn gì bảo đảm.

**Các tình huống sập giữa chừng:**

- Sập *trước khi* phát sự kiện (đang chấm hoặc vừa chấm xong, chưa publish): job vẫn chưa được ACK nên khi kết nối được thiết lập lại RabbitMQ giao lại job → worker chấm và phát lại; không mất kết quả.
- Sập *sau khi* đã phát nhưng *trước khi* ACK job: sự kiện đã nằm trong queue thông báo (không mất), đồng thời job chưa ACK sẽ được giao lại → worker chấm lại và phát thêm một sự kiện nữa. Đây là hệ quả của mô hình **giao ít nhất một lần (at-least-once)**: không mất tin nhưng có thể trùng. Vì vậy phía nhận phải **idempotent** (xử lý theo khóa/mã sự kiện, ví dụ `ConcurrentDictionary` + `TryAdd(evt.EventId, 0)` ở `EventSubscriber`).

**Bằng chứng PT4a và PT4b:** ở PT4a, publisher `dup` phát hai lần cùng `EVT-0210-bda85c`; subscriber có `TryAdd` chỉ in một dòng `Nhan` lúc 17:30:04 rồi `Bo qua trung lap: EVT-0210-bda85c` lúc 17:30:05. Ở PT4b, sau khi comment khối `TryAdd`, cùng kiểu phát trùng `EVT-0210-5b448f` lúc 22:48:27 bị xử lý hai lần (hai dòng `Nhan`, `(lan 1)` và `(lan 2 - TRUNG)`), tức nếu là thanh toán/gửi hàng thì đã trừ tiền hoặc giao hàng hai lần. Khôi phục khối `TryAdd` rồi thử lại với `EVT-0210-8c79a0` cho đúng một lần xử lý.

**Giới hạn của việc lưu ID trong RAM:** `ConcurrentDictionary` chỉ nằm trong tiến trình subscriber – khởi động lại là mất sạch nên tin phát lại sau đó (như sự kiện gửi lại do worker sập trước ACK) vẫn bị xử lý trùng; nó cũng không dùng chung được cho nhiều instance/queue khác nhau và phình bộ nhớ dần theo thời gian. Hệ thống thật cần lưu khóa chống trùng bền vững (bảng unique key trong CSDL, Redis, hoặc outbox + inbox) và giới hạn thời gian lưu ID.

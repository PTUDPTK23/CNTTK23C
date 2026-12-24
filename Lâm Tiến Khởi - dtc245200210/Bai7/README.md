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

*README được cập nhật dần theo từng bước.*

# BÁO CÁO THỰC HÀNH BÀI 7: EVENT-DRIVEN & PUB/SUB VỚI RABBITMQ

* **Họ và tên:** Phạm Vũ Quang Hưng
* **MSSV:** `dtc245200483`
* **Cấu trúc thư mục `Bai7`:**
  * `PubSubDemo/` (Phần 2)
  * `EventDrivenNotificationSystem/` (Phần 3)
  * `anh/` (Ảnh minh chứng từng bước `B1...`, `PT1...`)
  * `README.md`

---

## PHẦN 1: BƯỚC 0 — KIỂM TRA MÁY VÀ BẬT RABBITMQ MANG MSSV (`B1`)

* **Lệnh khởi chạy RabbitMQ mang MSSV:**
  ```powershell
  docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200483 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
  ```
* **Kiểm tra (`P0-1`, `P0-2`):**

| Mã | Kiểm tra | Mong đợi | Kết quả thực tế |
|:---:|:---|:---|:---|
| **P0-1** | Trang Overview (`http://localhost:15672`), góc phải trên | `rabbit@rmq-dtc245200483` | Đạt — hiện đúng `Cluster rabbit@rmq-dtc245200483` và Node `rabbit@rmq-dtc245200483` |
| **P0-2** | Trạng thái ban đầu (`Connections`, `Exchanges`, `Queues`) | Chỉ có 7 exchange mặc định (`amq.*` và `(AMQP default)`), `Queues: 0` | Đạt — `Connections: 0`, `Channels: 0`, `Exchanges: 7`, `Queues: 0`, `Consumers: 0` |

* **Minh chứng Bước 0 (`B1`):**
  ![B1a - PowerShell bật RabbitMQ mang hostname rmq-dtc245200483](anh/B1a.jpg)
  ![B1b - RabbitMQ Management Overview hiện rabbit@rmq-dtc245200483](anh/B1b.png)

---

## PHẦN 2: `PubSubDemo` — MỘT BÊN PHÁT, NHIỀU BÊN NHẬN

### Bước 1: Tạo solution `PubSubDemo` và 3 project
* **Thao tác:** Tạo solution `PubSubDemo.slnx` gồm 3 project (`EventContracts`, `EventPublisher`, `EventSubscriber`), thêm project reference từ `EventPublisher` và `EventSubscriber` tới `EventContracts`, cài `RabbitMQ.Client` (`7.2.2`), tạo `.gitignore`, xóa `Class1.cs` mẫu và chạy `dotnet build`.
* **Minh chứng:**
  ![P1 - Tạo solution PubSubDemo và 3 project](anh/P1-tao-solution-pubsubdemo.jpg)

---

### Bước 2: Hợp đồng sự kiện và MSSV (`StudentInfo.cs`, `EventContracts.cs`)
* **Thao tác:**
  * Tạo `src/EventContracts/StudentInfo.cs` khai báo `Mssv = "dtc245200483"`, `Last4` (`0483`), `Tag` (`[dtc245200483]`).
  * Tạo `src/EventContracts/EventContracts.cs` định nghĩa `EventNames.Exchange = "demo.events"`, `RoutingKeys` (`order.created`, `order.paid`, `order.shipped`, `user.registered`, `user.updated`) và record `DemoEvent`.
  * Cập nhật tạm `src/EventPublisher/Program.cs` kiểm tra `EventPublisher` tham chiếu thành công `EventContracts`.
* **Minh chứng:**
  ![P2a - StudentInfo.cs với MSSV dtc245200483](anh/P2-studentinfo.png)
  ![P2b - EventContracts.cs khai báo Exchange và RoutingKeys](anh/P2-eventcontracts.jpg)
  ![P2c - EventPublisher kiểm tra hợp đồng Bước 2](anh/P2-publisher-buoc2.png)
  ![P2d - Kết quả chạy EventPublisher Bước 2](anh/P2-ketqua.png)

---

### Bước 3: `EventPublisher` kết nối RabbitMQ và khai báo exchange `demo.events` (`P3-1` – `P3-3`)
* **Thao tác:** Cập nhật `src/EventPublisher/Program.cs` kết nối RabbitMQ với `ClientProvidedName = "EventPublisher-dtc245200483"` và gọi `ExchangeDeclareAsync` tạo topic exchange `demo.events` (`durable: true`).
* **Minh chứng:**
  ![P3a - Code EventPublisher khai báo topic exchange](anh/P3-code.jpg)
  ![P3b - Kết quả chạy EventPublisher khai báo demo.events](anh/P3-ketqua.png)
  ![P3c - Tab Exchanges hiện demo.events (topic, durable)](anh/P3-exchanges.png)
  ![P3d - Tab Connections hiện EventPublisher-dtc245200483](anh/P3-connections.png)

---

### Bước 4: `EventPublisher` phát 5 sự kiện lên `demo.events` (`P4-1` – `P4-3`)
* **Thao tác:** Cập nhật `src/EventPublisher/Program.cs` tuần tự hóa `DemoEvent` sang JSON và phát 5 sự kiện (`order.created`, `order.paid`, `order.shipped`, `user.registered`, `user.updated`) lên topic exchange `demo.events` (chưa có subscriber nào đăng ký).
* **Minh chứng:**
  ![P4a - EventPublisher phát 5 sự kiện mang mã EVT-0483](anh/P4-phat-5-su-kien.jpg)
  ![P4b - Tab Queues trống (0 hàng đợi) vì exchange không giữ tin](anh/P4-queues-rong.png)

---

### Bước 5: `EventSubscriber` tạo hàng đợi riêng & bind theo mẫu (`P5-1` – `P5-4`)
* **Thao tác:** Cập nhật `src/EventSubscriber/Program.cs` tạo hàng đợi tạm riêng (`exclusive: true`, `autoDelete: true`) theo đối số `order.*` / `#`, bind vào `demo.events` (chưa bật consumer), rồi phát 5 sự kiện từ `EventPublisher` và kiểm tra `autoDelete` khi nhấn Enter tắt 2 subscriber.
* **Minh chứng:**
  ![P5a - Code EventSubscriber Bước 5](anh/P5-code.jpg)
  ![P5b - Chạy 2 subscriber (order.*, #) và EventPublisher](anh/P5-chay-2sub-pub.jpg)
  ![P5c - Exchange demo.events hiện 2 bindings (# và order.*)](anh/P5-bindings.png)
  ![P5d - Tab Queues hiện hash Ready=5 và order.star Ready=3](anh/P5-queues-ready.png)
  ![P5e - P5-4 nhấn Enter tắt 2 subscriber](anh/P5-tat-subscriber.jpg)
  ![P5f - P5-4 Tab Queues về 0 hàng đợi do autoDelete](anh/P5-queues-autodelete.png)

---

### Bước 6: `EventSubscriber` nhận tin và `ack` (`P6-1` – `P6-5`, `B2`, `B3`)
* **Thao tác:** Cập nhật `src/EventSubscriber/Program.cs` đăng ký `AsyncEventingBasicConsumer` với `autoAck: false`, giải mã `DemoEvent`, gọi `BasicAckAsync` sau khi xử lý (và `BasicNackAsync(..., requeue: false)` nếu bản tin null). Chạy đồng thời 4 cửa sổ: `order.*`, `user.*`, `#` và `EventPublisher`.
* **Kết quả:** `order.*` nhận 3 (`order.created`, `order.paid`, `order.shipped`), `user.*` nhận 2 (`user.registered`, `user.updated`), `#` nhận đủ 5 bản sao cùng `EventId` (`EVT-0483-...`).
* **Minh chứng (`B2`, `B3`):**
  ![P6 - Code EventSubscriber Bước 6](anh/P6-code.jpg)
  ![B2 - 4 cửa sổ subscriber order.*, user.*, # và EventPublisher](anh/B2.jpg)
  ![B3 - Exchange demo.events bảng Bindings 3 dòng và rabbit@rmq-dtc245200483](anh/B3.png)

---

### Bước 7: Chống xử lý trùng (`Idempotency`) & các chế độ phát (`P7-1` – `P7-3`)
* **Thao tác:**
  * Bổ sung `ConcurrentDictionary<string, byte>` trong `src/EventSubscriber/Program.cs` để bỏ qua bản tin trùng `EventId` nhưng vẫn `BasicAckAsync`.
  * Bổ sung chế độ dòng lệnh (`all`, `dup`, `v2`, routing key bất kỳ) trong `src/EventPublisher/Program.cs`.
* **Kết quả (`P7-1` – `P7-3`):**
  * `-- dup`: Lần 1 `Nhan: EVT-0483-5aefd0`, lần 2 `Bo qua trung lap: EVT-0483-5aefd0`.
  * `-- v2`: Subscriber cũ đọc được sự kiện `v2.0` (bỏ qua trường lạ `Priority` — tương thích tiến).
  * Bật thêm cửa sổ `order.*` thứ hai: báo lỗi `RESOURCE_LOCKED - cannot obtain exclusive access to locked queue 'demo.subscriber.order.star'`.
* **Minh chứng:**
  ![P7a - Code EventPublisher các chế độ phát và build 0 lỗi](anh/P7-publisher-code.jpg)
  ![P7b - Code EventSubscriber chống xử lý trùng](anh/P7-subscriber-code.jpg)
  ![P7c - Kết quả chạy P7-1 dup, P7-2 v2 và P7-3 RESOURCE_LOCKED](anh/P7-ketqua-dup-v2-exclusive.jpg)

---

## PHẦN 3: `EventDrivenNotificationSystem` (EDUSUBMIT 7.3 — CHẤM XONG PHÁT SỰ KIỆN, BÁO QUA SIGNALR)

### Bước 1: Tạo solution và 5 project (`E1-1`, `E1-2`)
* **Thao tác:** Tạo solution `EventDrivenNotificationSystem.slnx` gồm 5 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Api`, `Submission.RealtimeClient`), cài gói `RabbitMQ.Client` (`7.2.2`) & `Microsoft.AspNetCore.SignalR.Client` (`10.0.15`), tạo `.gitignore`, đặt cổng `5200` (`Submission.Api`) và `5300` (`Notification.Api`), cấu hình `RabbitMq:HostName = "localhost"`.
* **Minh chứng:**
  ![E1a - Tạo solution 5 project, cài gói và gitignore](anh/E1-tao-solution-5-project.jpg)
  ![E1b - Cấu hình cổng 5200 cho Submission.Api](anh/E1-submission-launchsettings.png)
  ![E1c - Cấu hình cổng 5300 cho Notification.Api](anh/E1-notification-launchsettings.png)
  ![E1d - Cấu hình appsettings.json cho Submission.Api](anh/E1-submission-appsettings.png)
  ![E1e - Cấu hình appsettings.json cho Notification.Api](anh/E1-notification-appsettings.png)

---

### Bước 2: Hợp đồng chung (`StudentInfo.cs`, `Messages.cs`) (`E2-1`)
* **Thao tác:**
  * Tạo `src/EduSubmit.Contracts/StudentInfo.cs` với `Mssv = "dtc245200483"` (`SubmissionIdBase = 48300` → bài nộp bắt đầu từ `48301`).
  * Tạo `src/EduSubmit.Contracts/Messages.cs` định nghĩa `MessagingNames` (`GradingQueue`, `SubmissionEventsExchange`, `SubmissionGradedRoutingKey`, `NotificationQueue`) và các record (`SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionGradedEvent`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse`, `SubmissionNotification`).
* **Minh chứng:**
  ![E2a - StudentInfo.cs với MSSV dtc245200483](anh/E2-studentinfo.png)
  ![E2b - Messages.cs định nghĩa hợp đồng sự kiện và job](anh/E2-messages.jpg)

---

### Bước 3: `Submission.Api` nhận bài, đẩy job, trả `202 Accepted` & tạo `requests.http` (`E3-1` – `E3-6`)
* **Thao tác:** Cập nhật `src/Submission.Api/Program.cs` chạy cổng `5200` (mã bài bắt đầu từ `48301`), tạo `requests.http` với `@id = 48301`, `studentId = "dtc245200483"`, chạy thử các ca 1, 3, 4, 7, 8 và kiểm tra tab Queues (`edusubmit.grading.jobs` có `Ready = 1`).
* **Minh chứng:**
  ![E3a - Code Submission.Api](anh/E3-submission-api-code.jpg)
  ![E3b - File requests.http](anh/E3-requests-http.jpg)
  ![E3c - Ca 1 GET / trả 200 OK](anh/E3-ca1-200.jpg)
  ![E3d - Ca 3 POST /api/submissions trả 202 Accepted (48301)](anh/E3-ca3-202.jpg)
  ![E3e - Ca 4 trả 404 khi chưa có](anh/E3-ca4-404.jpg)
  ![E3f - Ca 7 GET 99999 trả 404 Not Found](anh/E3-ca7-404.jpg)
  ![E3g - Ca 8 JSON hỏng trả 400 Bad Request](anh/E3-ca8-400.jpg)
  ![E3h - Tab Queues edusubmit.grading.jobs Ready = 1](anh/E3-queues-ready1.png)

---

### Bước 4: `Grading.Worker` nhận job và chấm (chưa phát sự kiện) (`E4-1` – `E4-3`)
* **Thao tác:** Cập nhật `src/Grading.Worker/Program.cs` nhận job từ `edusubmit.grading.jobs`, chấm điểm giả lập 2 giây và `BasicAckAsync` (chưa phát sự kiện sang exchange).
* **Kết quả:** Worker chấm `submission 48301: score=8`, hàng đợi `edusubmit.grading.jobs` về `Ready = 0, Unacked = 0`, gọi `GET /api/submissions/48301` vẫn trả `"Processing"`.
* **Minh chứng:**
  ![E4a - Code Grading.Worker Bước 4](anh/E4-worker-code.jpg)
  ![E4b - Grading.Worker chấm bài 48301](anh/E4-worker-cham.png)
  ![E4c - Hàng đợi edusubmit.grading.jobs về Ready = 0](anh/E4-queues-ready0.png)
  ![E4d - GET /api/submissions/48301 vẫn ở trạng thái Processing](anh/E4-get-48301-processing.jpg)

---

### Bước 5: `Grading.Worker` phát sự kiện `submission.graded` (`E5-1` – `E5-4`)
* **Thao tác:** Cập nhật `src/Grading.Worker/Program.cs` khai báo topic exchange `edusubmit.submission.events` (`durable: true`), phát `SubmissionGradedEvent` (trước khi `BasicAckAsync`) với routing key `submission.graded`.
* **Kết quả:** Tab Exchanges xuất hiện `edusubmit.submission.events` (`topic`, `durable`), mục Bindings trống do chưa có dịch vụ đăng ký nhận, Tab Queues chỉ có `edusubmit.grading.jobs`.
* **Minh chứng:**
  ![E5a - Cập nhật Grading.Worker phát sự kiện](anh/E5-worker-code.jpg)
  ![E5b - Chạy Grading.Worker lắng nghe và phát sự kiện](anh/E5-worker-chay.png)
  ![E5c - Tab Exchanges hiện edusubmit.submission.events](anh/E5-exchanges.png)
  ![E5d - Exchange edusubmit.submission.events chưa có binding](anh/E5-exchange-bindings-rong.png)
  ![E5e - Tab Queues chỉ có edusubmit.grading.jobs](anh/E5-queues.png)

---

### Bước 6: `Notification.Api` nhận sự kiện `submission.graded` (chưa có SignalR) (`E6-1` – `E6-7`)
* **Thao tác:** Cập nhật `src/Notification.Api/Program.cs` (cổng `5300`) đăng ký `BackgroundService` nghe hàng đợi bền `edusubmit.notifications.submission-graded` (bind với `submission.graded`), lưu `SubmissionNotification` vào `NotificationStore` rồi `BasicAckAsync`.
* **Kết quả:**
  * `GET {{noti}}/` trả `200 OK` (`Notification.Api (Bai 7) [dtc245200483] dang chay.`).
  * Gửi ca 3 (`submissionId: 48302`), sau ~2 giây gọi ca 5 (`GET /api/submissions/48302/notifications`) trả `200 OK` với `score: 8`, `status: "Graded"`, trong khi ca 4 bên `Submission.Api` vẫn là `"Processing"` và ca 6 (`99999`) trả `404 Not Found`.
* **Minh chứng:**
  ![E6a - Code Notification.Api Bước 6](anh/E6-notification-code.jpg)
  ![E6b - Chạy Notification.Api trên cổng 5300](anh/E6-notification-chay.png)
  ![E6c - Ca 2 GET {{noti}}/ trả 200 OK](anh/E6-ca2-200.jpg)
  ![E6d - Ca 3 POST trả 202 Accepted (48302)](anh/E6-ca3-48302-202.jpg)
  ![E6e - Ca 5 GET notifications trả 200 Graded score=8](anh/E6-ca5-200-graded.jpg)
  ![E6f - Ca 4 GET bên Submission.Api vẫn là Processing](anh/E6-ca4-200-processing.jpg)
  ![E6g - Ca 6 GET 99999/notifications trả 404 Not Found](anh/E6-ca6-404.jpg)

---

### Bước 7: `Notification.Api` thêm SignalR hub (`E7-1` – `E7-3`)
* **Thao tác:** Cập nhật `src/Notification.Api/Program.cs` thêm `AddSignalR()`, `MapHub<SubmissionHub>("/hubs/submissions")` (nhóm `submission:{submissionId}` qua `WatchSubmission(int submissionId)`) và dùng `IHubContext<SubmissionHub>` gửi thông báo `"SubmissionGraded"` tới đúng nhóm đang theo dõi bài nộp. Kiểm tra hub sẵn sàng bằng Ca 9 (`negotiate`).
* **Minh chứng:**
  ![E7a - Code Notification.Api tích hợp SignalR](anh/E7-notification-signalr-code.jpg)
  ![E7b - Ca 9 SignalR negotiate trả 200 OK](anh/E7-ca9-negotiate.png)

---

### Bước 8: Máy khách `Submission.RealtimeClient` nộp bài và nhận kết quả qua SignalR (`E8-1` – `E8-3`, `B4`, `B5`)
* **Thao tác:** Cập nhật `src/Submission.RealtimeClient/Program.cs` kết nối SignalR tới `http://localhost:5300/hubs/submissions`, đăng ký nhận `"SubmissionGraded"`, gọi `POST /api/submissions` tới `5200` (`202 Accepted`), gọi `WatchSubmission(accepted.SubmissionId)` và chờ tối đa 15 giây (`Task.WhenAny`).
* **Kết quả (`B4`, `B5`):**
  * Cả 4 cửa sổ chạy đồng thời xử lý bài `48301`: `Submission.Api` nhận bài → `Grading.Worker` chấm `score=8` và phát `submission.graded` → `Notification.Api` đẩy SignalR nhóm `submission:48301` → `Submission.RealtimeClient` in `[dtc245200483] SignalR: submission 48301 da cham xong, score=8`.
  * Tab `Connections` trên `http://localhost:15672` hiển thị đủ `Grading.Worker-dtc245200483`, `Notification.Api-dtc245200483` và cluster `rabbit@rmq-dtc245200483`.
* **Minh chứng (`B4`, `B5`):**
  ![B4 - 4 cửa sổ Submission.Api, Notification.Api, Grading.Worker và Submission.RealtimeClient](anh/B4.png)
  ![B5 - Tab Connections trên RabbitMQ Management hiện Grading.Worker và Notification.Api](anh/B5.png)

---

### Bước 9: Chạy đủ 8 ca trong `requests.http` (`B6`)
* **Thao tác:** Chạy đủ 8 ca trong `EventDrivenNotificationSystem/requests.http` khi 3 máy chủ (`Submission.Api`, `Notification.Api`, `Grading.Worker`) đang chạy: Ca 1 (`GET 5200/` → `200`), Ca 2 (`GET 5300/` → `200`), Ca 3 (`POST` → `202`), Ca 4 (`GET 5200` → `200 Processing`), Ca 5 (`GET 5300/notifications` → `200 Graded`), Ca 6 (`404`), Ca 7 (`404`), Ca 8 (JSON hỏng → `400`).
* **Minh chứng (`B6`):**
  ![B6 - requests.http phản hồi ca 5 (200 Graded) cho 48307](anh/B6-requests-ca5-48307-graded.jpg)
  ![E9a - Ca 4 GET Submission.Api 48307 vẫn là Processing](anh/E9-ca4-48307-processing.jpg)
  ![E9b - Kết quả chạy đủ 8 ca requests.http](anh/E9-8ca-requests-http.png)

---

## PHẦN 4: PHÁ THỬ `PT1`–`PT4`

| STT | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (đã chạy) | Giải thích | Ảnh |
|:---:|:---|:---|:---|:---|:---|
| **PT1** | `PubSubDemo`: đang chạy `order.*`, bật thêm `order.#`, rồi phát `EventPublisher -- order.created.v2` | Chỉ `order.#` nhận được; `order.*` không nhận vì routing key có 3 từ (`order.created.v2`) | `EventPublisher` phát `EVT-0483-652d33 key=order.created.v2`; cửa sổ `order.#` in `Nhan: EVT-0483-652d33 [order.created.v2]`, còn cửa sổ `order.*` im lặng không nhận | Trong Topic Exchange, `*` chỉ khớp **đúng 1 từ** sau `order.` (2 từ), còn `#` khớp **0 hoặc nhiều từ** nên `order.#` khớp được `order.created.v2` (3 từ ngăn bằng dấu chấm) | ![PT1](anh/PT1.png) |
| **PT2** | `EduSubmit`: tắt `Notification.Api`, gửi ca 3 hai lần, mở tab `Queues` (`PT2a`); sau đó bật lại `Notification.Api` (`PT2b`) | Worker vẫn chấm bình thường không lỗi; 2 sự kiện nằm chờ trong hàng đợi bền `edusubmit.notifications.submission-graded` (`Ready = 2`); bật lại `Notification.Api` sẽ tự nhận bù cả 2 | **PT2a:** Worker chấm xong `48301`, `48302` không báo lỗi; trên `15672` hàng đợi `edusubmit.notifications.submission-graded` giữ `Ready = 2`. **PT2b:** Vừa bật `Notification.Api`, tự nhận bù cả `48301` và `48302` (`Ready` về `0`) | Hàng đợi `edusubmit.notifications.submission-graded` khai báo `durable: true` và đã `QueueBind` sẵn vào exchange nên **không bị mất sự kiện** khi dịch vụ nhận tắt (khác với `P4-3` khi chưa có hàng đợi nào bind) | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) |
| **PT3** | Sửa tạm ở `Grading.Worker`: `routingKey: "submission.grade"` (thiếu chữ `d`), chạy lại worker và `Submission.RealtimeClient` *(xong sửa lại đúng)* | Worker vẫn chấm và phát không báo lỗi; RabbitMQ bỏ qua vì không khớp binding `submission.graded`; máy khách chờ hết 15 giây sẽ báo quá thời gian | Worker vẫn chấm `48301: score=8` bình thường, không có dòng lỗi; máy khách `Submission.RealtimeClient` chờ đủ 15 giây rồi in `Qua thoi gian cho thong bao SubmissionGraded.` | Exchange không báo lỗi khi `mandatory: false` mà chỉ âm thầm loại bỏ bản tin không khớp `routingKey`; chỉ cần lệch 1 ký tự cũng làm mất sự kiện nên bắt buộc dùng chung hằng số trong `EduSubmit.Contracts` | ![PT3](anh/PT3.png) |
| **PT4** | `PubSubDemo`: bật `order.*`, phát `-- dup` khi **có** khối `processedIds.TryAdd(...)` (`PT4a`), sau đó **comment** khối này rồi phát `-- dup` lần nữa (`PT4b`) | Có khối: `EventId` chỉ xử lý 1 lần, lần 2 `Bo qua trung lap`. Comment khối: cùng `EventId` bị xử lý 2 lần | **PT4a (có khối):** `Nhan: EVT-0483-6cf217 ... (lan 1)` rồi `Bo qua trung lap: EVT-0483-6cf217`. **PT4b (đã comment):** in `Nhan: EVT-0483-667404` cả 2 lần (`lan 1` và `lan 2 TRUNG`). *(Đã bỏ comment khôi phục lại code gốc sau khi test)* | Không kiểm tra `EventId` (idempotency) khi RabbitMQ giao lại at-least-once sẽ khiến nghiệp vụ bị thực thi lặp lại; trong hệ thống thật nếu xử lý 2 lần sự kiện `"đã thanh toán"` sẽ gây trừ tiền/cộng điểm hoặc xuất hóa đơn 2 lần | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |

---

## PHẦN 5: BÀI TẬP MỞ RỘNG — BT1: `Analytics.Worker` (`B7`)

* **Thao tác:**
  1. Bổ sung `SubmissionReceivedRoutingKey = "submission.received"`, `AnalyticsQueue = "edusubmit.analytics.submission-events"` và record `SubmissionReceivedEvent` vào `src/EduSubmit.Contracts/Messages.cs`.
  2. Cập nhật `src/Submission.Api/Program.cs` phát thêm sự kiện `submission.received` lên exchange `edusubmit.submission.events` sau khi đẩy job (không sửa `Grading.Worker` và `Notification.Api`).
  3. Tạo project console `src/Analytics.Worker`, thêm vào `EventDrivenNotificationSystem.slnx`, khai báo hàng đợi bền riêng `edusubmit.analytics.submission-events`, bind 2 routing key (`submission.received` và `submission.graded`) để đếm và in thống kê theo thời gian thực.
* **Minh chứng (`B7`):**
  ![B7 - Analytics.Worker thống kê submission.received và submission.graded](anh/B7.png)

# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Mã sinh viên:** `dtc245200428`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Công nghệ:** C#, .NET 10 (`10.0.405`), `RabbitMQ.Client 7.2.2`, `Microsoft.AspNetCore.SignalR.Client 10.0.15`, RabbitMQ `3.13.7` (Erlang `26.2.5.16`), VS Code + REST Client (`humao.rest-client`), PowerShell (Windows)

> **Lưu ý môi trường (đối chiếu B1 với slide 59):** Máy thực hành không cài Docker Desktop nên không chạy được lệnh `docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200428 ...`. Thay vào đó, bài dùng RabbitMQ `3.13.7` + Erlang `26.2.5.16` cục bộ (thư mục dữ liệu riêng `%LOCALAPPDATA%\Bai7-RabbitMQ\data`) qua script [`bat-rabbitmq-local.ps1`](bat-rabbitmq-local.ps1) với `RABBITMQ_NODENAME=rabbit@rmq-dtc245200428`, `erl_inetrc` ánh xạ `127.0.0.1 -> rmq-dtc245200428`, và đặt tên hiển thị cluster `rabbit@rmq-dtc245200428` qua HTTP API chính thức (`PUT /api/cluster-name`). Do đó trong `B1.png` terminal hiển thị log `rabbitmq-server.bat` cục bộ (kèm `rabbit@rmq-dtc245200428.log` và `Starting broker... completed`), còn `B1-phu.png` bổ sung kiểm tra thực tế máy không có Docker và đối chiếu trực tiếp `/api/overview` với trang Overview. Trên máy có Docker Desktop, có thể thay bằng lệnh:
> ```powershell
> docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200428 --rm -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
> ```

## Kiểm tra dấu hiệu MSSV `dtc245200428`

1. **Trang quản trị RabbitMQ:** hiển thị `Cluster rabbit@rmq-dtc245200428` ở góc phải và node `rabbit@rmq-dtc245200428` trong bảng Nodes (`B1`, `B3`, `B5`, `PT2a`, `PT2b`).
2. **Tab Connections (`ClientProvidedName`):** `EventPublisher-dtc245200428`, `EventSubscriber-{pattern}-dtc245200428`, `Submission.Api-dtc245200428`, `Grading.Worker-dtc245200428`, `Notification.Api-dtc245200428`, `Analytics.Worker-dtc245200428`.
3. **Định danh theo `Last4 = "0428"`:**
   - `PubSubDemo`: `EventId` dạng `EVT-0428-<6 hex từ GUID>` (ví dụ `EVT-0428-31e887`, `EVT-0428-8b5fe4`, `EVT-0428-3b1452`).
   - `EduSubmit 7.3`: `SubmissionIdBase = int.Parse("0428") * 100 = 42800`, bài đầu tiên là số nguyên **`42801`**, tiếp theo `42802`, `42803`…
4. **Log ứng dụng:** mọi dòng log do chương trình in đều bắt đầu trực tiếp bằng `[dtc245200428]`.

## Thứ tự chạy chương trình

1. **Terminal 1 – RabbitMQ** (giữ mở suốt buổi):
   ```powershell
   .\bat-rabbitmq-local.ps1
   ```
   Trang quản trị: `http://localhost:15672` (`guest` / `guest`).
2. **Phần 2 – `PubSubDemo`** (chạy từ `Bai7/PubSubDemo`):
   ```powershell
   dotnet build
   dotnet run --project src/EventSubscriber -- "order.*"
   dotnet run --project src/EventSubscriber -- "user.*"
   dotnet run --project src/EventSubscriber -- "#"
   dotnet run --project src/EventPublisher
   ```
   Các chế độ bổ sung của `EventPublisher`: `-- dup`, `-- v2`, `-- order.created.v2`, `-- order.created 3`.
3. **Phần 3 – `EventDrivenNotificationSystem`** (chạy từ `Bai7/EventDrivenNotificationSystem`):
   ```powershell
   dotnet build
   dotnet run --project src/Submission.Api          # cổng 5200
   dotnet run --project src/Notification.Api        # cổng 5300
   dotnet run --project src/Grading.Worker
   dotnet run --project src/Analytics.Worker        # BT1 (tùy chọn cộng điểm)
   dotnet run --project src/Submission.RealtimeClient
   ```
   Kiểm thử REST Client: mở [`EventDrivenNotificationSystem/requests.http`](EventDrivenNotificationSystem/requests.http) trong VS Code và bấm `Send Request` lần lượt từng ca.

## Bảng ảnh minh chứng từng bước

| Ảnh | Bước | Nội dung kiểm tra | Minh chứng |
| --- | --- | --- | --- |
| B1 | B0 – RabbitMQ | Node `rabbit@rmq-dtc245200428` tại Overview (góc phải & bảng Nodes) và terminal khởi động broker cục bộ | ![B1](anh/B1.png) |
| B1-phụ | B0 – Đối chiếu Docker / local | Xác nhận máy chưa cài Docker nên dùng [`bat-rabbitmq-local.ps1`](bat-rabbitmq-local.ps1); live `/api/overview` và Overview đều trả `node = rabbit@rmq-dtc245200428`, `cluster_name = rabbit@rmq-dtc245200428` | ![B1-phu](anh/B1-phu.png) |
| B2 | P6 – PubSubDemo | 4 terminal: publisher phát 5 (`EVT-0428-31e887`, `d93d48`, `536783`, `b254c0`, `6a2b1f`), `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 | ![B2](anh/B2.png) |
| B3 | P6 – Bindings | `Exchanges -> demo.events -> Bindings` đủ 3 dòng (`#`, `order.*`, `user.*`), góc phải `Cluster rabbit@rmq-dtc245200428` | ![B3](anh/B3.png) |
| B4 | E8 – EduSubmit 7.3 | 4 terminal: API (`15:30:28`), Worker (`15:30:30`), Notification (`15:30:30`), Client nhận SignalR bài `42801`, `score=8` | ![B4](anh/B4.png) |
| B5 | E8 – Connections | `Grading.Worker-dtc245200428`, `Notification.Api-dtc245200428`, `Cluster rabbit@rmq-dtc245200428` | ![B5](anh/B5.png) |
| B6 | E9 – `requests.http` | Ca 5 trả `200 Graded`, `submissionId: 42801`, `studentId: "dtc245200428"`, `score: 8` (sạch, không còn ô `Start discussion`) | ![B6](anh/B6.png) |
| B6-phụ | E9 – Ca 4 (`Processing`) | `GET :5200/api/submissions/42801` vẫn trả `200 Processing` cho cùng `submissionId = 42801` | ![B6-phu](anh/B6-phu.png) |
| B6-ca2 | E9 – Ca 2 (`Notification.Api`) | `GET :5300/` trả `200 OK` có `"student": "dtc245200428"` | ![B6-ca2](anh/B6-ca2.png) |
| CD1 | Chạy đúng sau PT | Chạy lại luồng EduSubmit đầy đủ sau khi khôi phục phá thử: bài `42801` (`15:49:15 -> 15:49:17`, `score=8`) | ![CD1](anh/CD1.png) |
| B7 | BT1 – `Analytics.Worker` (cộng điểm) | Nghe `submission.received` (`da nhan 1 bai, da cham 0 bai`, `16:13:34`) và `submission.graded` (`da nhan 1 bai, da cham 1 bai`, `16:13:36`, `Score: 8`) cho cùng bài `42801`, có `[dtc245200428]`, đồng thời `RealtimeClient` nhận đúng SignalR `score=8` | ![B7](anh/B7.png) |

## Bảng kiểm thử `requests.http` (E9)

| Ca | Yêu cầu | Mong đợi | Kết quả thực tế |
| --- | --- | --- | --- |
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `200 OK` — `Submission.Api (Bai 7) [dtc245200428] dang chay.` |
| 2 | `GET http://localhost:5300/` | `200`, có `"student":"dtc245200428"` | `200 OK` — `{"service":"Notification.Api","student":"dtc245200428","status":"running"}` |
| 3 | `POST http://localhost:5200/api/submissions` | `202 Processing` | `202 Accepted` — `{"submissionId":42801,"status":"Processing","statusUrl":"/api/submissions/42801"}` |
| 4 | `GET http://localhost:5200/api/submissions/42801` | `200 Processing` | `200 OK` — `{"submissionId":42801,"status":"Processing"}` |
| 5 | `GET http://localhost:5300/api/submissions/42801/notifications` | `200 Graded`, đúng ID & điểm | `200 OK` — `{"submissionId":42801,"studentId":"dtc245200428","score":8,"status":"Graded","gradedAt":"2026-12-24T09:16:55.5139561+00:00"}` |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | `404` | `404 Not Found` |
| 7 | `GET http://localhost:5200/api/submissions/99999` | `404` | `404 Not Found` |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | `400` | `400 Bad Request` |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | `200`, có `connectionId` & 3 transport | `200 OK` — `connectionId: v8aFmj-eP6crRiPbOqAhwQ`, `availableTransports`: WebSockets, ServerSentEvents, LongPolling |

## Bảng phá thử PT1–PT4

| Mã | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| PT1 | Thêm subscriber `order.#`, phát `order.created.v2` | Dự đoán: `order.*` không nhận vì khóa có 3 từ còn `*` chỉ khớp đúng 1 từ; `order.#` và `#` đều nhận vì `#` khớp 0 hoặc nhiều từ. | Publisher phát `EVT-0428-3b1452` (`key=order.created.v2`, 164 byte) lúc `15:12:59`. `order.*` không nhận; `order.#` và `#` đều nhận cùng `EVT-0428-3b1452` lúc `15:13:00`. | `order.created.v2` có 3 từ ngăn bởi dấu chấm (`order`, `created`, `v2`). Ký tự `*` chỉ khớp đúng **1 từ** nên `order.*` chỉ nhận khóa 2 cấp và bỏ lỡ sự kiện âm thầm; `#` khớp **0 hoặc nhiều từ** nên cả `order.#` và `#` đều nhận bản sao. | ![PT1](anh/PT1.png) |
| PT2 | Tắt `Notification.Api`, nộp 2 bài, chờ worker chấm, bật lại | Dự đoán: do hàng đợi `edusubmit.notifications.submission-graded` khai báo `durable: true, autoDelete: false`, 2 sự kiện sẽ nằm chờ (`Ready 2, Consumers 0`) khi `Notification.Api` tắt; bật lại sẽ nhận đủ cả 2 và `Ready` về `0`. | Tắt `Notification.Api`, gửi 2 bài `42803` (`15:39:34`) và `42804` (`15:39:37`). Worker vẫn chấm bình thường, không lỗi; `edusubmit.notifications.submission-graded` giữ `Ready: 2, Consumers: 0, Persistent: 2`. Bật lại `Notification.Api` lúc `15:42:17`: nhận đủ cả `42803` và `42804` (`score=8`), `Ready` về `0`, `Consumers: 1`. | Khác hoàn toàn bước P4 (phát khi **chưa có binding/queue** nên tin mất hẳn): ở đây `edusubmit.notifications.submission-graded` là hàng đợi **bền** (`durable: true`, `exclusive: false`, `autoDelete: false`) và đã bind trước, nên dù `Notification.Api` tắt, exchange vẫn chép sự kiện vào hàng đợi giữ chờ. Đây là cách pub/sub RabbitMQ tách được cả chiều **thời gian**. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Sửa tạm `routingKey` worker thành `"submission.grade"`, chạy client | Dự đoán: worker vẫn in `Da phat` không báo lỗi (do `mandatory: false` và chuỗi log viết cứng), nhưng không có binding nào khớp nên sự kiện bị bỏ và client hết giờ chờ 15 giây (`Qua thoi gian cho thong bao SubmissionGraded.`). | Worker chấm `42805` (`score=8`) lúc `15:45:03` và vẫn in `Da phat event submission.graded.` mà không báo lỗi. Client nộp `42805` lúc `15:45:01`, chờ đủ 15 giây và in `Qua thoi gian cho thong bao SubmissionGraded.`. `Notification.Api` không nhận được sự kiện. | Vì `mandatory: false`, khi không có binding nào khớp khóa `"submission.grade"` (khác `"submission.graded"`), RabbitMQ **lặng lẽ hủy** sự kiện và không báo lỗi cho worker. Chuỗi log in cứng trong worker còn gây hiểu nhầm rằng đã phát thành công. Cách phòng tránh: luôn dùng hằng chung `MessagingNames.SubmissionGradedRoutingKey`, không gõ chuỗi tay. | ![PT3](anh/PT3.png) |
| PT4 | Chạy `-- dup` khi có và không có khối `TryAdd` | Dự đoán: khi có `TryAdd`, tin lần 1 được xử lý và tin lần 2 trùng `EventId` bị bỏ qua (`Bo qua trung lap`) nhưng vẫn ACK; khi comment khối `TryAdd`, cả 2 tin trùng `EventId` đều bị xử lý. | PT4a (có `TryAdd`): phát 2 lần `EVT-0428-8b5fe4` lúc `15:09:52`, subscriber nhận 1 lần và in `Bo qua trung lap: EVT-0428-8b5fe4` lúc `15:09:53`. PT4b (đã bỏ `TryAdd`): phát 2 lần `EVT-0428-6fdd86` lúc `15:15:30`, subscriber xử lý **cả 2 lần** (`lan 1` và `lan 2 - TRUNG`). | RabbitMQ giao tin *ít nhất một lần* (at-least-once). Không có cơ chế idempotency (`TryAdd(EventId)`), hệ thống thanh toán có thể trừ tiền / cộng điểm / tạo đơn **hai lần** cho cùng một giao dịch khi ACK bị thất lạc hoặc consumer sập giữa chừng. Lưu ý `ConcurrentDictionary` trong RAM sẽ mất khi restart tiến trình; hệ thống thật cần lưu vào CSDL hoặc Redis có TTL. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

## Ghi chú kết quả kiểm thử trung gian khác

- **P3-4 (lệch loại exchange):** khai báo lại `demo.events` kiểu `Fanout` khi đang là `Topic` → RabbitMQ từ chối ngay với lỗi `406 PRECONDITION_FAILED - inequivalent arg 'type' for exchange 'demo.events' ... received 'fanout' but current is 'topic'`.
- **P3-5 (tắt broker):** `EventPublisher` ném `BrokerUnreachableException: None of the specified endpoints were reachable`.
- **P4 (chưa có subscriber):** phát 5 sự kiện thành công nhưng `Queue count = 0`, exchange không lưu tin nên cả 5 sự kiện mất hẳn.
- **P5 (chưa consume):** `demo.subscriber.order.star` giữ `Ready = 3, Consumers = 0`; `demo.subscriber.hash` giữ `Ready = 5, Consumers = 0`. Đóng cả hai subscriber thì cả hai hàng đợi tự xóa (`queues after close = 0`).
- **P7-2 (`-- v2`):** subscriber cũ không có trường `Priority` vẫn giải mã được `EVT-0428-9daf89` (`v2.0`) và bỏ qua trường lạ mà không lỗi (thấy ngay trong `PT4a.png`).
- **P7-3 (trùng queue `exclusive`):** mở cửa sổ `order.*` thứ hai khi cửa sổ đầu đang chạy → sập với lỗi `405 RESOURCE_LOCKED - cannot obtain exclusive access to locked queue 'demo.subscriber.order.star'`.
- **E6 (bất đồng bộ):** nộp bài `42804`, gọi ngay `GET /api/submissions/42804/notifications` nhận `404 Not Found`; đợi 3,5 giây gọi lại nhận `200 OK` (`score=8, status="Graded"`), trong khi `GET :5200/api/submissions/42804` vẫn trả `200 Processing`.
- **BT1 (`Analytics.Worker`):** phát hiện và sửa race condition trong `Submission.Api`: ban đầu mở 2 kết nối RabbitMQ liên tiếp làm `POST /api/submissions` trễ ~2 giây khiến client lỡ thông báo SignalR. Đã gộp vào `PublishJobAndReceivedAsync` (một kết nối duy nhất: **đẩy job vào `edusubmit.grading.jobs` trước rồi mới phát `submission.received`**, đúng thứ tự hướng dẫn trang 38), không sửa `Grading.Worker` hay `Notification.Api`. Kết quả thực tế trong `B7.png` với bài `42801`: `Analytics.Worker` nhận `submission.received` (`da nhan 1 bai, da cham 0 bai`, `16:13:34`) và `submission.graded` (`da nhan 1 bai, da cham 1 bai`, `16:13:36`, `Score: 8`); `RealtimeClient` nhận SignalR `score=8` lúc `16:13:36`.

## Trả lời 3 câu hỏi giải thích

### 1. Yêu cầu khác sự kiện thế nào? Vì sao `Grading.Worker` không gọi HTTP tới `Notification.Api`?

- **Yêu cầu (Request)** là mệnh lệnh điểm–điểm, biết rõ bên nhận (URL, cổng, hoặc tên hàng đợi công việc), thường chờ kết quả. Ví dụ: `POST http://localhost:5200/api/submissions` (“hãy nhận bài này”) hoặc `GradingJobMessage` trong hàng đợi `edusubmit.grading.jobs` (“hãy chấm bài này”).
- **Sự kiện (Event)** là một sự thật **đã xảy ra** (viết thì quá khứ), phát theo kiểu một–nhiều lên exchange kèm `routingKey`; bên phát không biết ai nghe và không chờ phản hồi. Ví dụ: `SubmissionGradedEvent` (`submission.graded`) mang đủ `submissionId`, `assignmentId`, `studentId`, `score`, `status`, `gradedAt`.
- **Vì sao `Grading.Worker` không gọi HTTP tới `Notification.Api`:** nếu gọi thẳng `http://localhost:5300`, worker bị gắn chặt với `Notification.Api` (chỉ cần đổi cổng, tắt bảo trì, hoặc thêm `Analytics.Worker` là phải sửa worker hoặc mất kết quả). Với pub/sub, worker chỉ phát `submission.graded` lên exchange `edusubmit.submission.events` — khi thêm `Analytics.Worker` ở BT1, số dòng sửa ở `Grading.Worker` và `Notification.Api` đều bằng **0**. Cũng vì luồng một chiều này mà trong ảnh `B6-phu.png`, `GET :5200/api/submissions/42801` vẫn trả `Processing` dù `Notification.Api` đã báo `Graded` (`B6.png`).

```mermaid
sequenceDiagram
    autonumber
    participant Client as Submission.RealtimeClient
    participant API as Submission.Api (:5200)
    participant JobQ as Queue: edusubmit.grading.jobs
    participant Worker as Grading.Worker
    participant Ex as Topic Exchange: edusubmit.submission.events
    participant NotiQ as Queue: edusubmit.notifications.submission-graded
    participant Noti as Notification.Api (:5300)

    Client->>Noti: Kết nối SignalR (/hubs/submissions)
    Client->>API: [15:30:28] POST /api/submissions (dtc245200428)
    API->>JobQ: Đẩy GradingJobMessage (42801)
    API-->>Client: 202 Accepted (submissionId=42801, Processing)
    Client->>Noti: WatchSubmission(42801) -> nhóm submission:42801
    JobQ->>Worker: Giao job 42801
    Note over Worker: Chấm bài 2 giây -> score=8
    Worker->>Ex: [15:30:30] Publish submission.graded (42801, score=8)
    Worker->>JobQ: BasicAckAsync (sau khi đã publish)
    Ex->>NotiQ: Định tuyến theo binding submission.graded
    NotiQ->>Noti: Giao SubmissionGradedEvent (42801)
    Noti-->>Client: [15:30:30] SignalR "SubmissionGraded" (42801, score=8)
```

### 2. Vì sao mỗi subscriber một hàng đợi riêng? So sánh với nhiều worker chung hàng đợi ở Bài 6

- Ở **Bài 6 (competing consumers)**, nhiều worker dùng **chung một hàng đợi** (`edusubmit.grading.jobs`) nhằm **chia việc**: mỗi job chỉ giao cho đúng **1** worker để tránh chấm trùng một bài nhiều lần.
- Ở **Bài 7 (pub/sub)**, mỗi subscriber tạo **một hàng đợi riêng** và bind vào exchange nhằm **nhận bản sao**: exchange sao chép sự kiện sang tất cả hàng đợi khớp mẫu.
- **Dẫn chứng từ `B2.png`:** `EventPublisher` chỉ phát **5** sự kiện (`EVT-0428-31e887` `order.created`, `EVT-0428-d93d48` `order.paid`, `EVT-0428-536783` `order.shipped`, `EVT-0428-b254c0` `user.registered`, `EVT-0428-6a2b1f` `user.updated`), nhưng vì có 3 hàng đợi riêng (`demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash`), tổng số bản tin được nhận là `3 + 2 + 5 = 10` — cùng mã `EVT-0428-31e887` xuất hiện ở cả cửa sổ `order.*` lẫn `#`.
- **Dẫn chứng từ `PT1.png`:** khi phát `order.created.v2` (`EVT-0428-3b1452`, khóa 3 từ), `demo.subscriber.order.star` (`order.*`) **không nhận** vì `*` chỉ khớp đúng 1 từ, trong khi cả `demo.subscriber.order.hash` (`order.#`) và `demo.subscriber.hash` (`#`) đều nhận cùng một mã `EVT-0428-3b1452`.
- Ngoài ra ở **P7-3**, khi bật hai cửa sổ cùng mẫu `order.*` với `exclusive: true`, cửa sổ thứ hai bị sập (`405 RESOURCE_LOCKED`). Muốn nhiều dịch vụ khác nhau cùng nghe thì mỗi dịch vụ phải đặt tên hàng đợi riêng; muốn nhiều bản sao của cùng một dịch vụ chia tải thì bỏ `exclusive` và dùng chung hàng đợi của dịch vụ đó.

### 3. Vì sao worker phát trước rồi mới ACK? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì?

- **So sánh hai thứ tự trong `Grading.Worker`:**
  - **Đúng (`publish → ack`):** chấm xong bài `42801` → phát `submission.graded` lên exchange → gọi `BasicAckAsync`. Nếu worker sập ngay sau khi phát nhưng chưa kịp ACK, RabbitMQ thấy mất kết nối và giao lại job `42801` để chấm lại và phát lại. Hệ quả xấu nhất là **trùng sự kiện** — xử lý được bằng idempotency.
  - **Sai (`ack → publish`):** ACK trước làm RabbitMQ xóa job khỏi `edusubmit.grading.jobs`. Nếu worker sập trước khi phát sự kiện, job đã mất và kết quả chấm biến mất vĩnh viễn (**mất dữ liệu**).
- **Nghĩa vụ của subscriber với đảm bảo *ít nhất một lần* (at-least-once):** vì mạng chập chờn, mất ACK hoặc worker sập có thể làm cùng một sự kiện đến nhiều lần, bên nhận bắt buộc phải **tự chống xử lý trùng (idempotent)** bằng `EventId`. Khi phát hiện mã đã xử lý, subscriber bỏ qua logic nghiệp vụ nhưng **vẫn phải ACK** để RabbitMQ xóa tin khỏi hàng đợi (không ACK thì tin sẽ bị giao lại mãi).
- **Dẫn chứng từ `PT4a.png` và `PT4b.png`:**
  - Ở `PT4a.png` (có `processedIds.TryAdd(evt.EventId, 0)`): publisher gửi 2 lần `EVT-0428-8b5fe4` (`order.paid`) lúc `15:09:52`; subscriber chỉ xử lý **1 lần** (`Nhan: EVT-0428-8b5fe4 ... lan 1`) và bỏ qua lần 2 (`Bo qua trung lap: EVT-0428-8b5fe4` lúc `15:09:53`).
  - Ở `PT4b.png` (tạm comment khối `TryAdd`): publisher gửi 2 lần `EVT-0428-6fdd86` (`order.paid`) lúc `15:15:30`; subscriber xử lý **cả 2 lần** (`lan 1` và `lan 2 - TRUNG`). Trong hệ thống thực tế, sự kiện `order.paid` bị xử lý 2 lần có thể dẫn tới trừ tiền hoặc xuất hàng hai lần.
- **Giới hạn của việc lưu `EventId` trong RAM:** `ConcurrentDictionary<string, byte>` chỉ tồn tại trong bộ nhớ tiến trình; nếu subscriber khởi động lại thì tập mã đã xử lý bị xóa sạch, hoặc nếu chạy nhiều bản sao (scale-out) thì các tiến trình không thấy bộ nhớ của nhau. Hệ thống thật cần lưu `EventId` vào CSDL (ràng buộc `UNIQUE` trong cùng transaction) hoặc Redis kèm TTL.

# Bài 7 – Event-driven Pub/Sub (RabbitMQ Topic Exchange + SignalR)

- **Sinh viên:** Vũ Hiếu Kiên – `dtc245200244` (lớp CNTT K23C)
- **Nội dung:** Pub/Sub với RabbitMQ: topic exchange, routing key và wildcard `*` / `#`, mỗi subscriber một hàng đợi riêng, chống xử lý trùng; hệ thống EduSubmit 7.3: chấm bài bất đồng bộ (Bài 6) rồi phát sự kiện `submission.graded` → Notification.Api → SignalR tới máy khách. Cộng điểm: BT1 (`Analytics.Worker`) và BT3 (`notifications.jsonl`).
- **Công nghệ:** .NET 10 (C#), `RabbitMQ.Client` 7.2.2, `Microsoft.AspNetCore.SignalR.Client` 10.0.15, ASP.NET Core Minimal API, RabbitMQ 3.13.7 (Erlang 26.2.5.11), VS Code + extension REST Client.

> **Thông tin định danh trong bài (dùng chung ở mọi project):**
> - MSSV: `dtc245200244` → 4 số cuối `0244`; tag log: `[dtc245200244]`
> - Mã bài nộp (EduSubmit): bắt đầu từ `0244 × 100 + 1` = **24401**, **24402**, …
> - Mã sự kiện (PubSubDemo): `EVT-0244-xxxxxx` (6 ký tự ngẫu nhiên)
> - Tên kết nối RabbitMQ: `EventPublisher-dtc245200244`, `Grading.Worker-dtc245200244`, `Notification.Api-dtc245200244`, `Analytics.Worker-dtc245200244`…
> - RabbitMQ node: `rabbit@rmq-dtc245200244` (cổng 5672 / 15672, `guest` / `guest`)

---

## 1. Cấu trúc thư mục

```text
Bai7/
├── PubSubDemo/                              # Phần 2: ví dụ Pub/Sub cơ bản
│   ├── PubSubDemo.slnx
│   └── src/
│       ├── EventContracts/                  # EventNames (demo.events), RoutingKeys, DemoEvent, StudentInfo
│       ├── EventPublisher/                  # Bên phát: all | dup | v2 | <routing key> [soLuong]
│       └── EventSubscriber/                 # Bên đăng ký: order.* | user.* | # | order.# ...
├── EventDrivenNotificationSystem/           # Phần 3: EduSubmit 7.3
│   ├── EventDrivenNotificationSystem.slnx
│   ├── requests.http                        # 9 request REST Client (ca 1..8 + ca 9 negotiate) – ca 5 là ảnh B6
│   └── src/
│       ├── EduSubmit.Contracts/             # MessagingNames, record job / sự kiện / DTO, StudentInfo
│       ├── Submission.Api/                  # API cổng 5200: nhận bài → đẩy job → trả 202; BT1 phát thêm submission.received
│       ├── Grading.Worker/                  # Nhận job → chấm 2s → phát sự kiện submission.graded
│       ├── Notification.Api/                # Cổng 5300: nghe sự kiện → lưu + ghi notifications.jsonl + SignalR hub
│       ├── Submission.RealtimeClient/       # Máy khách: nộp bài qua REST + chờ thông báo SignalR (tối đa 15s)
│       └── Analytics.Worker/                # (BT1) dịch vụ thứ ba: đếm submission.received / submission.graded
├── anh/                                     # 13 ảnh thật: B1..B7, PT1, PT2a, PT2b, PT3, PT4a, PT4b
├── logs/                                    # log chạy thật của các kịch bản + test-pubsub.txt, test-edu.txt...
├── NuGet.Config                             # Nguồn nuget.org (tránh nguồn lỗi trong máy)
└── README.md
```

---

## 2. Chuẩn bị RabbitMQ và cách chạy

### 2.1. RabbitMQ

Cách chuẩn (Docker) – đặt hostname theo MSSV để trang quản trị hiện `rabbit@rmq-dtc245200244`:

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200244 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Management UI: <http://localhost:15672> (`guest` / `guest`).

> **Trung thực về môi trường chạy:** trên máy em lúc làm bài **Docker Desktop không chạy được daemon**, nên em dùng bản **RabbitMQ 3.13.7 + Erlang portable** đặt sẵn từ Bài 6 tại
> `C:\Users\hieuk\AppData\Local\Bai6-RabbitMQ` (dữ liệu/log riêng trong `C:\Users\hieuk\AppData\Local\Bai7-RabbitMQ`). Cùng cổng 5672 / 15672, cùng user `guest`, hành vi giống hệt container Docker. Mọi ảnh và log trong bài đều chạy thật với RabbitMQ này.
>
> Các biến môi trường đã dùng để bật node `rabbit@rmq-dtc245200244` (PowerShell):
>
> ```powershell
> $rmq = "$env:LOCALAPPDATA\Bai6-RabbitMQ\rabbitmq_server-3.13.7"
> $env:ERLANG_HOME = "$env:LOCALAPPDATA\Bai6-RabbitMQ\erlang"
> $env:RABBITMQ_HOME = $rmq
> $env:Path = "$env:ERLANG_HOME\bin;$rmq\sbin;$env:Path"
> $env:RABBITMQ_NODENAME = "rabbit@rmq-dtc245200244"
> $env:RABBITMQ_MNESIA_BASE = "$env:LOCALAPPDATA\Bai7-RabbitMQ\data"
> $env:RABBITMQ_LOG_BASE = "$env:LOCALAPPDATA\Bai7-RabbitMQ\log"
> $env:RABBITMQ_CONFIG_FILE = "$env:LOCALAPPDATA\Bai7-RabbitMQ\data\rabbitmq"
> $env:RABBITMQ_ENABLED_PLUGINS_FILE = "$env:LOCALAPPDATA\Bai7-RabbitMQ\data\enabled_plugins"
> $env:RABBITMQ_PLUGINS_EXPAND_DIR = "$env:LOCALAPPDATA\Bai7-RabbitMQ\data\plugins"
> $env:ERL_INETRC = "$env:LOCALAPPDATA\Bai7-RabbitMQ\data\inetrc"
> & "$rmq\sbin\rabbitmq-server.bat"
> ```
>
> Trong `inetrc` có `{lookup, [file, native]}.` và ánh xạ host `rmq-dtc245200244` về `127.0.0.1` (cùng tên máy) để Erlang phân giải được tên node. Chờ log `Server startup complete` rồi mở `http://localhost:15672`. Ảnh **B1** (`anh/B1.png`): PowerShell bật RabbitMQ + trang Overview hiện `rabbit@rmq-dtc245200244`, `RabbitMQ 3.13.7`, `Erlang 26.2.5.11`.

Các exchange / hàng đợi dùng trong bài:

| Thành phần | Tên | Kiểu | Ghi chú |
|---|---|---|---|
| Exchange PubSubDemo | `demo.events` | topic, durable | EventPublisher khai báo; subscriber bind theo mẫu |
| Hàng đợi subscriber | `demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash`, `demo.subscriber.order.hash` | exclusive, autoDelete, không durable | Tự tạo theo pattern, tự xóa khi subscriber tắt |
| Hàng đợi công việc | `edusubmit.grading.jobs` | durable | Exchange mặc định `""`, routing key = tên hàng đợi; Grading.Worker là competing consumer |
| Exchange sự kiện | `edusubmit.submission.events` | topic, durable | Grading.Worker / API / Notification / Analytics cùng khai báo (idempotent) |
| Hàng đợi thông báo | `edusubmit.notifications.submission-graded` | durable | Binding `submission.graded` – riêng của Notification.Api |
| Hàng đợi Analytics (BT1) | `edusubmit.analytics.submission-events` | durable | Binding `submission.received` + `submission.graded` – riêng của Analytics.Worker |

### 2.2. Build

```powershell
cd E:\UDPT\Bai7\PubSubDemo
dotnet build PubSubDemo.slnx -c Debug

cd E:\UDPT\Bai7\EventDrivenNotificationSystem
dotnet build EventDrivenNotificationSystem.slnx -c Debug
```

Kết quả thật sau khi hoàn thiện: **0 Warning(s), 0 Error(s)** cho cả hai solution (5 project trong `EventDrivenNotificationSystem`, 4 project trong `PubSubDemo`).

### 2.3. Chạy PubSubDemo

Mở 4 cửa sổ PowerShell (mỗi lệnh một cửa sổ), trong thư mục `PubSubDemo`:

```powershell
# Cửa sổ 1 – subscriber order.*
dotnet run --project src/EventSubscriber -- "order.*"
# Cửa sổ 2 – subscriber user.*
dotnet run --project src/EventSubscriber -- "user.*"
# Cửa sổ 3 – subscriber nhận tất cả
dotnet run --project src/EventSubscriber -- "#"
# Cửa sổ 4 – publisher
dotnet run --project src/EventPublisher -- all          # phát 5 sự kiện: 3 order.* + 2 user.*
dotnet run --project src/EventPublisher -- dup          # phát 1 sự kiện HAI LẦN cùng EventId (order.paid)
dotnet run --project src/EventPublisher -- v2           # order.created phiên bản 2.0 (JSON có thêm trường Priority)
dotnet run --project src/EventPublisher -- order.created 2   # phát 2 sự kiện order.created
dotnet run --project src/EventPublisher -- order.created.v2  # routing key 3 từ (dùng cho PT1)
```

- Subscriber in ra `Subscriber dang lang nghe: exchange=demo.events, pattern=...` và `Queue: demo.subscriber...`; mỗi sự kiện nhận được in `Nhan: EVT-0244-xxxxxx [routing key] v1.0 - ...`.
- `EventPublisher` chỉ `BasicPublishAsync` vào exchange `demo.events` (không biết ai nhận, không khai báo hàng đợi của subscriber). Message có `Persistent = true`, `MessageId = EventId`, `Type = routing key`.

### 2.4. Chạy EduSubmit 7.3

Mở 4 cửa sổ PowerShell, trong thư mục `EventDrivenNotificationSystem`:

```powershell
dotnet run --project src/Submission.Api             # cổng 5200 (launchSettings.json)
dotnet run --project src/Notification.Api           # cổng 5300 (launchSettings.json)
dotnet run --project src/Grading.Worker
dotnet run --project src/Submission.RealtimeClient  # chạy sau khi 3 cửa sổ kia đã sẵn sàng
# (tuỳ chọn) BT1:
dotnet run --project src/Analytics.Worker
```

- Có thể truyền cổng bằng biến môi trường `ASPNETCORE_URLS=http://localhost:5200` / `http://localhost:5300` (em dùng cách này khi chạy test tự động); đổi broker bằng `RabbitMq__HostName` (mặc định `localhost` trong `appsettings.json`).
- **Lưu ý khi build:** phải dừng các tiến trình đang chạy (Ctrl+C) trước khi `dotnet build`, nếu không sẽ gặp MSB3027 (không ghi đè được file `.exe` đang mở).

Các endpoint / thành phần chính:

| Method + đường dẫn | Việc làm | Kết quả thật |
|---|---|---|
| `GET /` (Submission.Api :5200) | Giới thiệu dịch vụ + MSSV | `200` – `Submission.Api (Bai 7) [dtc245200244] dang chay.` |
| `POST /api/submissions` (:5200) | Nhận `SubmitAssignmentRequest(AssignmentId, StudentId, AnswerText)` → cấp mã `24401, 24402…` → đẩy job vào `edusubmit.grading.jobs` (persistent) → trả **202 Accepted** kèm `Location` | `202` – `{"submissionId":24401,"status":"Processing","statusUrl":"/api/submissions/24401"}` |
| `GET /api/submissions/{id}` (:5200) | Xem trạng thái bài trong kho bộ nhớ của API | `200` – `{"submissionId":24401,"status":"Processing"}`; id không tồn tại → `404` |
| `GET /` (Notification.Api :5300) | Giới thiệu dịch vụ + MSSV | `200` – `{"service":"Notification.Api","student":"dtc245200244","status":"running"}` |
| `GET /api/submissions/{id}/notifications` (:5300) | Đọc thông báo đã nhận (lưu trong bộ nhớ) | Chưa có sự kiện → `404`; sau ~2s → `200` `{"submissionId":24401,"studentId":"dtc245200244","score":8,"status":"Graded","gradedAt":"..."}` |
| `POST /hubs/submissions/negotiate?negotiateVersion=1` (:5300) | SignalR negotiate | `200` kèm `connectionId`, `connectionToken`, `availableTransports` |
| Hub `/hubs/submissions` | `WatchSubmission(submissionId)` → vào nhóm `submission:{id}`; server gọi `SubmissionGraded` cho đúng nhóm | Client nhận `SignalR: submission 24401 da cham xong, score=8` |

> **Điểm cốt lõi của EduSubmit 7.3:** `Submission.Api` **không biết** `Notification.Api` tồn tại; `Grading.Worker` **không gọi** `Notification.Api` (không HTTP/gRPC). Worker chỉ phát sự kiện `submission.graded` lên topic exchange `edusubmit.submission.events`; ai quan tâm thì tự tạo hàng đợi riêng, bind vào exchange rồi nghe. Vì vậy `GET /api/submissions/24401` trên API **vẫn là `Processing`** – kết quả chấm đi theo con đường sự kiện sang Notification.Api (xem thêm mục 9 – câu hỏi mở rộng).

---

## 3. Giải thích kiến thức

### 3.1. Vì sao gọi là Pub/Sub (không phải hàng đợi công việc như Bài 6)?

- **Bài 6 – work queue:** API đẩy *mệnh lệnh* ("hãy chấm bài này") vào một hàng đợi; nhiều worker **tranh nhau** lấy việc nên mỗi việc chỉ đúng **một** worker làm. Bên gửi biết tên hàng đợi.
- **Bài 7 – pub/sub:** bên phát công bố *sự thật đã xảy ra* ("bài 24401 đã chấm xong") lên **exchange**. Mỗi dịch vụ quan tâm tự tạo **hàng đợi riêng**, bind vào exchange theo routing key; RabbitMQ **sao chép** mỗi sự kiện cho **tất cả** hàng đợi khớp. Bên phát không biết (và không cần biết) có bao nhiêu nơi nhận.
- Nhờ vậy thêm dịch vụ mới (ví dụ `Analytics.Worker` ở BT1) chỉ cần tự bind hàng đợi của nó; **không sửa** `Grading.Worker` hay `Notification.Api`.

### 3.2. Topic exchange và wildcard `*`, `#`

Routing key gồm các **từ** cách nhau bằng dấu chấm (`.`). Trong binding pattern:

| Ký hiệu | Khớp | Ví dụ (`order.created.v2` gồm 3 từ) |
|---|---|---|
| `*` | **đúng một** từ | `order.*` khớp `order.created` (2 từ) nhưng **không** khớp `order.created.v2` (3 từ) |
| `#` | **không hoặc nhiều** từ | `order.#` khớp `order.created`, `order.paid`, `order.created.v2`…; `#` khớp mọi routing key |

- `order.*` khớp `order.created`, `order.paid`, `order.shipped` (mỗi key 2 từ).
- `user.*` khớp `user.registered`, `user.updated`.
- `#` khớp cả 5 sự kiện của `all` (`order.created`, `order.paid`, `order.shipped`, `user.registered`, `user.updated`).
- Exchange loại **topic** chọn hàng đợi theo mẫu của routing key; exchange **không giữ tin** – nếu lúc phát không có hàng đợi nào khớp thì sự kiện bị bỏ (xem PT3) trừ khi có cấu hình alternate exchange.

### 3.3. Luồng hoạt động của EduSubmit 7.3

```text
 (1) POST /api/submissions (REST, 202 Accepted)
 RealtimeClient ───────────────► Submission.Api :5200
                                      │
                                      │ (2) publish GradingJobMessage (JSON, persistent)
                                      ▼
                        hàng đợi "edusubmit.grading.jobs" (durable)
                                      │
                                      │ (3) consumer lấy job (Unacked), chấm 2 giây
                                      ▼
                               Grading.Worker
                                      │
                                      │ (4) PHÁT SỰ KIỆN TRƯỚC khi ack job:
                                      │     BasicPublishAsync(exchange="edusubmit.submission.events",
                                      │                        routingKey="submission.graded")
                                      ▼
                    exchange "edusubmit.submission.events" (topic, durable)
                          │                                 │
       bind "submission.graded"                    bind "submission.received" (+ "submission.graded" ở BT1)
                          ▼                                 ▼
   "edusubmit.notifications.submission-graded"    "edusubmit.analytics.submission-events"
            (durable, riêng Notification.Api)          (durable, riêng Analytics.Worker)
                          │
                          │ (5) Notification.Api nhận event → lưu + ghi notifications.jsonl
                          │     → hubContext.Clients.Group("submission:24401").SendAsync("SubmissionGraded", ...)
                          ▼
                   RealtimeClient (SignalR) ◄── đã WatchSubmission(24401) từ trước
                          │
                          │ (6) ack job sau khi đã phát sự kiện
                          ▼
```

Giải thích từng bước:

1. **Nhận bài & trả 202:** API cấp mã `24401` (bắt đầu từ `0244 × 100 + 1`), tạo job, publish vào `edusubmit.grading.jobs` rồi trả ngay `202 Accepted` (`status: "Processing"`). Client không bị treo chờ chấm.
2. **Chấm bài:** `Grading.Worker` (một trong các consumer trên hàng đợi job) nhận job, tính điểm theo độ dài `answerText`: `< 12` ký tự → 3; `12..39` → 6; `40..79` → 8; `≥ 80` → 10. Với câu trả lời mẫu (độ dài ~80) điểm là **8**.
3. **Phát sự kiện:** Worker tạo `SubmissionGradedEvent(SubmissionId, AssignmentId, StudentId, Score, Status="Graded", GradedAt)` rồi publish vào **exchange** `edusubmit.submission.events` với routing key `submission.graded` (`Persistent = true`).
4. **Thứ tự "phát trước – ack sau":** nếu worker chết giữa chừng sau khi phát nhưng chưa kịp ack job, RabbitMQ giao lại job → chấm lại → phát lại; bên nhận có thể nhận **trùng** nên phải xử lý idempotent (PT4). Ngược lại nếu ack trước rồi mới phát mà chết thì job mất, sự kiện không bao giờ được phát. Chọn "trùng còn chữa được, mất thì không".
5. **Notification.Api nhận sự kiện:** một `BackgroundService` (`RabbitMqGradedEventSubscriber`) khai báo exchange + hàng đợi riêng `edusubmit.notifications.submission-graded` (durable) + bind `submission.graded`, nghe bằng `AsyncEventingBasicConsumer` (`autoAck: false`). Mỗi sự kiện: ghi file `notifications.jsonl`, lưu vào `NotificationStore`, đẩy SignalR tới nhóm `submission:{id}`, rồi mới `BasicAck`.
6. **SignalR theo nhóm:** máy khách đăng ký hàm `connection.On<SubmissionNotification>("SubmissionGraded", ...)` **trước** khi kết nối; sau khi nộp bài gọi `InvokeAsync("WatchSubmission", id)` để vào nhóm `submission:{id}`. Nhờ vậy thông báo bài của ai chỉ gửi cho nhóm của bài đó (không broadcast toàn bộ). Client chờ `Task.WhenAny(notification, Task.Delay(15s))`; quá 15s in `Qua thoi gian cho thong bao SubmissionGraded.` (dùng ở PT3).

### 3.4. Vì sao bắt buộc phải `ack` sau khi xử lý xong & vì sao cần chống trùng?

- `autoAck: false`: message ở trạng thái **Unacked** cho tới khi consumer gọi `BasicAck`. Consumer chết đột ngột → broker trả message về hàng đợi (`Ready`) để consumer khác xử lý tiếp → không mất job/sự kiện.
- Nhưng cơ chế này là **at-least-once**: khi worker chết sau khi phát mà chưa ack, hoặc network lỗi, sự kiện có thể được **giao lại/gửi trùng**. Vì vậy `EventSubscriber` giữ `ConcurrentDictionary<string, byte> processedIds` theo `EventId`:
  - Lần đầu thấy `EventId`: `TryAdd` trả `true` → xử lý, in `Nhan: ...`, ack.
  - Lần sau gặp cùng `EventId`: `TryAdd` trả `false` → in `Bo qua trung lap: ...`, **vẫn ack** để RabbitMQ xóa message, không xử lý nghiệp vụ lần nữa.
- Kho `processedIds` trong bài chỉ nằm trong bộ nhớ (tắt tiến trình là mất) – đủ cho demo; hệ thống thật nên lưu bằng redis/CSDL có khóa duy nhất `EventId`.

### 3.5. So sánh nhanh Bài 6 và Bài 7

| Tiêu chí | Bài 6 (hàng đợi công việc) | Bài 7 (pub/sub sự kiện) |
|---|---|---|
| Ý nghĩa message | Mệnh lệnh: "hãy chấm bài X" | Sự thật đã xảy ra: "bài X đã chấm xong" |
| Đơn vị định tuyến | Exchange mặc định `""` + tên hàng đợi | Topic exchange `edusubmit.submission.events` / `demo.events` + routing key |
| Hàng đợi | Một `edusubmit.grading.jobs` dùng chung | Mỗi dịch vụ một hàng đợi riêng (`...notifications...`, `...analytics...`) |
| Người nhận | Nhiều worker **tranh nhau**, mỗi việc 1 worker | **Mọi** hàng đợi đã bind đều nhận 1 bản sao |
| Bên gửi biết bên nhận? | Biết tên hàng đợi | Không cần biết ai nhận |
| Thêm dịch vụ mới | Phải chung hàng đợi, dễ "ăn mất" việc (BT4 Bài 6) | Tự tạo hàng đợi + bind, không sửa bên phát |
| Thông báo tới máy khách | Client phải poll API | SignalR đẩy thẳng tới nhóm đang theo dõi bài nộp |

### 3.6. Ba câu giải thích (theo số liệu thật của em)

#### Câu 1 — Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?

- **Yêu cầu (request/command)** là mệnh lệnh "hãy làm việc này" (ví dụ job `GradingJobMessage` trong `edusubmit.grading.jobs`): bên gửi biết đích đến, mỗi việc chỉ một worker làm, thường chờ phản hồi. **Sự kiện (event)** là một sự thật đã xảy ra (thì quá khứ: `order.created`, `submission.graded`): bên phát chỉ gửi vào exchange kèm routing key, không biết ai nhận, không chờ phản hồi; mọi ai quan tâm thì tự bind hàng đợi riêng để nhận bản sao.
- `Grading.Worker` **không gọi HTTP/gRPC** tới `Notification.Api`. Khi chấm xong, worker chỉ tạo `SubmissionGradedEvent` và `BasicPublishAsync` lên topic exchange `edusubmit.submission.events` với routing key `submission.graded` rồi ack job. Bằng chứng trong bài: log B4 cho thấy worker in `Da cham submission 24401: score=8. Da phat event submission.graded.` còn Notification.Api tự log `Nhan event submission.graded: submission 24401 score=8 -> da gui SignalR nhom submission:24401`; ảnh B5 tab Connections chỉ có 2 kết nối của `Grading.Worker-dtc245200244` và `Notification.Api-dtc245200244` tới RabbitMQ, không có kết nối trực tiếp worker → Notification.Api. Nhờ tách rời này, khi thêm `Analytics.Worker` (BT1) em không phải sửa dòng nào ở worker hay Notification.Api; Analytics tự tạo hàng đợi và bind.
- Luồng thật của em (B4): `16:08:33` máy khách `POST /api/submissions` nhận `202` với `submissionId 24401`; `16:08:35` worker chấm xong, phát sự kiện; Notification.Api nhận, lưu, đẩy SignalR tới nhóm `submission:24401`; `16:08:35` máy khách in `SignalR: submission 24401 da cham xong, score=8` – khoảng **2 giây**, không có vòng poll nào. `GET :5200/api/submissions/24401` vẫn trả `Processing` (API không biết kết quả), còn `GET :5300/api/submissions/24401/notifications` trả `Graded`, `score=8`.
- Ưu điểm "tách thời gian": ở PT2a khi Notification.Api tắt, worker vẫn chấm xong 2 bài và phát 2 sự kiện; hàng đợi durable của Notification.Api giữ chúng (`Ready 2, Consumers 0`), khi bật lại (PT2b) nhận đủ 2 sự kiện (`Ready 0, Consumers 1`). Nếu worker gọi HTTP trực tiếp thì lúc Notification.Api tắt, lời gọi sẽ lỗi (hoặc worker phải tự retry) và hai dịch vụ bị ràng buộc cứng vào nhau.

#### Câu 2 — Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.

- **Bài 6 – hàng đợi công việc:** nhiều worker cùng nghe một hàng đợi `edusubmit.grading.jobs` → **competing consumers**: RabbitMQ giao mỗi job cho **đúng một** worker rảnh, mục đích là chia việc (như W1/W2/W3 ở Bài 6). Bên gửi phải biết tên hàng đợi đích.
- **Bài 7 – pub/sub:** mỗi subscriber tạo **hàng đợi riêng** rồi bind vào exchange theo mẫu (`demo.subscriber.order.star` → `order.*`, `demo.subscriber.user.star` → `user.*`, `demo.subscriber.hash` → `#`). Exchange **sao chép** mỗi sự kiện tới **mọi** hàng đợi khớp → mỗi subscriber nhận một bản sao, không tranh nhau. Thêm dịch vụ mới chỉ cần tự tạo hàng đợi + bind, không sửa bên phát (BT1: `Analytics.Worker` có hàng đợi riêng `edusubmit.analytics.submission-events` bind `submission.received` + `submission.graded`).
- **B2:** 3 subscriber chạy `order.*`, `user.*`, `#` với 3 hàng đợi riêng (B3 hiển thị đúng 3 binding); publisher phát 5 sự kiện một lần: `order.*` nhận **3** (`order.created`, `order.paid`, `order.shipped`), `user.*` nhận **2** (`user.registered`, `user.updated`), `#` nhận đủ **5**. Nếu dùng chung một hàng đợi thì cùng 5 sự kiện đó sẽ bị chia nhau giữa 3 cửa sổ (mỗi sự kiện chỉ 1 nơi nhận), giống Bài 6.
- **PT1:** phát routing key 3 từ `order.created.v2` (`EVT-0244-52affd`): `order.#` nhận đúng sự kiện này, `order.*` không nhận dòng nào vì `*` khớp đúng một từ còn `#` khớp không/nhiều từ. Mỗi subscriber vẫn nhận theo binding riêng của nó.
- Về cơ chế của RabbitMQ: nếu hai cửa sổ cố dùng cùng tên hàng đợi `exclusive: true` thì cửa sổ sau sẽ bị lỗi `RESOURCE_LOCKED`; còn nếu bỏ `exclusive` và dùng chung tên thì quay lại kiểu chia nhau như Bài 6. Tên hàng đợi chính là "danh tính" của subscriber: khác hàng đợi → nhận bản sao, cùng hàng đợi → chia nhau.

#### Câu 3 — Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.

- **Phát trước, ack sau:** trong `Grading.Worker`, sau khi chấm xong 2 giây, worker `BasicPublishAsync` sự kiện `submission.graded` **rồi mới** `BasicAckAsync` job. Nếu worker/tiến trình sập giữa chừng (sau khi phát, chưa ack), RabbitMQ thấy job chưa được ack sẽ giao lại cho worker khác → chấm lại → phát lại sự kiện → **có thể trùng nhưng không mất kết quả**. Nếu làm ngược lại (ack trước rồi mới phát) mà sập ở giữa thì job đã bị xoá khỏi hàng đợi còn sự kiện chưa được phát → "chấm xong mà không ai biết". Em chọn "có thể trùng" (xử lý được ở bên nhận) thay vì "có thể mất". (Xem giải thích ở mục 3.3 bước 4.)
- **"Ít nhất một lần" (at-least-once):** RabbitMQ có thể giao cùng một sự kiện hơn một lần (ack thất lạc, worker chết sau khi phát, mạng chập chờn, broker khởi động lại). Vì vậy subscriber phải **idempotent**: nhớ `EventId` đã xử lý; khi gặp lại cùng `EventId` thì **bỏ qua xử lý nghiệp vụ nhưng vẫn ack** để broker xoá message, không giao lại mãi.
- **PT4a:** event `EVT-0244-57daf5` được publisher phát 2 lần cùng EventId; subscriber còn khối `if (!processedIds.TryAdd(evt.EventId, 0))` in `Nhan: EVT-0244-57daf5 ... (lan 1)` **một lần**, lần sau in `Bo qua trung lap: EVT-0244-57daf5` và vẫn ack.
- **PT4b:** comment khối `if` đó, build lại và chạy lại `-- dup`: cùng EventId `EVT-0244-32b007` được in `Nhan:` **hai lần** (`lan 1` và `lan 2 - TRUNG`) → xử lý nghiệp vụ lặp 2 lần. Trong hệ thống thật, nếu sự kiện là "đã thanh toán/đã trừ kho/đã gửi thông báo" thì hậu quả là trừ tiền 2 lần, gửi thông báo trùng, trừ tồn kho 2 lần… Vì vậy khóa chống trùng là bắt buộc; `ConcurrentDictionary` chỉ nằm trong bộ nhớ (mất khi tắt tiến trình) nên hệ thống thật cần lưu `EventId` đã xử lý vào CSDL có khóa duy nhất hoặc Redis có TTL.
- **Liên hệ với Notification.Api của em:** `Notification.Api` lưu thông báo theo `SubmissionId` trong `ConcurrentDictionary` (ghi đè cùng key) nên dữ liệu đọc ra không bị nhân đôi nếu nhận trùng; tuy nhiên mỗi lần nhận event nó vẫn ghi thêm một dòng `notifications.jsonl` và đẩy SignalR. Nếu muốn idempotent hoàn toàn khi bị giao trùng, nên thêm tập `EventId`/khóa `(SubmissionId, GradedAt)` đã xử lý (lưu bền) để bỏ qua trước khi ghi file/đẩy SignalR – em ghi chú đây là hướng cải thiện thêm.

---

## 4. Kết quả chạy thật – PubSubDemo

### 4.1. Ba subscriber `order.*`, `user.*`, `#` + publisher `all` (ảnh B2, B3)

- `EventPublisher all` phát 5 sự kiện `EVT-0244-xxxxxx` (3 key `order.*` + 2 key `user.*`), in `Xong. Publisher khong biet ai da nhan - do la viec cua exchange.`
- Kết quả đếm thật (log `logs/b2_pub.log`, `logs/b2_sub_order_star.log`, `logs/b2_sub_user_star.log`, `logs/b2_sub_hash.log`):

| Subscriber | Hàng đợi | Sự kiện nhận được | Số lượng |
|---|---|---|---:|
| `order.*` | `demo.subscriber.order.star` | `EVT-0244-7db043` [order.created], `EVT-0244-8a8fe6` [order.paid], `EVT-0244-f95ec4` [order.shipped] | **3** |
| `user.*` | `demo.subscriber.user.star` | `EVT-0244-0e7c55` [user.registered], `EVT-0244-95691e` [user.updated] | **2** |
| `#` | `demo.subscriber.hash` | cả 5 sự kiện trên | **5** |

- Ảnh **B2** (`anh/B2.png`): 4 cửa sổ publisher + `order.*` (3 dòng `Nhan:`) + `user.*` (2 dòng) + `#` (5 dòng), tất cả mang `[dtc245200244]` và `EVT-0244-…`.
- Ảnh **B3** (`anh/B3.png`): trang quản trị → Exchanges → `demo.events` → mở khối **Bindings**, thấy đúng 3 binding thật:

| Queue (To) | Routing key |
|---|---|
| `demo.subscriber.hash` | `#` |
| `demo.subscriber.order.star` | `order.*` |
| `demo.subscriber.user.star` | `user.*` |

- Góc phải trên của ảnh B3 hiện `rabbit@rmq-dtc245200244`, `RabbitMQ 3.13.7`, `Erlang 26.2.5.11`; exchange `demo.events` có `Type: topic`, `Features: durable: true`.

### 4.2. Các chế độ khác của EventPublisher (log `logs/test-pubsub.txt`)

| Kịch bản | Kết quả thật |
|---|---|
| `dup` – phát 1 sự kiện hai lần cùng EventId | Publisher in 2 dòng `Da phat EVT-0244-9aeba8 key=order.paid (158 byte)` rồi `(166 byte)`; Subscriber `order.*` in `Nhan: EVT-0244-9aeba8 [order.paid] v1.0 - Thanh toan don hang (lan 1)` rồi `Bo qua trung lap: EVT-0244-9aeba8` → **chỉ xử lý 1 lần** |
| `v2` – `order.created` phiên bản 2.0 (JSON có thêm trường `Priority`) | Subscriber đọc bằng `DemoEvent` (record không có `Priority`) vẫn đọc được bình thường, in `Nhan: EVT-0244-22b962 [order.created] v2.0 - Don hang moi (phien ban 2.0, co Priority)` – trường lạ bị `System.Text.Json` bỏ qua → **tương thích tiến** |
| `order.created 2` | Publisher phát 2 sự kiện khác EventId (`EVT-0244-9a4fe7`, `EVT-0244-bd8f63`); subscriber nhận đủ 2 (kèm chạm giả lập 500ms giữa các lần ack) |
| `order.created.v2` | Xem PT1 (mục 6) |
| Dừng subscriber | Các hàng đợi `demo.subscriber.*` (exclusive, autoDelete, không durable) biến mất khỏi tab Queues – tự dọn khi subscriber tắt |

Ảnh **PT4a/PT4b** là minh chứng trực quan cho `dup` khi có / không có khối chống trùng.

---

## 5. Kết quả chạy thật – EduSubmit 7.3

### 5.1. Chạy đủ 4 cửa sổ (ảnh B4) + Connections (ảnh B5)

Log thật của lần chụp B4 (`logs/b4_worker.log`, `logs/b4_noti.log`, `logs/b4_client.log`):

```text
--- Cửa sổ máy khách (Submission.RealtimeClient) ---
[dtc245200244] Da ket noi SignalR: http://localhost:5300/hubs/submissions
[dtc245200244] [16:08:33] Da nop submission 24401, status=Processing
[dtc245200244] Dang theo doi submission:24401, cho toi da 15 giay...
[dtc245200244] [16:08:35] SignalR: submission 24401 da cham xong, score=8

--- Cửa sổ Grading.Worker ---
[dtc245200244] Grading.Worker dang nghe job va se phat event submission.graded.
[dtc245200244] Nhan Ctrl+C de dung worker.
[dtc245200244] [16:08:35] Da cham submission 24401: score=8. Da phat event submission.graded.

--- Cửa sổ Notification.Api ---
[dtc245200244] Notification.Api dang nghe event submission.graded
[dtc245200244] Ket noi QgnUIZtsKRHEsUKYW-rrDg theo doi submission:24401
[dtc245200244] Nhan event submission.graded: submission 24401 score=8 -> da gui SignalR nhom submission:24401
```

- Máy khách nhận SignalR **khoảng 2 giây** sau khi nộp (`16:08:33` → `16:08:35`), đúng mã bài `24401` = `0244 × 100 + 1`.
- Ảnh **B4** (`anh/B4.png`): 4 cửa sổ Submission.Api, Notification.Api, Grading.Worker, máy khách in `SignalR: submission 24401 da cham xong, score=8`; thanh tiêu đề cửa sổ có `[dtc245200244]`.
- Ảnh **B5** (`anh/B5.png`): tab Connections của RabbitMQ Management hiện `All connections (2)`: **`Notification.Api-dtc245200244`** và **`Grading.Worker-dtc245200244`** (cùng `guest`, trạng thái `running`, giao thức AMQP 0-9-1); góc phải trên `rabbit@rmq-dtc245200244`. `Submission.Api` mở kết nối ngắn mỗi lần publish rồi đóng ngay nên thường không xuất hiện trong ảnh – đúng như hướng dẫn.

### 5.2. Khi chưa bật Notification.Api / Analytics.Worker (log `logs/test-edu-khong-subscriber.txt`)

| Bước | Kết quả thật |
|---|---|
| Bật chỉ `Submission.Api`, `GET /` | `200` – `Submission.Api (Bai 7) [dtc245200244] dang chay.` |
| `POST /api/submissions` (chưa có worker) | `202` – `{"submissionId":24401,"status":"Processing","statusUrl":"/api/submissions/24401"}` |
| Sau ~6s, xem hàng đợi | `edusubmit.grading.jobs`: **Ready 1, Unacked 0, Consumers 0** (job nằm chờ an toàn) |
| Exchange `edusubmit.submission.events` | tồn tại (do worker/API khai báo), **chưa có binding nào** (`[]`) |
| Bật `Grading.Worker`, chờ chấm | Worker in `[16:43:35] Da cham submission 24401: score=8. Da phat event submission.graded.`; job được ack (`Ready 0, Unacked 0, Consumers 1`) |
| `GET /api/submissions/24401` sau khi chấm | Vẫn `200` – `{"submissionId":24401,"status":"Processing"}` (API không biết kết quả) |
| Binding của exchange | Vẫn `[]` → sự kiện `submission.graded` vừa phát **không có hàng đợi nào nhận** (bị bỏ) |

### 5.3. Các ca trong `requests.http` (ca 1–8 + ca 9 negotiate; ảnh B6)

Ảnh **B6** (`anh/B6.png`): VS Code thật, bên trái `requests.http` (con trỏ ở request 5 – dòng 23), bên phải tab `Response(6ms)` với `HTTP/1.1 200 OK`, `Server: Kestrel`, JSON `"submissionId": 24401`, `"studentId": "dtc245200244"`, `"score": 8`, `"status": "Graded"`. Request được gửi thật bằng REST Client (menu chuột phải → Send Request).

| Ca | Request | Kết quả thật (log `logs/test-edu.txt` + B6) |
|---:|---|---|
| 1 | `GET {{api}}/` | `200` – `Submission.Api (Bai 7) [dtc245200244] dang chay.` |
| 2 | `GET {{noti}}/` | `200` – `{"service":"Notification.Api","student":"dtc245200244","status":"running"}` |
| 3 | `POST {{api}}/api/submissions` (bài mẫu, studentId `dtc245200244`) | `202` – `{"submissionId":24401,"status":"Processing","statusUrl":"/api/submissions/24401"}` |
| 4 | `GET {{api}}/api/submissions/24401` (ngay sau ca 3) | `200` – `{"submissionId":24401,"status":"Processing"}` – đúng ý "API không nhận lại kết quả chấm" |
| 5 | `GET {{noti}}/api/submissions/24401/notifications` (sau ~2 giây) | `200` – `{"submissionId":24401,"studentId":"dtc245200244","score":8,"status":"Graded","gradedAt":"..."}` (xem thêm ảnh B6) |
| 6 | `GET {{noti}}/api/submissions/99999/notifications` | `404 Not Found` |
| 7 | `GET {{api}}/api/submissions/99999` | `404 Not Found` |
| 8 | `POST {{api}}/api/submissions` với JSON hỏng `{ "assignmentId": 1, "studentId": ` | `400 Bad Request` (ASP.NET Core từ chối đọc JSON; môi trường Development trả kèm chi tiết `BadHttpRequestException`/`JsonException`) |
| 9 | `POST {{noti}}/hubs/submissions/negotiate?negotiateVersion=1` | `200` – `{"negotiateVersion":1,"connectionId":"...","connectionToken":"...","availableTransports":[{"transport":"WebSockets",...}]}` |

- Trước khi Notification.Api nhận sự kiện, ca 5 trả `404`; sau khoảng 2 giây (worker chấm xong) ca 5 trả `200` `Graded` – đúng kịch bản "404 → 200" trong hướng dẫn.
- Lần chạy `test-edu.txt`: ca 3 cấp `24401`, máy khách ở cuối test nộp thêm bài `24402` và nhận SignalR `submission 24402 da cham xong, score=8`; Analytics.Worker đếm đủ 2 bài received + 2 bài graded (xem mục 7).

### 5.4. Kết nối SignalR và trạng thái hàng đợi

- `GET /api/submissions/24401/notifications` ban đầu `404` → sau ~2s `200` `Graded` (cùng lúc log Notification.Api `Nhan event submission.graded: submission 24401 score=8 -> da gui SignalR nhom submission:24401`).
- `POST /hubs/submissions/negotiate?negotiateVersion=1` → `200` (dịch vụ SignalR sẵn sàng).
- Sau khi chạy xong, ba hàng đợi bền `edusubmit.grading.jobs`, `edusubmit.notifications.submission-graded`, `edusubmit.analytics.submission-events` đều `Ready 0, Unacked 0, Consumers 1` (worker, Notification.Api, Analytics.Worker đang nghe).

---

## 6. Phần 4 – Phá thử PT1 → PT4 (dự đoán → kết quả thật → giải thích)

> Mỗi ca em ghi **dự đoán trước khi chạy**, sau đó chạy thật và ghi lại kết quả. Mã sự kiện / thời gian trong từng lần chạy là ngẫu nhiên nên có thể khác giữa các lần; log gốc nằm trong `logs/`.

### PT1 – `order.*` vs `order.#` với routing key `order.created.v2`

**Dự đoán trước khi chạy:** chỉ subscriber **`order.#`** nhận được sự kiện; `order.*` **không** nhận vì `order.created.v2` có 3 từ, `*` chỉ thay đúng 1 từ nên mẫu `order.*` (2 từ) không khớp.

**Thao tác:** chạy `EventSubscriber -- "order.*"`, `EventSubscriber -- "order.#"`, rồi `EventPublisher -- order.created.v2` (không chạy `user.*`/`#`).

**Kết quả thật (ảnh [`anh/PT1.png`](anh/PT1.png), log `logs/pt1_pub.log`, `logs/pt1_order_star.log`, `logs/pt1_order_hash.log`):**

- Publisher: `[16:12:06] Da phat EVT-0244-52affd key=order.created.v2 (164 byte)`.
- `order.#` (`demo.subscriber.order.hash`): `[16:12:06] Nhan: EVT-0244-52affd [order.created.v2] v1.0 - Su kien order.created.v2 #1` → **có nhận**.
- `order.*` (`demo.subscriber.order.star`): chỉ có 3 dòng khởi động (pattern, queue, `Nhan Ctrl+C de dung.`), **không có dòng `Nhan:` nào** → **không nhận**.

**Giải thích:** routing key `order.created.v2` gồm ba từ `order` – `created` – `v2`. Pattern `order.*` khớp tối đa 2 từ nên trượt; pattern `order.#` có `#` thay cho "không hoặc nhiều từ" nên khớp cả 3 từ. RabbitMQ chỉ sao chép sự kiện vào hàng đợi có binding khớp; hàng đợi `order.star` không khớp nên không được giao gì.

### PT2 – Tắt Notification.Api, gửi ca 3 hai lần, rồi bật lại Notification.Api

**Dự đoán trước khi chạy:**

- Lúc Notification.Api tắt: worker vẫn chấm xong 2 bài và phát 2 sự kiện `submission.graded` **không báo lỗi**; vì hàng đợi riêng của Notification.Api là **durable** và đã được bind từ trước, 2 sự kiện nằm chờ trong hàng đợi: **Ready = 2, Unacked = 0, Consumers = 0**.
- Khi bật lại Notification.Api: nó nhận đủ 2 sự kiện đang chờ → **Ready = 0, Consumers = 1**, log 2 dòng `Nhan event submission.graded`.
- Nếu trước đó **chưa ai từng khai báo/bind** hàng đợi thông báo (như P4-3 – phát khi chưa có hàng đợi), sự kiện sẽ **mất** vì exchange không lưu tin. Ở đây khác: hàng đợi durable đã tồn tại và đã bind nên giữ được sự kiện khi người nhận vắng mặt.

**Thao tác:** chắc chắn hàng đợi thông báo đã tồn tại (từ lần chạy trước hoặc bật Notification.Api một lần rồi tắt); lúc này Notification.Api đang tắt; gửi `POST /api/submissions` (nội dung ca 3, `studentId: dtc245200244`) **hai lần** bằng `curl`; xem trang chi tiết hàng đợi `edusubmit.notifications.submission-graded` (PT2a); sau đó bật lại Notification.Api (PT2b).

**Kết quả thật (ảnh [`anh/PT2a.png`](anh/PT2a.png), [`anh/PT2b.png`](anh/PT2b.png); log `logs/pt2_worker.log`, `logs/pt2_noti.log`, `logs/pt2_curl.feed.txt`):**

- Hai lần POST đều trả `HTTP/1.1 202 Accepted`: `{"submissionId":24401,"status":"Processing",...}` và `{"submissionId":24402,"status":"Processing",...}`.
- Worker (chạy suốt, không lỗi): `[16:41:00] Da cham submission 24401: score=8. Da phat event submission.graded.` và `[16:41:02] Da cham submission 24402: score=8. Da phat event submission.graded.`
- **PT2a** – trang chi tiết hàng đợi `edusubmit.notifications.submission-graded` (tab Queues and Streams): **Ready 2, Unacked 0, Total 2; Consumers 0**; bảng Messages: Total 2, Ready 2, Unacked 0; hàng đợi `running`, `durable: true`. Ảnh cũng có cửa sổ worker (đã chấm 2 bài) và log `curl` 2 lần POST.
- **PT2b** – sau khi bật lại Notification.Api: hàng đợi **Ready 0, Unacked 0, Total 0; Consumers 1** (Consumer capacity 100%); Notification.Api log:

  ```text
  [dtc245200244] Notification.Api dang nghe event submission.graded
  [dtc245200244] Nhan event submission.graded: submission 24401 score=8 -> da gui SignalR nhom submission:24401
  [dtc245200244] Nhan event submission.graded: submission 24402 score=8 -> da gui SignalR nhom submission:24402
  ```

**Giải thích:** `Notification.Api` khi chạy lần đầu đã khai báo hàng đợi **durable** `edusubmit.notifications.submission-graded` và bind `submission.graded`; hàng đợi và binding còn nguyên trên broker khi tiến trình tắt. Worker phát sự kiện vào topic exchange → exchange thấy binding khớp → đẩy vào hàng đợi (dù không có consumer) → RabbitMQ giữ 2 message (`Ready = 2`, `Consumers = 0`). Khi Notification.Api bật lại, consumer lấy 2 message, xử lý, ack → `Ready = 0`, `Consumers = 1`. Khác với trường hợp **chưa từng có hàng đợi nào bind** (P4-3 của PubSubDemo / PT3): topic exchange không lưu message nên sự kiện bị bỏ ngay lúc phát. Muốn "gửi trước, nghe sau" luôn an toàn thì bên nhận phải khai báo trước hàng đợi durable + binding (hoặc dùng alternate exchange / stream).

### PT3 – Sửa routing key thành `"submission.grade"` (thiếu chữ `d`)

**Dự đoán trước khi chạy:**

- Worker vẫn chấm xong bài và vẫn in `Da cham submission 24401: score=8. Da phat event submission.graded.` – **không có lỗi/exception** ở worker vì publish thành công vào exchange.
- Notification.Api **không nhận được** sự kiện (không có dòng `Nhan event submission.graded`).
- Máy khách chờ hết **15 giây** rồi in `Qua thoi gian cho thong bao SubmissionGraded.` (không nhận được SignalR).

**Thao tác:** sửa tạm trong `Grading.Worker/Program.cs`: `routingKey: MessagingNames.SubmissionGradedRoutingKey` → `routingKey: "submission.grade"`; build lại worker; chạy lại worker + chạy máy khách; chụp ảnh; sau đó **trả lại code cũ** và build lại (đã làm, build 0 lỗi).

**Kết quả thật (ảnh [`anh/PT3.png`](anh/PT3.png); log `logs/pt3_worker.log`, `logs/pt3_client.log`, `logs/pt3_noti.log`):**

- Ảnh PT3: VS Code hiện dòng đã sửa `routingKey: "submission.grade",` (dòng 93, trong `PublishGradedEventAsync`); cửa sổ `Grading.Worker` in `[16:24:15] Da cham submission 24401: score=8. Da phat event submission.graded.`; cửa sổ máy khách in:

  ```text
  [dtc245200244] Da ket noi SignalR: http://localhost:5300/hubs/submissions
  [dtc245200244] [16:24:13] Da nop submission 24401, status=Processing
  [dtc245200244] Dang theo doi submission:24401, cho toi da 15 giay...
  [dtc245200244] Qua thoi gian cho thong bao SubmissionGraded.
  ```

- Notification.Api lúc đó chỉ log `Notification.Api dang nghe event submission.graded` và dòng `Ket noi ... theo doi submission:24401` (client vào nhóm), **không** có dòng `Nhan event submission.graded` nào. Không có exception ở worker hay Notification.Api.

**Giải thích:** Hàng đợi thông báo bind với routing key `submission.graded`. Sự kiện lúc này mang routing key `submission.grade` (thiếu chữ `d`) nên không khớp binding nào → topic exchange loại sự kiện (unroutable). Vì worker publish với `mandatory: false` và không có `ReturnListener`, broker **không báo lỗi** cho publisher – worker vẫn tưởng đã phát xong. Lỗi thuộc loại "routing key lệch giữa bên phát và bên nhận", không phải lỗi kết nối/exception; máy khách chờ đủ 15s rồi timeout. Đây cũng là lý do nên thống nhất hằng số routing key trong `MessagingNames` dùng chung cho cả bên phát và bên bind, và nên bật `mandatory: true` + `BasicReturn` (hoặc alternate exchange) nếu muốn phát hiện sự kiện không có người nhận.

### PT4 – Chống trùng bằng `processedIds` (`-- dup`), rồi comment khối `if`

**Dự đoán trước khi chạy:**

- **PT4a (có khối chống trùng):** publisher phát cùng một `EventId` hai lần, subscriber chỉ in `Nhan:` **một lần**, lần sau in `Bo qua trung lap: <EventId>` (nhưng vẫn ack).
- **PT4b (comment khối `if (!processedIds.TryAdd(...)) { ... }`):** subscriber in `Nhan:` **hai lần** cho cùng một `EventId` (`lan 1` và `lan 2 - TRUNG`), tức là xử lý nghiệp vụ lặp 2 lần. Trong hệ thống thật, nếu sự kiện là "đã thanh toán/đã trừ kho/đã gửi mail" thì hậu quả là trừ tiền 2 lần, gửi thông báo trùng, trừ tồn kho 2 lần… nên bắt buộc phải idempotent.

**Thao tác:** chạy `EventSubscriber -- "order.*"` + `EventPublisher -- dup` → chụp PT4a; dừng subscriber, comment 6 dòng khối `if (!processedIds.TryAdd(evt.EventId, 0)) { … }` (dòng 70–75), build lại `EventSubscriber`, chạy lại subscriber + `EventPublisher -- dup` → chụp PT4b; sau đó **bỏ comment, trả lại code cũ và build lại** (build 0 lỗi).

**Kết quả thật (ảnh [`anh/PT4a.png`](anh/PT4a.png), [`anh/PT4b.png`](anh/PT4b.png); log `logs/pt4a_pub.log`, `logs/pt4a_sub.log`, `logs/pt4b_pub.log`, `logs/pt4b_sub.log`):**

- **PT4a:**
  - Publisher: `[16:33:55] Da phat EVT-0244-57daf5 key=order.paid (157 byte)` và `[16:33:55] Da phat EVT-0244-57daf5 key=order.paid (166 byte)`.
  - Subscriber: `[16:33:55] Nhan: EVT-0244-57daf5 [order.paid] v1.0 - Thanh toan don hang (lan 1)`; `[16:33:56] Bo qua trung lap: EVT-0244-57daf5` → chỉ **1 lần** `Nhan:`.
  - Ảnh PT4a (VS Code) hiện khối `if (!processedIds.TryAdd(evt.EventId, 0))` đang hoạt động (không bị comment).
- **PT4b:**
  - Publisher: cùng EventId `EVT-0244-32b007` phát 2 lần (`(158 byte)` và `(166 byte)`).
  - Subscriber: `[16:34:26] Nhan: EVT-0244-32b007 [order.paid] v1.0 - Thanh toan don hang (lan 1)` và `[16:34:27] Nhan: EVT-0244-32b007 [order.paid] v1.0 - Thanh toan don hang (lan 2 - TRUNG)` → **2 lần** `Nhan:` cho cùng EventId.
  - Ảnh PT4b hiện khối `if (!processedIds.TryAdd(...)) { ... }` đã bị comment (`// ...`) và log subscriber in 2 lần nhận trùng.

**Giải thích:** RabbitMQ chỉ đảm bảo **at-least-once**: khi worker phát lại (do chưa kịp ack job) hoặc khi publisher cố tình gửi trùng, subscriber có thể nhận cùng một sự kiện hai lần. PT4a dùng "khóa idempotent" theo `EventId` (`ConcurrentDictionary.TryAdd`): lần đầu thêm được → xử lý; lần sau đã tồn tại → bỏ qua nhưng vẫn ack để message không bị giao lại mãi. PT4b cho thấy khi bỏ khóa này, cùng một sự kiện bị xử lý nghiệp vụ 2 lần → hậu quả trong thực tế như "đã thanh toán" bị trừ tiền 2 lần, "đã chấm điểm" bị gửi thông báo 2 lần… Vì vậy mỗi consumer nghiệp vụ cần xử lý idempotent (khóa theo `EventId` lưu bền như CSDL/Redis), không chỉ dựa vào việc RabbitMQ giao đúng một lần.

### Bảng tổng hợp phá thử

| # | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích ngắn (lời của em) | Ảnh |
|---|---|---|---|---|---|
| PT1 | Bật `order.*` + `order.#`, phát `order.created.v2` | Chỉ `order.#` nhận; `order.*` không nhận | `order.#` nhận `EVT-0244-52affd [order.created.v2]`; `order.*` không có dòng `Nhan:` | `*` = đúng 1 từ, `#` = 0 hoặc nhiều từ; key có 3 từ nên `order.*` (2 từ) trượt | ![PT1](anh/PT1.png) |
| PT2 | Tắt Notification.Api, POST ca 3 hai lần, xem Queues, bật lại Notification.Api | Tắt: worker chấm xong, queue giữ 2 tin Ready=2, Consumers=0. Bật lại: Ready=0, Consumers=1, xử lý 2 event | Tắt: Ready 2, Unacked 0, Total 2, Consumers 0; worker chấm 24401, 24402. Bật lại: Ready 0, Consumers 1; Notification log 2 dòng `Nhan event submission.graded` | Hàng đợi durable đã bind giữ sự kiện khi consumer vắng; so với lúc chưa có hàng đợi bind thì exchange bỏ luôn sự kiện (không lưu) | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Sửa routing key worker thành `"submission.grade"`, chạy lại worker + client | Worker vẫn in `Da cham… Da phat event submission.graded.` không lỗi; Notification không nhận; client quá 15s báo `Qua thoi gian cho thong bao SubmissionGraded.` | Đúng như dự đoán: worker `[16:24:15] Da cham submission 24401: score=8. Da phat event submission.graded.`; Notification không có `Nhan event`; client in `Qua thoi gian cho thong bao SubmissionGraded.` | Routing key lệch binding (`submission.grade` ≠ `submission.graded`) nên không hàng đợi nào khớp; publish `mandatory:false` không báo lỗi → mất sự kiện âm thầm | ![PT3](anh/PT3.png) |
| PT4a | `order.*` + `EventPublisher -- dup` (còn khối `if`) | In `Nhan` 1 lần, lần 2 `Bo qua trung lap` | `Nhan: EVT-0244-57daf5` 1 lần rồi `Bo qua trung lap: EVT-0244-57daf5` | `TryAdd` theo EventId chặn xử lý trùng, vẫn ack để xóa message | ![PT4a](anh/PT4a.png) |
| PT4b | Comment khối `if (!processedIds.TryAdd(...)) { … }`, chạy lại `-- dup` | In `Nhan` 2 lần cho cùng EventId | `Nhan: EVT-0244-32b007 … (lan 1)` và `(lan 2 - TRUNG)` | Không còn khóa idempotent → xử lý nghiệp vụ 2 lần; thực tế hậu quả nặng (trừ tiền/gửi mail/trừ kho trùng) | ![PT4b](anh/PT4b.png) |

---

## 7. BT1 (cộng điểm) – `Analytics.Worker` đếm bài đã nhận / đã chấm (ảnh B7)

**Cách làm (không sửa `Grading.Worker`, không sửa `Notification.Api`):**

1. `EduSubmit.Contracts/Messages.cs` thêm:
   - `SubmissionReceivedRoutingKey = "submission.received"`
   - `AnalyticsQueue = "edusubmit.analytics.submission-events"`
   - record `SubmissionReceivedEvent(int SubmissionId, int AssignmentId, string StudentId, DateTimeOffset ReceivedAt)`.
2. `Submission.Api`: sau khi đẩy job vào `edusubmit.grading.jobs`, khai báo topic exchange `edusubmit.submission.events` (idempotent) và phát thêm `SubmissionReceivedEvent` với routing key `submission.received`, `Persistent = true`, `Type = nameof(SubmissionReceivedEvent)`.
3. Project `Analytics.Worker`:
   - `ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"`.
   - Khai báo cùng exchange, hàng đợi **riêng** `edusubmit.analytics.submission-events` (durable).
   - Bind **hai lần**: `submission.received` và `submission.graded`.
   - Trong `ReceivedAsync`: in routing key + body JSON, tăng `receivedCount` hoặc `gradedCount` theo `eventArgs.RoutingKey`, in `Thong ke: da nhan X bai, da cham Y bai`, rồi `BasicAck`.

**Kết quả thật (ảnh [`anh/B7.png`](anh/B7.png), log `logs/b7_analytics.log`):**

```text
[dtc245200244] Analytics.Worker dang nghe submission.received + submission.graded
[dtc245200244] Nhan Ctrl+C de dung.
[dtc245200244] [16:11:12] submission.received  {"SubmissionId":24401,"AssignmentId":1,"StudentId":"dtc245200244","ReceivedAt":"2026-12-24T09:11:12.2184261+00:00"}
[dtc245200244]     Thong ke: da nhan 1 bai, da cham 0 bai
[dtc245200244] [16:11:14] submission.graded    {"SubmissionId":24401,"AssignmentId":1,"StudentId":"dtc245200244","Score":8,"Status":"Graded","GradedAt":"2026-12-24T09:11:14.2739215+00:00"}
[dtc245200244]     Thong ke: da nhan 1 bai, da cham 1 bai
```

- Ảnh **B7** (`anh/B7.png`): cửa sổ Analytics.Worker hiện sự kiện `submission.received` → `Thong ke: da nhan 1 bai, da cham 0 bai`, rồi `submission.graded` (có `Score: 8`, `Status: Graded`) → `Thong ke: da nhan 1 bai, da cham 1 bai`; bên dưới là Grading.Worker `[16:11:14] Da cham submission 24401: score=8. Da phat event submission.graded.`. Mã bài `24401` theo MSSV `dtc245200244`.
- Trong lần test tự động `logs/test-edu.txt` (2 bài `24401`, `24402`), Analytics.Worker đếm được `da nhan 2 bai, da cham 2 bai` – cả hai routing key đều hoạt động.

---

## 8. BT3 – Ghi nhật ký `notifications.jsonl` và câu hỏi `requeue`

Trong `Notification.Api`, sau khi nhận `SubmissionGradedEvent`, trước khi lưu/đẩy SignalR, chương trình ghi **một dòng JSON (JSON Lines)** vào `notifications.jsonl` (đường dẫn theo `ContentRootPath` của project `src/Notification.Api`). File thật sau các lần chạy:

```json
{"receivedAt":"2026-12-24T09:36:47.4746167+00:00","SubmissionId":24401,"StudentId":"dtc245200244","Score":8,"Status":"Graded","GradedAt":"2026-12-24T09:36:47.4421123+00:00"}
{"receivedAt":"2026-12-24T09:36:55.0115378+00:00","SubmissionId":24402,"StudentId":"dtc245200244","Score":8,"Status":"Graded","GradedAt":"2026-12-24T09:36:55.0099425+00:00"}
{"receivedAt":"2026-12-24T09:41:22.6825754+00:00","SubmissionId":24401,"StudentId":"dtc245200244","Score":8,"Status":"Graded","GradedAt":"2026-12-24T09:41:00.9013014+00:00"}
{"receivedAt":"2026-12-24T09:41:22.6906886+00:00","SubmissionId":24402,"StudentId":"dtc245200244","Score":8,"Status":"Graded","GradedAt":"2026-12-24T09:41:02.9889169+00:00"}
```

(Hai dòng đầu từ lần chạy `test-edu.txt`; hai dòng sau do PT2 bật lại Notification.Api xử lý 2 event đang chờ. File nằm tại `EventDrivenNotificationSystem/src/Notification.Api/notifications.jsonl`.)

**Khi ghi file lỗi:** code bắt `Exception`, ghi log `Ghi notifications.jsonl loi -> nack requeue=false`, gọi `BasicNackAsync(deliveryTag, multiple: false, requeue: false)` và `return` (không lưu store, không đẩy SignalR cho event đó).

**Vì sao không để `requeue: true`?**

- Sự kiện đã được đọc và parse JSON thành công; lỗi xảy ra ở việc ghi đĩa (hết dung lượng, không có quyền ghi, sai đường dẫn, file bị khóa…). Đây thường là lỗi **lâu dài/phía nhận**, không phải lỗi tạm thời của broker, nên giao lại ngay lập tức nhiều khả năng vẫn lỗi.
- `requeue: true` sẽ đẩy message trở lại hàng đợi → broker giao lại ngay → consumer lại ghi lỗi → lại requeue → **vòng lặp vô hạn** ("poison message"): đốt CPU, đầy log, chặn các sự kiện phía sau, hàng đợi ngày càng ứ. Khác với `tam-thoi` ở Bài 6 (lỗi tạm thời nên requeue=true để thử lại), ở đây lỗi không tự hết.
- `requeue: false` loại message khỏi hàng đợi, chấp nhận **mất thông báo đó** (trade-off at-most-once cho riêng sự kiện lỗi) và ghi log lỗi để người vận hành xử lý. Để vừa không mất vừa không lặp vô hạn, hệ thống thật nên khai báo **dead-letter queue** (hoặc alternate exchange) cho hàng đợi: message bị nack với `requeue: false` sẽ sang DLQ để xử lý/replay sau, hoặc ghi file có cơ chế retry/ghi tạm khác. Trong bài, do `requeue=false` và không có DLQ, nếu file lỗi thì event đó không được lưu và không đẩy SignalR – em ghi nhận rõ hạn chế này.

---

## 9. Câu hỏi mở rộng – Muốn `Submission.Api` đổi `Processing` → `Graded` (E6-5) mà **không để worker gọi API**?

**Trả lời:** Cho **Submission.Api cũng tự subscribe sự kiện `submission.graded`** từ exchange `edusubmit.submission.events` – đúng mô hình pub/sub: worker vẫn chỉ phát sự kiện, không biết ai nhận; Notification.Api và Submission.Api (và Analytics.Worker) là các subscriber độc lập.

Cách làm:

1. Trong `Submission.Api`, thêm một `BackgroundService` (giống `RabbitMqGradedEventSubscriber` của Notification.Api):
   - Khai báo exchange `edusubmit.submission.events` (topic, durable).
   - Khai báo **hàng đợi riêng, durable** cho Submission.Api, ví dụ `edusubmit.submissions.status-updates`, và bind với routing key `submission.graded` (dùng chung `MessagingNames.SubmissionGradedRoutingKey`).
   - Nghe `SubmissionGradedEvent`; khi nhận: cập nhật bản ghi trong `SubmissionStore` từ `Processing` thành `Graded` kèm `Score`, `GradedAt`; xử lý **idempotent** (nếu đã `Graded` cùng dữ liệu thì bỏ qua, vẫn ack); ack sau khi cập nhật xong.
2. `SubmissionStore` cần lưu thêm trạng thái/điểm và (quan trọng) **không được giới hạn trong bộ nhớ** nếu triển khai thật: `Submission.Api` thường chạy nhiều bản/replica, nên trạng thái nên nằm trong cơ sở dữ liệu dùng chung (ví dụ bảng `submissions` có cột `status`, `score`, `graded_at`). Khi đó mọi replica đều đọc được trạng thái mới qua DB, việc cập nhật idempotent theo `submissionId` không gây hại khi event đến trùng.
3. Luồng mới:

```text
Grading.Worker ──publish submission.graded──► edusubmit.submission.events (topic)
                                                  │                         │
                         bind submission.graded   │                         │  bind submission.graded
                                                  ▼                         ▼
                          edusubmit.submissions.status-updates   edusubmit.notifications.submission-graded
                                          │                                    │
                                          ▼                                    ▼
                                  Submission.Api                       Notification.Api
                              (cập nhật Processing → Graded)      (SignalR + notifications.jsonl)
```

- Khi đó `GET /api/submissions/24401` trên cổng 5200 **cũng** trả `Graded` sau khoảng 2 giây, dù worker **không hề gọi HTTP** tới API; worker chỉ phát sự kiện như hiện tại. Máy khách có thể poll API hoặc nghe SignalR đều thấy kết quả.
- **Lưu ý trade-off:** cập nhật là **eventual consistency** (trễ ~2s chấm + thời gian giao tin); nếu event bị mất/lỗi và không có DLQ thì trạng thái API có thể mãi `Processing` – vì vậy cần hàng đợi durable + retry/DLQ + đối soát; và vẫn nên giữ một nguồn sự thật (DB) cho trạng thái.
- Trong bài hiện tại em **chưa triển khai** phần này (giữ đúng phạm vi 7.3: API chỉ trả job và trả lời `Processing` theo thiết kế – minh chứng ở ca 4/B6); đây là phần em trình bày để trả lời câu hỏi mở rộng và làm hướng phát triển.

---

## 10. Ảnh chụp màn hình (chạy thật)

Tất cả ảnh trong `anh/` được chụp toàn màn hình **1366×768** bằng `PIL.ImageGrab` khi các tiến trình .NET thật đang chạy và giao tiếp với RabbitMQ thật; không chỉnh sửa ảnh. Cửa sổ console hiển thị **trực tiếp log (tail) của tiến trình thật đang chạy** (cùng nội dung với file trong `logs/`); VS Code là VS Code thật (B6 dùng extension REST Client gửi request thật; PT3/PT4 mở code thật trong editor); Chrome là trang RabbitMQ Management thật. Vì mỗi lần chạy là một phiên mới, **giờ, EventId, connectionId** trong ảnh có thể khác log mẫu, nhưng kết quả/hành vi giống nhau.

| Ảnh | Nội dung thật trong ảnh | Log tương ứng |
|---|---|---|
| ![B1](anh/B1.png) | PowerShell bật RabbitMQ portable (`rabbitmq-server.bat`, `RabbitMQ 3.13.7 on Erlang 26.2.5.11`, `Server startup complete`, listener 5672/15672) + trang Overview hiện `rabbit@rmq-dtc245200244` | `logs/b1_rabbitmq.feed.txt` |
| ![B2](anh/B2.png) | 4 cửa sổ: EventPublisher phát 5 sự kiện `EVT-0244-…`; `order.*` nhận 3; `user.*` nhận 2; `#` nhận 5 – tất cả có `[dtc245200244]` | `logs/b2_pub.log`, `logs/b2_sub_order_star.log`, `logs/b2_sub_user_star.log`, `logs/b2_sub_hash.log` |
| ![B3](anh/B3.png) | Management → Exchanges → `demo.events` (topic, durable) → Bindings: `demo.subscriber.hash → #`, `demo.subscriber.order.star → order.*`, `demo.subscriber.user.star → user.*`; góc phải `rabbit@rmq-dtc245200244` | `logs/b3_sub_order_star.log`, `logs/b3_sub_user_star.log`, `logs/b3_sub_hash.log` |
| ![B4](anh/B4.png) | 4 cửa sổ: Submission.Api, Notification.Api, Grading.Worker (`Da cham submission 24401: score=8. Da phat event submission.graded.`), máy khách (`SignalR: submission 24401 da cham xong, score=8`) | `logs/b4_noti.log`, `logs/b4_worker.log`, `logs/b4_client.log` |
| ![B5](anh/B5.png) | Management → Connections: `Notification.Api-dtc245200244`, `Grading.Worker-dtc245200244` (2 kết nối, `guest`, `running`, AMQP 0-9-1), header `rabbit@rmq-dtc245200244` | `logs/b5_client.log`, `logs/b5_noti.log`, `logs/b5_worker.log` |
| ![B6](anh/B6.png) | VS Code thật: trái `requests.http` (con trỏ ở request 5 – dòng 23); phải tab `Response(6ms)`: `HTTP/1.1 200 OK`, `Server: Kestrel`, JSON `"submissionId": 24401`, `"studentId": "dtc245200244"`, `"score": 8`, `"status": "Graded"` | `logs/test-edu.txt`, `logs/b6_client.log`, `logs/b6_noti.log`, `logs/b6_worker.log` |
| ![B7](anh/B7.png) | Cửa sổ Analytics.Worker: `submission.received` (24401) → `Thong ke: da nhan 1 bai, da cham 0 bai`; `submission.graded` (Score 8, Graded) → `da nhan 1 bai, da cham 1 bai`; dưới là Grading.Worker chấm 24401 | `logs/b7_analytics.log`, `logs/b7_worker.log`, `logs/b7_noti.log` |
| ![PT1](anh/PT1.png) | Publisher phát `EVT-0244-52affd key=order.created.v2`; `order.*` không có dòng `Nhan:`; `order.#` nhận đúng sự kiện đó | `logs/pt1_pub.log`, `logs/pt1_order_star.log`, `logs/pt1_order_hash.log` |
| ![PT2a](anh/PT2a.png) | Trang chi tiết hàng đợi `edusubmit.notifications.submission-graded`: **Ready 2, Unacked 0, Total 2, Consumers 0**, Messages 2/2; dưới là worker chấm 24401, 24402 và log curl 2 lần POST → 202 | `logs/pt2_worker.log`, `logs/pt2_curl.feed.txt` |
| ![PT2b](anh/PT2b.png) | Sau khi bật lại Notification.Api: cùng trang hàng đợi hiện **Ready 0, Total 0, Consumers 1** (Consumer capacity 100%); Notification.Api log 2 dòng `Nhan event submission.graded` cho 24401 & 24402; worker vẫn hiện 2 bài đã chấm | `logs/pt2_noti.log`, `logs/pt2_worker.log`, `logs/pt2_curl.feed.txt` |
| ![PT3](anh/PT3.png) | VS Code: `Grading.Worker/Program.cs` dòng 93 `routingKey: "submission.grade",`; worker `[16:24:15] Da cham submission 24401: score=8. Da phat event submission.graded.`; máy khách `Dang theo doi submission:24401, cho toi da 15 giay...` → `Qua thoi gian cho thong bao SubmissionGraded.` | `logs/pt3_worker.log`, `logs/pt3_client.log`, `logs/pt3_noti.log` |
| ![PT4a](anh/PT4a.png) | VS Code: khối `if (!processedIds.TryAdd(evt.EventId, 0)) { ... }` đang hoạt động; EventPublisher `-- dup` phát 2 lần `EVT-0244-57daf5`; subscriber `Nhan:` 1 lần rồi `Bo qua trung lap: EVT-0244-57daf5` | `logs/pt4a_pub.log`, `logs/pt4a_sub.log` |
| ![PT4b](anh/PT4b.png) | VS Code: khối `if` đã bị comment; EventPublisher `-- dup` phát 2 lần `EVT-0244-32b007`; subscriber `Nhan:` 2 lần (`lan 1` và `lan 2 - TRUNG`) cho cùng EventId | `logs/pt4b_pub.log`, `logs/pt4b_sub.log` |

> Ghi chú về PT2: hàng đợi `edusubmit.notifications.submission-graded` đã được Notification.Api khai báo + bind từ trước (durable nên còn nguyên khi tắt dịch vụ); ảnh dùng trang **chi tiết** của hàng đợi (trong tab Queues and Streams) để thấy đồng thời `Ready` và `Consumers`; chart "Message rates" được ẩn bằng CSS để phần Details lọt vào khung hình. Ảnh B4/B5/B6/B7 có thêm các file log tương ứng trong `logs/` (Submission.Api chỉ in log ra console, không ghi file riêng trong buổi chụp).

---

## 11. Log chạy thật (`logs/`)

| File | Kịch bản |
|---|---|
| `test-pubsub.txt` | PubSubDemo: `all` → 3/2/5; `dup` → bỏ qua trùng; `v2`; `order.created 2` |
| `test-edu.txt` | EduSubmit: GET 200, POST 202 (24401), GET Processing, notifications 404→200 Graded, 404, JSON hỏng 400, negotiate 200, SignalR client nhận 24402, Notification/Grading/Analytics log, nội dung `notifications.jsonl` |
| `test-edu-khong-subscriber.txt` | E3–E5: chỉ API + worker, chưa có Notification/Analytics: queue job `Ready 1, Consumers 0`; worker chấm; API vẫn `Processing`; exchange chưa có binding → sự kiện bị bỏ |
| `b1_rabbitmq.feed.txt` | Log khởi động RabbitMQ portable dùng cho B1 |
| `b2_pub.log`, `b2_sub_order_star.log`, `b2_sub_user_star.log`, `b2_sub_hash.log` | B2: publisher 5 sự kiện + 3 subscriber (3/2/5) |
| `b3_sub_order_star.log`, `b3_sub_user_star.log`, `b3_sub_hash.log` | B3: 3 subscriber đang chạy khi chụp trang Bindings |
| `b4_worker.log`, `b4_noti.log`, `b4_client.log` | B4: SignalR end-to-end (24401) |
| `b5_worker.log`, `b5_noti.log`, `b5_client.log` | B5: các kết nối đang mở khi chụp tab Connections |
| `b6_worker.log`, `b6_noti.log`, `b6_client.log` | B6: 3 tiến trình nền khi gửi ca 5 trong VS Code |
| `b7_worker.log`, `b7_noti.log`, `b7_analytics.log`, `b7_client.log` | B7: Analytics.Worker đếm submission.received / submission.graded cho 24401 |
| `pt1_pub.log`, `pt1_order_star.log`, `pt1_order_hash.log` | PT1: `order.created.v2` chỉ `order.#` nhận |
| `pt2_worker.log`, `pt2_noti.log`, `pt2_curl.feed.txt` | PT2: queue Ready=2/Consumers=0 khi tắt Notification.Api; bật lại nhận 2 event |
| `pt3_worker.log`, `pt3_noti.log`, `pt3_client.log` | PT3: routing key `"submission.grade"` → không ai nhận, client timeout 15s |
| `pt4a_pub.log`, `pt4a_sub.log`, `pt4b_pub.log`, `pt4b_sub.log` | PT4: chống trùng và khi bỏ khối chống trùng |

---

## 12. Đối chiếu bảng ca test (chỉ ghi những gì đã chạy thật)

| Nhóm ca (Phụ lục 1) | Nội dung kiểm tra | Bằng chứng thật trong bài |
|---|---|---|
| P0-1 | RabbitMQ node mang MSSV | `anh/B1.png` – `rabbit@rmq-dtc245200244` |
| P0-2 | Ban đầu chỉ có exchange mặc định | Em không chụp riêng trạng thái trước khi tạo exchange nên không dám khẳng định trong bảng này; trên broker sạch của RabbitMQ chỉ có `amq.*` + `(AMQP default)` |
| P1/P2 | Build 0 lỗi; pub/sub cơ bản; MSSV | Build 0 Warning/0 Error; `logs/test-pubsub.txt`; B2 |
| P3-1…P3-5 | Khai báo exchange, lệch loại → 406, broker tắt | Phần khai báo exchange đúng đã chạy thật (B3, E5); ca cố tình khai báo lệch loại 406 / tắt broker em **không chạy riêng** nên không ghi kết quả |
| P4-1…P4-3 | Phát khi chưa ai đăng ký → mất | PT3 & `test-edu-khong-subscriber.txt`: exchange không có binding → sự kiện bị bỏ, không lỗi |
| P5-1…P5-4 | Hàng đợi riêng + bind, mỗi subscriber 1 bản sao | B2, B3; 3 subscriber cùng nhận đủ bản sao (3/2/5) |
| P6-1…P6-5 | 3 / 2 / 5 | B2, `test-pubsub.txt` |
| P7-1…P7-3 | Chống trùng, v2, exclusive auto-delete | PT4a/PT4b; `test-pubsub.txt` (`v2`); hàng đợi `demo.subscriber.*` tự biến mất khi subscriber tắt |
| E1 | Build + 5 project | Build 0 lỗi; `EventDrivenNotificationSystem.slnx` có 5 project |
| E2 | Hợp đồng chung `EduSubmit.Contracts` | `Messages.cs` (MessagingNames, 2 event, DTO), `StudentInfo.cs` |
| E3-1…E3-6 | API 200, POST 202 (24401), GET Processing, 404, JSON 400, queue `Ready 1/Consumers 0` khi chưa bật worker | `test-edu.txt`, `test-edu-khong-subscriber.txt` |
| E4-1…E4-3 | Worker chấm, chưa phát/nhận; hàng đợi trống; API vẫn Processing | `test-edu-khong-subscriber.txt` (worker phát event nhưng chưa có binding → API vẫn Processing) |
| E5-1…E5-4 | Exchange `edusubmit.submission.events` có, bindings trống khi chưa có Notification/Analytics | `test-edu-khong-subscriber.txt`: bindings `[]` trước khi bật Notification/Analytics |
| E6-1…E6-7 | Notification.Api nhận, lưu, GET 404 → 200 Graded | `test-edu.txt`, B4 |
| E7-1…E8-3 | SignalR end-to-end, client ~2s nhận thông báo, Connections | B4, B5; `logs/b4_client.log` |
| E9 / Ca 1–8 | Kiểm thử `requests.http` bằng REST Client | B6 + `test-edu.txt` (bảng mục 5.3) |
| PT1…PT4 | Wildcard, hàng đợi bền, sai routing key, trùng | Bảng mục 6, ảnh PT1, PT2a, PT2b, PT3, PT4a, PT4b |
| BT1 | Subscriber thứ ba Analytics.Worker | B7, `logs/b7_analytics.log`, `test-edu.txt` |
| BT3 | `notifications.jsonl` + `requeue=false` | File `notifications.jsonl` thật; code `Notification.Api/Program.cs` |

> **Minh bạch:** các ca không có log/ảnh chạy thật riêng (ví dụ P3 lệch loại exchange 406, P0-2 ảnh chụp danh sách exchange ban đầu) em **không ghi là đã test**; bảng trên chỉ tổng hợp ca đã thực sự chạy.

---

## 13. Câu hỏi ôn tập ngắn (tóm tắt)

- **Event vs Command:** event là sự thật đã xảy ra (thì quá khứ: `order.created`, `submission.graded`), nhiều nơi có thể quan tâm; command là yêu cầu làm gì đó (`GradingJobMessage`) và thường chỉ một nơi xử lý.
- **Exchange loại topic:** chọn hàng đợi theo mẫu routing key; `*` = đúng một từ, `#` = không hoặc nhiều từ; exchange **không lưu** tin, không có hàng đợi khớp thì sự kiện mất (trừ alternate exchange).
- **Hàng đợi durable / exclusive / autoDelete:** durable + message `Persistent = true` giúp hàng đợi/tin sống qua broker restart; exclusive + autoDelete + không durable phù hợp hàng đợi tạm của subscriber demo, tự xóa khi subscriber tắt.
- **Vì sao mỗi subscriber một hàng đợi riêng?** Để mỗi subscriber nhận **bản sao** của mọi sự kiện khớp; nếu dùng chung một hàng đợi thì các consumer sẽ **tranh nhau** (competing) và mỗi sự kiện chỉ một nơi nhận (giống Bài 6).
- **Publish trước hay ack trước?** Publish sự kiện trước rồi mới ack job: nếu chết giữa chừng thì job được giao lại → có thể phát trùng (consumer phải idempotent); nếu ack trước rồi chết thì mất job → mất kết quả. Chọn "trùng còn xử lý được, mất thì không".
- **SignalR nhóm:** `WatchSubmission(id)` thêm connection vào nhóm `submission:{id}`; server gửi `SubmissionGraded` cho đúng nhóm để client chỉ nhận thông báo bài mình đang chờ.
- **Vì sao 202 Accepted?** API chỉ nhận bài và giao việc cho hàng đợi; việc chấm diễn ra sau (có thể lâu), nên 202 = "đã nhận, xử lý sau"; kèm `Location`/`statusUrl` để client theo dõi.
- **Idempotency:** at-least-once khiến cùng một sự kiện có thể đến 2 lần; consumer cần khóa theo `EventId` (bài dùng `ConcurrentDictionary`, thực tế nên lưu bền) để xử lý nghiệp vụ đúng một lần.
- **Nếu không có worker chạy khi bật Notification.Api?** Notification.Api chỉ ngồi chờ trên hàng đợi riêng, không ảnh hưởng bài đã chấm; khi worker bật, nó phát sự kiện → Notification nhận → SignalR.

---

## 14. Tự đánh giá theo tiêu chí

| Tiêu chí | Trạng thái |
|---|---|
| Build cả 2 solution 0 Warning, 0 Error; đủ project theo yêu cầu (`PubSubDemo`: 4 project; `EventDrivenNotificationSystem`: 5 project) | ✅ |
| MSSV `dtc245200244` dùng thống nhất trong mã nguồn, `StudentInfo`, mã bài nộp `24401/24402`, `EVT-0244-xxxxxx`, tag log, tên kết nối | ✅ |
| Ảnh B1–B7 + PT1, PT2a, PT2b, PT3, PT4a, PT4b đủ tên, đặt đúng trong `anh/`, là ảnh chụp màn hình thật 1366×768 | ✅ (13 ảnh) |
| PubSubDemo chạy thật: 3 subscriber nhận 3/2/5; bindings trong Management; dup/v2/order.created.v2 | ✅ |
| EduSubmit 7.3 chạy thật: 202 → worker chấm → sự kiện → Notification.Api → SignalR; client nhận ~2s; Connections có tên theo MSSV | ✅ |
| `requests.http` ≥ 8 ca, có ảnh B6 với VS Code + REST Client thật (200, `"status": "Graded"`) | ✅ (8 ca + ca 9 negotiate) |
| PT1–PT4: có dự đoán trước, kết quả thật, giải thích bằng lời, ảnh tương ứng | ✅ |
| BT1: `Analytics.Worker` đếm `submission.received` + `submission.graded`, ảnh B7 | ✅ |
| BT3: ghi `notifications.jsonl`, `nack requeue=false`, trả lời vì sao không requeue=true; câu hỏi mở rộng Processing → Graded | ✅ |
| README đầy đủ: cấu trúc, cách chạy, kiến thức, kết quả, bảng test, ảnh, tự đánh giá | ✅ |

### Ghi chú trung thực

1. **Docker Desktop không chạy được** trên máy lúc làm bài → dùng RabbitMQ 3.13.7 + Erlang portable (đặt từ Bài 6) với hostname `rmq-dtc245200244`; cùng cổng, cùng user, hành vi như Docker. Node vẫn đang chạy khi nộp bài.
2. **Cửa sổ console trong ảnh** là cửa sổ hiển thị log trực tiếp (tail) của tiến trình .NET thật đang chạy (log do chương trình in ra file/dòng lệnh, cửa sổ PowerShell chỉ hiển thị lại); **Chrome** là trang quản trị RabbitMQ thật; **VS Code** (B6, PT3, PT4) là VS Code thật, B6 gửi request thật bằng REST Client. Không có ảnh nào bị chỉnh sửa.
3. **PT2** dùng trang chi tiết hàng đợi (trong tab Queues and Streams) để thấy đồng thời `Ready` và `Consumers`; chart "Message rates" được ẩn bằng CSS cho phần Details lọt vào ảnh.
4. **`Submission.Api`** trong bài chỉ lưu trạng thái `Processing` trong bộ nhớ (đúng phạm vi 7.3, phục vụ ca 4 – kết quả đi theo sự kiện); phần cập nhật `Graded` ở API là câu trả lời mở rộng ở mục 9, em chưa triển khai.
5. **Không phải ca test nào trong phụ lục cũng được chạy riêng:** ca cố tình khai báo lệch loại exchange (406) và ca tắt broker không được chạy trong bài này; em chỉ ghi nhận kết quả của những ca đã thực sự chạy (xem mục 12).
6. **Git:** thư mục `E:\UDPT` không phải git repository nên bài nộp này không kèm lịch sử commit; toàn bộ mã nguồn, ảnh và log chạy thật nằm trong `E:\UDPT\Bai7`.
7. **`notifications.jsonl`** là file dữ liệu sinh ra lúc chạy (không nằm trong source logic); hiện có 4 dòng từ 2 lần chạy thật (test-edu và PT2). `bin/`, `obj/` là sản phẩm build, không phải mã nguồn.

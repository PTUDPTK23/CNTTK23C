# Báo cáo Thực hành Bài 7 — Event-driven và pub/sub với RabbitMQ

- **Sinh viên:** Thân Tuấn Linh
- **MSSV:** `dtc245200390` (4 số cuối: `0390`, `SubmissionIdBase = 39000` → bài đầu tiên `39001`)
- **Lớp:** CNTTK23C
- **Học phần:** Phát triển ứng dụng phân tán (ICTU)
- **Giảng viên:** TS. Dương Thu Mây
- **Ngày thực hiện:** 24/12/2026
- **Môi trường:** Windows, .NET 10 (`10.0.402`), `RabbitMQ.Client 7.2.2`, `Microsoft.AspNetCore.SignalR.Client 10.0.15`, Docker `29.10.2`, RabbitMQ `3.13.7` (`rabbitmq:3-management`, node `rabbit@rmq-dtc245200390`)

---

## 1. Bảng ảnh bắt buộc (`anh/B1.png` – `anh/B6.png`)

| Ảnh | Bước | Trạng thái | Dấu hiệu chính chủ / Kết quả thật | Minh chứng |
|:---:|:---|:---:|:---|:---|
| `B1.png` | Bước 0 – RabbitMQ | Đã chụp (15:09) | `docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200390 ...` · Overview hiện `rabbit@rmq-dtc245200390` | ![B1](anh/B1.png) |
| `B2.png` | PubSubDemo chạy | Đã chụp (15:12) | 4 cửa sổ: publisher phát 5 sự kiện `EVT-0390-*` (`3d9cea`, `d39a5e`, `094315`, `d5ec0b`, `3690f1`); `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 | ![B2](anh/B2.png) |
| `B3.png` | Bindings `demo.events` | Đã chụp (15:14) | Exchange `demo.events` (type `topic`, `durable: true`), 3 binding (`#`, `order.*`, `user.*`), cluster `rabbit@rmq-dtc245200390` | ![B3](anh/B3.png) |
| `B4.png` | EduSubmit 7.3 chạy | **Chưa chụp** | Bài `39001` đã chạy qua hệ thống lúc `15:17:07` (`score=8`, `status=Graded` tại Notification.Api); cần mở lại 4 cửa sổ chạy `Submission.RealtimeClient` và chụp đủ 4 cửa sổ + đồng hồ | `anh/B4.png` (bổ sung) |
| `B5.png` | Tab Connections | **Chưa chụp** | Đã xác minh qua `rabbitmqctl list_connections` có `Grading.Worker-dtc245200390` và `Notification.Api-dtc245200390`; cần chụp tab Connections trên `http://localhost:15672` | `anh/B5.png` (bổ sung) |
| `B6.png` | `requests.http` | **Chưa chụp** | Đã kiểm thử ca 1–2, 4–9 (chi tiết mục 3); cần mở VS Code gửi ca 5 (`200 Graded`, `39001`, `"studentId":"dtc245200390"`) và chụp | `anh/B6.png` (bổ sung) |

---

## 2. Bảng 4 ca phá thử (`PT1` – `PT4`)

| # | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
|:---:|:---|:---|:---|:---|:---|
| `PT1` | PubSubDemo: chạy `order.*`, `order.#`, `#`; phát `order.created.v2` | `order.*` **không** nhận; `order.#` và `#` **nhận** | **Đã chạy thật (15:40:10):** Publisher phát `EVT-0390-d51123 key=order.created.v2 (164 byte)`. `order.*`: không có dòng `Nhan`. `order.#`: nhận `EVT-0390-d51123 [order.created.v2] v1.0`. `#`: nhận `EVT-0390-d51123 [order.created.v2] v1.0` | Trong topic exchange, `*` khớp đúng **một** từ giữa hai dấu chấm nên `order.*` chỉ khớp khóa 2 cấp. `order.created.v2` có 3 cấp nên bị `order.*` bỏ qua âm thầm (không báo lỗi). `#` khớp 0 hoặc nhiều từ nên cả `order.#` và `#` đều nhận | `anh/PT1.png` (chưa chụp) |
| `PT2` | Tắt `Notification.Api`, gửi ca 3 hai lần, mở tab Queues; sau đó bật lại `Notification.Api` | Sự kiện có thể bị mất hoặc chờ trong hàng đợi bền `edusubmit.notifications.submission-graded` | **Chưa chạy** (đang giữ `Notification.Api` chạy để không mất bài `39001` trước khi chụp `B6.png`) | (Điền sau khi chạy: kiểm tra `Ready 2, Consumers 0` lúc tắt và nhận đủ 2 bài khi bật lại vì queue khai báo `durable: true, exclusive: false, autoDelete: false`) | `anh/PT2a.png`, `anh/PT2b.png` (chưa chụp) |
| `PT3` | Sửa tạm ở `Grading.Worker`: `routingKey: "submission.grade"` (thiếu `d`), khởi động lại worker và chạy `Submission.RealtimeClient` | Worker vẫn in đã phát (không lỗi), `Notification.Api` không nhận được, client hết 15 giây báo quá thời gian | **Chưa chạy** (sẽ chạy sau khi chụp `B4`–`B6` và `PT2`, chụp xong nhớ sửa lại hằng `MessagingNames.SubmissionGradedRoutingKey`) | (Điền sau khi chạy: `mandatory: false` nên exchange bỏ tin không khớp binding mà không báo lỗi; chuỗi log in cứng trong worker nên dễ gây hiểu nhầm) | `anh/PT3.png` (chưa chụp) |
| `PT4` | PubSubDemo: bật `order.*`, phát `-- dup` lần 1 (có `TryAdd` → `PT4a`), lần 2 (comment khối `TryAdd` → `PT4b`) | Có `TryAdd`: chỉ xử lý lần 1, lần 2 `Bo qua trung lap`. Bỏ `TryAdd`: xử lý cả 2 lần | **Đã chạy thật:**<br>• **PT4a (15:40:15, có `TryAdd`):** phát 2 lần `EVT-0390-75e258`; `order.*` in `Nhan: EVT-0390-75e258 ... (lan 1)` rồi `Bo qua trung lap: EVT-0390-75e258`.<br>• **PT4b (15:41:21, bản sao tạm comment `TryAdd`):** phát 2 lần `EVT-0390-cbe167`; `order.*` in cả `lan 1` và `lan 2 - TRUNG` | RabbitMQ giao ít nhất một lần (at-least-once), nên cùng một `EventId` có thể đến nhiều lần khi mất ack hoặc giao lại. Subscriber dùng `processedIds.TryAdd(evt.EventId, 0)` để nhận ra tin trùng và **vẫn `BasicAckAsync`** cho broker xóa tin | `anh/PT4a.png`, `anh/PT4b.png` (chưa chụp) |

### Thí nghiệm bổ sung PubSubDemo (`P7-2`, `P7-3`)

| Mã | Thao tác | Kết quả thật |
|:---:|:---|:---|
| `P7-2` | Phát `-- v2` (thêm trường `Priority: "High"`) tới subscriber dùng `DemoEvent` cũ | **15:41:10:** phát `EVT-0390-7cb19c key=order.created (193 byte)`; `order.*` đọc bình thường: `Nhan: EVT-0390-7cb19c [order.created] v2.0 - Don hang moi (phien ban 2.0, co Priority)` (`JsonSerializer` bỏ qua trường lạ → tương thích tiến). |
| `P7-3` | Bật cửa sổ subscriber thứ hai cùng mẫu `order.*` | Sập ngay tại `Program.cs:line 37`: `OperationInterruptedException: code=405, text='RESOURCE_LOCKED - cannot obtain exclusive access to locked queue 'demo.subscriber.order.star' in vhost '/'.'` |

---

## 3. Kết quả kiểm thử `EventDrivenNotificationSystem/requests.http`

Kiểm tra thực tế lúc `15:39` (các dịch vụ đang chạy: `Submission.Api :5200`, `Notification.Api :5300`, `Grading.Worker`):

| Ca | Request | Mong đợi | Kết quả thật |
|:---:|:---|:---|:---|
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `200` — `Submission.Api (Bai 7) [dtc245200390] dang chay.` |
| 2 | `GET http://localhost:5300/` | `200`, có MSSV | `200` — `{"service":"Notification.Api","student":"dtc245200390","status":"running"}` |
| 3 | `POST http://localhost:5200/api/submissions` | `202 Processing`, `submissionId = 39001` | Đã chạy trước đó (lúc `15:17`, tạo bài `39001`) |
| 4 | `GET http://localhost:5200/api/submissions/39001` | `200 Processing` | `200` — `{"submissionId":39001,"status":"Processing"}` |
| 5 | `GET http://localhost:5300/api/submissions/39001/notifications` | `200 Graded` | `200` — `{"submissionId":39001,"studentId":"dtc245200390","score":8,"status":"Graded","gradedAt":"2026-12-24T08:17:07.9032267+00:00"}` |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | `404` | `404 Not Found` |
| 7 | `GET http://localhost:5200/api/submissions/99999` | `404` | `404 Not Found` |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | `400` | `400 Bad Request` |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | `200`, có `connectionId` | `200` — `connectionId: "d5BFgq_RUQOe-3CwmNb4Iw"`, 3 transport (`WebSockets`, `ServerSentEvents`, `LongPolling`) |

---

## 4. Ba câu giải thích (dùng số liệu thật của `dtc245200390`)

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?

- **Yêu cầu (Request)** là mệnh lệnh điểm–điểm (`"hãy làm"`), thường đồng bộ và bên gửi phải biết địa chỉ bên nhận (ví dụ `POST http://localhost:5200/api/submissions` trả `202` kèm mã `39001`).
- **Sự kiện (Event)** là thông báo về một sự thật đã xảy ra ở thì quá khứ (`"đã xảy ra"`), bắn và quên lên topic exchange, bên phát không biết có 0, 1 hay nhiều bên nhận (ví dụ `SubmissionGradedEvent` của bài `39001`, `score=8`, `gradedAt="2026-12-24T08:17:07.9032267+00:00"`, routing key `submission.graded`).
- **`Grading.Worker` không gọi HTTP tới `Notification.Api`** để tránh phụ thuộc chặt (tên/URL và thời gian chạy): khi cần thêm dịch vụ mới (như Analytics, kiểm tra đạo văn, gửi email), worker không phải sửa dòng code nào; đồng thời khi `Notification.Api` tạm tắt, worker vẫn chấm xong và sự kiện được giữ trong hàng đợi bền `edusubmit.notifications.submission-graded`. Cũng nhờ tách biệt này nên `GET /api/submissions/39001` trên `Submission.Api` vẫn trả `"Processing"` dù `Notification.Api` đã có `"Graded", score=8` (nhất quán cuối cùng).

Luồng thực tế của bài `39001` (`dtc245200390`):

```text
RealtimeClient / REST
   ── POST /api/submissions (202 Processing, id=39001) ──▶ Submission.Api (:5200)
                                                               │
                                                queue: edusubmit.grading.jobs (durable)
                                                               │
                                                               ▼
                                                        Grading.Worker
                                                (chấm 2s → score=8 → publish → ack)
                                                               │
                                          exchange (topic): edusubmit.submission.events
                                                routingKey: submission.graded
                                                               │
                                  queue: edusubmit.notifications.submission-graded (durable)
                                                               │
                                                               ▼
                                                       Notification.Api (:5300)
                                         (lưu store → SignalR group submission:39001 → ack)
                                                               │
                                             SignalR "SubmissionGraded" (score=8)
                                                               ▼
                                                        RealtimeClient
```

### Câu 2: Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả `B2` và `PT1`.

- **Ở Bài 6 (hàng đợi công việc):** nhiều worker dùng **chung** một hàng đợi `edusubmit.grading.jobs` để **chia việc** (competing consumers) — mỗi job chỉ đến đúng **một** worker.
- **Ở Bài 7 (pub/sub):** mỗi dịch vụ nghe sự kiện tự tạo **hàng đợi riêng** và bind vào topic exchange theo mẫu, để mỗi bên nhận **một bản sao** sự kiện mà không giành nhau. Nếu hai tiến trình dùng chung tên queue không có `exclusive`, chúng sẽ chia nhau sự kiện và mỗi bên bị thiếu tin; nếu có `exclusive: true` (như `PubSubDemo`), tiến trình thứ hai bị từ chối với lỗi `405 RESOURCE_LOCKED` (kết quả `P7-3`).
- **Dẫn chứng `B2.png` (15:12:04):** Publisher phát đúng 1 lần 5 sự kiện (`EVT-0390-3d9cea`, `EVT-0390-d39a5e`, `EVT-0390-094315`, `EVT-0390-d5ec0b`, `EVT-0390-3690f1`). Vì mỗi subscriber có queue riêng (`demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash`), kết quả là `order.*` nhận **3**, `user.*` nhận **2**, và `#` nhận **5** — các sự kiện như `EVT-0390-3d9cea` xuất hiện ở cả `order.*` và `#` (cùng `EventId`).
- **Dẫn chứng `PT1` (15:40:10):** Phát `EVT-0390-d51123` với khóa 3 cấp `order.created.v2` → `demo.subscriber.order.star` (binding `order.*`) không nhận, trong khi `demo.subscriber.order.hash` (`order.#`) và `demo.subscriber.hash` (`#`) đều nhận bản sao giống hệt.

### Câu 3: Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn `PT4`.

- **Phát trước, ack sau:** nếu worker `ack` job trước rồi mới `publish` sự kiện `submission.graded` và bị sập ở giữa, job đã bị RabbitMQ xóa khỏi `edusubmit.grading.jobs` → **mất kết quả chấm** ("chấm rồi mà không ai biết"). Ngược lại, khi `publish` trước rồi mới `BasicAckAsync` (như trong `Grading.Worker/Program.cs`), nếu sập ở giữa thì job quay lại hàng đợi để chấm lại và phát lại — chấp nhận **có thể trùng** thay vì **có thể mất**.
- **Nghĩa vụ của subscriber với at-least-once:** vì có thể nhận trùng sự kiện (do worker sập trước khi ack, mất mạng làm rơi ack, hoặc broker khởi động lại), subscriber phải **idempotent** (chống xử lý trùng theo `EventId`), lưu vết `EventId` đã xử lý, bỏ qua tin lặp lại nhưng **vẫn gửi `BasicAckAsync`** để RabbitMQ xóa tin đó khỏi hàng đợi. (Bản demo dùng `ConcurrentDictionary` trong RAM nên mất khi tắt tiến trình; hệ thống thật lưu vào CSDL/Redis có TTL.)
- **Dẫn chứng `PT4`:**
  - **PT4a (15:40:15, giữ khối `TryAdd`):** phát 2 lần `EVT-0390-75e258` (`order.paid`) → subscriber chỉ xử lý lần 1 (`Nhan: ... (lan 1)`) và bỏ qua lần 2 (`Bo qua trung lap: EVT-0390-75e258`).
  - **PT4b (15:41:21, comment khối `TryAdd`):** phát 2 lần `EVT-0390-cbe167` (`order.paid`) → subscriber xử lý cả 2 lần (`lan 1` và `lan 2 - TRUNG`). Trong hệ thống thật, xử lý trùng sự kiện thanh toán hay cộng điểm sẽ gây sai lệch dữ liệu nghiêm trọng.

---

## 5. Cấu trúc thư mục & Git

- `PubSubDemo/`: `EventContracts`, `EventPublisher`, `EventSubscriber` (`StudentInfo.Mssv = "dtc245200390"`).
- `EventDrivenNotificationSystem/`: `EduSubmit.Contracts`, `Submission.Api` (`:5200`), `Grading.Worker`, `Notification.Api` (`:5300`), `Submission.RealtimeClient`, `requests.http` (9 ca).
- `anh/`: `B1.png`, `B2.png`, `B3.png` (đã có); cần bổ sung `B4.png`, `B5.png`, `B6.png`, `PT1.png`, `PT2a.png`, `PT2b.png`, `PT3.png`, `PT4a.png`, `PT4b.png`.
- Không theo dõi `bin/` hay `obj/` trong git (đã kiểm tra `git ls-files`).
- Đã có **9 commit** theo từng bước trên nhánh `main` (từ `c539242` đến `d5cc60f`).

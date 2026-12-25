# Báo cáo Thực hành Bài 7 — Event-driven và pub/sub với RabbitMQ

- **Sinh viên:** Thân Tuấn Linh
- **MSSV:** `dtc245200390` (4 số cuối: `0390`, `SubmissionIdBase = 39000` → bài đầu tiên `39001`)
- **Lớp:** CNTTK23C
- **Học phần:** Phát triển ứng dụng phân tán (ICTU)
- **Giảng viên:** TS. Dương Thu Mây
- **Ngày thực hiện:** 24/12/2026
- **Môi trường:** Windows, .NET 10 (`10.0.402`), `RabbitMQ.Client 7.2.2`, `Microsoft.AspNetCore.SignalR.Client 10.0.15`, Docker `29.10.2`, RabbitMQ `3.13.7` (`rabbitmq:3-management`, node `rabbit@rmq-dtc245200390`)
- **Mã commit ngắn khi chụp ảnh:** `1421772` (hiện trong dòng lệnh của các ảnh terminal). Commit cuối bổ sung ảnh `B4`–`B6`, `PT1`–`PT4b` và cập nhật README này.

---

## 1. Bảng ảnh bắt buộc (`anh/B1.png` – `anh/B6.png`)

| Ảnh | Bước | Trạng thái | Dấu hiệu chính chủ / Kết quả thật | Minh chứng |
|:---:|:---|:---:|:---|:---|
| `B1.png` | Bước 0 – RabbitMQ | Đã chụp (15:09) | `docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200390 ...` · Overview hiện `rabbit@rmq-dtc245200390` | ![B1](anh/B1.png) |
| `B2.png` | PubSubDemo chạy | Đã chụp (15:12) | 4 cửa sổ: publisher phát 5 sự kiện `EVT-0390-*` (`3d9cea`, `d39a5e`, `094315`, `d5ec0b`, `3690f1`); `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 | ![B2](anh/B2.png) |
| `B3.png` | Bindings `demo.events` | Đã chụp (15:14) | Exchange `demo.events` (type `topic`, `durable: true`), 3 binding (`#`, `order.*`, `user.*`), cluster `rabbit@rmq-dtc245200390` | ![B3](anh/B3.png) |
| `B4.png` | EduSubmit 7.3 chạy | Đã chụp (16:14) | 4 cửa sổ: `Submission.Api :5200`, `Grading.Worker`, `Notification.Api :5300`, `Submission.RealtimeClient`. Bài `39001` chạy trọn vẹn lúc `16:14:11`–`16:14:15`: client `Da nop submission 39001, status=Processing` → worker `Da cham submission 39001: score=8. Da phat event submission.graded.` → Notification.Api `Nhan event submission.graded: submission 39001 score=8 -> da gui SignalR nhom submission:39001` → client `SignalR: submission 39001 da cham xong, score=8` | ![B4](anh/B4.png) |
| `B5.png` | Tab Connections | Đã chụp (16:33) | Trình duyệt `http://localhost:15672/#/connections`: `All connections (2)` gồm `Notification.Api-dtc245200390` và `Grading.Worker-dtc245200390`, user `guest`, state `running`, protocol `AMQP 0-9-1`, cluster `rabbit@rmq-dtc245200390` | ![B5](anh/B5.png) |
| `B6.png` | `requests.http` | Đã chụp (16:37) | VS Code mở `requests.http`, bấm **Send Request** ở ca 5: phản hồi bên phải `HTTP/1.1 200 OK` với `{"submissionId":39001,"studentId":"dtc245200390","score":8,"status":"Graded","gradedAt":"2026-12-24T08:17:07.9032267+00:00"}` | ![B6](anh/B6.png) |

Ảnh `B5.png` chụp đúng cửa sổ Chrome đã đăng nhập (`guest`/`guest`) bằng cửa sổ 1920×1040; bản chụp trước đó (16:14) bị nhầm sang màn hình đăng nhập nên đã được thay thế.

---

## 2. Bảng 4 ca phá thử (`PT1` – `PT4`)

| # | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
|:---:|:---|:---|:---|:---|:---|
| `PT1` | PubSubDemo: chạy `order.*` (`demo.subscriber.order.star`), bật thêm `order.#` (`demo.subscriber.order.hash`); phát `order.created.v2` | `order.*` **không** nhận; `order.#` **nhận** | **Đã chạy thật (16:48:51):** Publisher in `Da phat EVT-0390-26e414 key=order.created.v2 (164 byte)`. `PT1-order.*`: chỉ có 2 dòng khởi động (`Subscriber dang lang nghe ... pattern=order.*`, `Queue: demo.subscriber.order.star`), **không có dòng `Nhan` nào**. `PT1-order.#`: `Nhan: EVT-0390-26e414 [order.created.v2] v1.0 - Su kien order.created.v2 #1` | Trong topic exchange, `*` khớp đúng **một** từ giữa hai dấu chấm nên `order.*` chỉ khớp khóa 2 cấp (`order.created`, `order.paid`, `order.shipped`). `order.created.v2` có 3 cấp nên bị `order.*` bỏ qua âm thầm (không báo lỗi). `#` khớp 0 hoặc nhiều từ nên `order.#` nhận được | ![PT1](anh/PT1.png) |
| `PT2` | EduSubmit: tắt `Notification.Api` (Ctrl+C), gửi ca 3 hai lần (`POST /api/submissions` → `39002`, `39003`), xem tab Queues; sau đó bật lại `Notification.Api` | Sự kiện không mất mà chờ trong hàng đợi bền `edusubmit.notifications.submission-graded`; bật lại thì nhận đủ 2 | **Đã chạy thật:**<br>• **PT2a (16:38:55):** `Grading.Worker` vẫn chấm và phát bình thường: `Da cham submission 39002: score=8. Da phat event submission.graded.`, `Da cham submission 39003: score=8. Da phat event submission.graded.` Trang queue `edusubmit.notifications.submission-graded` hiện **Ready 2, Unacked 0, Consumers 0**, `durable: true`, `auto_delete: false`.<br>• **PT2b (16:40):** bật lại `Notification.Api` → log `Nhan event submission.graded: submission 39002 score=8 -> da gui SignalR nhom submission:39002` và `... submission 39003 score=8 ...`; hàng đợi trở lại **Ready 0, Consumers 1**; `GET http://localhost:5300/api/submissions/39002/notifications` trả `score=8, status=Graded` (và tương tự cho `39003`). | Hàng đợi của `Notification.Api` khai báo `durable: true, exclusive: false, autoDelete: false` và được bind bằng routing key `submission.graded`, nên khi không có consumer RabbitMQ giữ lại 2 sự kiện dạng persistent. Khác với `PubSubDemo` (queue `exclusive: true`, xóa khi subscriber tắt) và khác với lỗi `P7-3` (`RESOURCE_LOCKED` khi 2 tiến trình dùng chung queue exclusive): ở đây `Grading.Worker` không bị ảnh hưởng vì worker chỉ publish vào exchange, không phụ thuộc `Notification.Api`. Bật lại dịch vụ thì tin tồn đọng được giao ngay, chứng minh lợi ích của hàng đợi bền + publish-trước-ack-sau. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| `PT3` | Sửa tạm ở `Grading.Worker/Program.cs` (dòng 93): `routingKey: "submission.grade"` (thiếu `d`), dừng worker cũ, chạy lại worker và chạy `Submission.RealtimeClient` | Worker vẫn in "đã phát" (không lỗi), `Notification.Api` không nhận được, client hết 15 giây báo quá thời gian | **Đã chạy thật (16:42):** ảnh chụp dòng code đã sửa `routingKey: "submission.grade", // PT3: co tinh go thieu chu d` trong VS Code. `PT3-Worker`: `[16:42:19] Da cham submission 39004: score=8. Da phat event submission.graded.` (in cứng chuỗi `submission.graded`, **không có lỗi gì**). `PT3-Client`: `[16:42:17] Da nop submission 39004, status=Processing` → `Dang theo doi submission:39004, cho toi da 15 giay...` → `Qua thoi gian cho thong bao SubmissionGraded.` Cửa sổ `Notification.Api` chỉ có dòng `Ket noi ... theo doi submission:39004` của hub, **không có dòng `Nhan event submission.graded` nào cho 39004**. | Exchange `edusubmit.submission.events` là topic và worker publish với `mandatory: false`, nên khi routing key `submission.grade` không khớp binding `submission.graded` của hàng đợi thông báo, broker **bỏ âm thầm** tin nhắn (basic.return không được yêu cầu) và vẫn ack bình thường. Chuỗi log `"Da phat event submission.graded"` bị in cứng trong worker nên gây hiểu nhầm là đã phát thành công. Sau khi chụp xong đã sửa lại `MessagingNames.SubmissionGradedRoutingKey` (`submission.graded`) và `git diff` sạch. | ![PT3](anh/PT3.png) |
| `PT4` | PubSubDemo: bật `order.*`; phát `-- dup` với code còn khối `TryAdd` (PT4a); sau đó comment khối `if (!processedIds.TryAdd(...)) { ... }` trong `EventSubscriber/Program.cs` (PT4b), chạy lại subscriber và phát `-- dup` lần nữa | Có `TryAdd`: chỉ xử lý lần 1, lần 2 bỏ qua. Bỏ `TryAdd`: xử lý cả 2 lần | **Đã chạy thật:**<br>• **PT4a (16:50:41, có `TryAdd`):** publisher in 2 lần cùng mã `EVT-0390-4f857c key=order.paid` (157 byte và 165 byte). `PT4a-order.*`: `Nhan: EVT-0390-4f857c [order.paid] v1.0 - Thanh toan don hang (lan 1)` rồi `Bo qua trung lap: EVT-0390-4f857c` (vẫn ack để RabbitMQ xóa tin).<br>• **PT4b (16:54:57–16:54:58, đã comment khối `TryAdd`):** ảnh chụp khối `/* PT4b: tam thoi comment khoi chong trung EventId ... */` trong VS Code; publisher phát 2 lần cùng mã `EVT-0390-e8a9b1 key=order.paid`; subscriber xử lý **cả hai**: `Nhan: EVT-0390-e8a9b1 [order.paid] v1.0 - Thanh toan don hang (lan 1)` và `Nhan: EVT-0390-e8a9b1 [order.paid] v1.0 - Thanh toan don hang (lan 2 - TRUNG)`. Sau khi chụp đã bỏ comment (khôi phục code gốc, `git diff` sạch). | RabbitMQ giao ít nhất một lần (at-least-once), nên cùng một `EventId` có thể đến nhiều lần khi mất ack hoặc giao lại. Subscriber dùng `processedIds.TryAdd(evt.EventId, 0)` để nhận ra tin trùng và vẫn `BasicAckAsync` cho broker xóa tin. Không có `TryAdd`, cùng một sự kiện "thanh toán" bị xử lý 2 lần: trong hệ thống thật sẽ trừ tiền/cộng điểm/trừ tồn kho 2 lần → sai dữ liệu. Vì vậy bắt buộc phải làm subscriber idempotent (lưu `EventId` vào CSDL/Redis có TTL khi triển khai thật). | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

Ghi chú về PT4b: sau khi chụp PT4a, container RabbitMQ chạy lại sạch (khởi động lại từ Docker, exchange/queue tạo mới) nên mã sự kiện của PT4b (`EVT-0390-e8a9b1`) khác PT4a (`EVT-0390-4f857c`); subscriber tạo lại exchange `demo.events` và queue riêng trước khi publisher phát.

### Thí nghiệm bổ sung PubSubDemo (`P7-2`, `P7-3`)

| Mã | Thao tác | Kết quả thật |
|:---:|:---|:---|
| `P7-2` | Phát `-- v2` (thêm trường `Priority: "High"`) tới subscriber dùng `DemoEvent` cũ | **15:41:10:** phát `EVT-0390-7cb19c key=order.created (193 byte)`; `order.*` đọc bình thường: `Nhan: EVT-0390-7cb19c [order.created] v2.0 - Don hang moi (phien ban 2.0, co Priority)` (`JsonSerializer` bỏ qua trường lạ → tương thích tiến). |
| `P7-3` | Bật cửa sổ subscriber thứ hai cùng mẫu `order.*` | Sập ngay tại `Program.cs:line 37`: `OperationInterruptedException: code=405, text='RESOURCE_LOCKED - cannot obtain exclusive access to locked queue 'demo.subscriber.order.star' in vhost '/'.'` |

---

## 3. Kết quả kiểm thử `EventDrivenNotificationSystem/requests.http`

Kiểm tra thực tế (các dịch vụ chạy: `Submission.Api :5200`, `Notification.Api :5300`, `Grading.Worker`), ca 5 chụp trong `B6.png` lúc 16:37:

| Ca | Request | Mong đợi | Kết quả thật |
|:---:|:---|:---|:---|
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `200` — `Submission.Api (Bai 7) [dtc245200390] dang chay.` |
| 2 | `GET http://localhost:5300/` | `200`, có MSSV | `200` — `{"service":"Notification.Api","student":"dtc245200390","status":"running"}` |
| 3 | `POST http://localhost:5200/api/submissions` | `202 Processing`, `submissionId = 39001` | `202` — `{"submissionId":39001,"status":"Processing","statusUrl":"/api/submissions/39001"}`. Gửi thêm 3 lần nữa cho `39002`, `39003` (PT2) và `39004` (PT3) |
| 4 | `GET http://localhost:5200/api/submissions/39001` | `200 Processing` | `200` — `{"submissionId":39001,"status":"Processing"}` |
| 5 | `GET http://localhost:5300/api/submissions/39001/notifications` | `200 Graded` | `200` — `{"submissionId":39001,"studentId":"dtc245200390","score":8,"status":"Graded","gradedAt":"2026-12-24T08:17:07.9032267+00:00"}` (ảnh `B6.png`) |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | `404` | `404 Not Found` |
| 7 | `GET http://localhost:5200/api/submissions/99999` | `404` | `404 Not Found` |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | `400` | `400 Bad Request` |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | `200`, có `connectionId` | `200` — `connectionId: "d5BFgq_RUQOe-3CwmNb4Iw"`, 3 transport (`WebSockets`, `ServerSentEvents`, `LongPolling`) |

---

## 4. Ba câu giải thích (dùng số liệu thật của `dtc245200390`)

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?

- **Yêu cầu (Request)** là mệnh lệnh điểm–điểm (`"hãy làm"`), thường đồng bộ và bên gửi phải biết địa chỉ bên nhận (ví dụ `POST http://localhost:5200/api/submissions` trả `202` kèm mã `39001`).
- **Sự kiện (Event)** là thông báo về một sự thật đã xảy ra ở thì quá khứ (`"đã xảy ra"`), bắn và quên lên topic exchange, bên phát không biết có 0, 1 hay nhiều bên nhận (ví dụ `SubmissionGradedEvent` của bài `39001`, `score=8`, `gradedAt="2026-12-24T08:17:07.9032267+00:00"`, routing key `submission.graded`).
- **`Grading.Worker` không gọi HTTP tới `Notification.Api`** để tránh phụ thuộc chặt (tên/URL và thời gian chạy): khi cần thêm dịch vụ mới (như Analytics, kiểm tra đạo văn, gửi email), worker không phải sửa dòng code nào; đồng thời khi `Notification.Api` tạm tắt, worker vẫn chấm xong và sự kiện được giữ trong hàng đợi bền `edusubmit.notifications.submission-graded` (PT2a: Ready 2, Consumers 0). Cũng nhờ tách biệt này nên `GET /api/submissions/39001` trên `Submission.Api` vẫn trả `"Processing"` dù `Notification.Api` đã có `"Graded", score=8` (nhất quán cuối cùng).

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
- **Dẫn chứng `PT1` (16:48:51):** Phát `EVT-0390-26e414` với khóa 3 cấp `order.created.v2` → `demo.subscriber.order.star` (binding `order.*`) không nhận, trong khi `demo.subscriber.order.hash` (`order.#`) nhận bản sao `Nhan: EVT-0390-26e414 [order.created.v2] v1.0 - Su kien order.created.v2 #1`.

### Câu 3: Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn `PT4`.

- **Phát trước, ack sau:** nếu worker `ack` job trước rồi mới `publish` sự kiện `submission.graded` và bị sập ở giữa, job đã bị RabbitMQ xóa khỏi `edusubmit.grading.jobs` → **mất kết quả chấm** ("chấm rồi mà không ai biết"). Ngược lại, khi `publish` trước rồi mới `BasicAckAsync` (như trong `Grading.Worker/Program.cs`), nếu sập ở giữa thì job quay lại hàng đợi để chấm lại và phát lại — chấp nhận **có thể trùng** thay vì **có thể mất**. Ở phía nhận, `Notification.Api` cũng lưu + đẩy SignalR xong mới `BasicAckAsync`.
- **Nghĩa vụ của subscriber với at-least-once:** vì có thể nhận trùng sự kiện (do worker sập trước khi ack, mất mạng làm rơi ack, hoặc broker khởi động lại), subscriber phải **idempotent** (chống xử lý trùng theo `EventId`), lưu vết `EventId` đã xử lý, bỏ qua tin lặp lại nhưng **vẫn gửi `BasicAckAsync`** để RabbitMQ xóa tin đó khỏi hàng đợi. (Bản demo dùng `ConcurrentDictionary` trong RAM nên mất khi tắt tiến trình; hệ thống thật lưu vào CSDL/Redis có TTL.)
- **Dẫn chứng `PT4` (16:50 và 16:55):**
  - **PT4a (16:50:41, giữ khối `TryAdd`):** phát 2 lần `EVT-0390-4f857c` (`order.paid`) → subscriber chỉ xử lý lần 1 (`Nhan: ... - Thanh toan don hang (lan 1)`) và bỏ qua lần 2 (`Bo qua trung lap: EVT-0390-4f857c`).
  - **PT4b (16:54:57, comment khối `TryAdd`):** phát 2 lần `EVT-0390-e8a9b1` (`order.paid`) → subscriber xử lý cả 2 lần (`... (lan 1)` và `... (lan 2 - TRUNG)`). Trong hệ thống thật, xử lý trùng sự kiện thanh toán hay cộng điểm sẽ gây sai lệch dữ liệu nghiêm trọng.

---

## 5. Cấu trúc thư mục & Git

- `PubSubDemo/`: `EventContracts`, `EventPublisher`, `EventSubscriber` (`StudentInfo.Mssv = "dtc245200390"`).
- `EventDrivenNotificationSystem/`: `EduSubmit.Contracts` (`StudentInfo.Mssv = "dtc245200390"`, `SubmissionIdBase = 39000`), `Submission.Api` (`:5200`), `Grading.Worker`, `Notification.Api` (`:5300`), `Submission.RealtimeClient`, `requests.http` (9 ca).
- `anh/`: đủ 10 ảnh — `B1.png`, `B2.png`, `B3.png`, `B4.png`, `B5.png`, `B6.png`, `PT1.png`, `PT2a.png`, `PT2b.png`, `PT3.png`, `PT4a.png`, `PT4b.png` (12 tệp).
- Không theo dõi `bin/` hay `obj/` trong git (đã kiểm tra `git ls-files`).
- Lịch sử commit trên nhánh `main` (theo từng bước): B0–B1 (`c539242`), P1 (`4249095`), P2 (`b1917a1`), P3 (`e4c8dda`), P4–P5 (`2c7540f`), E1 (`6f6dcbc`), E2 (`466031e`), E3 (`ca5585d`), E4 (`d5cc60f`), R1 README (`1421772`), và commit cuối bổ sung ảnh `B4`–`B6` + `PT1`–`PT4b` + cập nhật README (đạt 11 commit, vượt mốc tối thiểu 8 commit).

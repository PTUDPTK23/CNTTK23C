# Bài 7 – Hoàn thiện luồng hệ thống với Event-Driven & Pub/Sub (RabbitMQ + SignalR)

- **Họ và tên:** Hoàng Anh Tú
- **MSSV:** `dtc245200321` (4 số cuối: `0321`)
- **Node RabbitMQ:** `rabbit@rmq-dtc245200321` (`http://localhost:15672`)
- **Mã bài nộp bắt đầu:** `0321 × 100 + 1 = 32101`
- **Tiền tố mã sự kiện:** `EVT-0321-...`
- **Tiền tố log:** `[dtc245200321]`

---

## 1. Cấu trúc thư mục

```text
Bai7/
├── PubSubDemo/                       (EventContracts, EventPublisher, EventSubscriber)
├── EventDrivenNotificationSystem/
│   ├── src/                          (EduSubmit.Contracts, Submission.Api, Grading.Worker,
│   │                                  Notification.Api, Submission.RealtimeClient, Analytics.Worker)
│   └── requests.http                 (9 ca kiểm thử HTTP có # Mong đợi)
├── anh/                              (B1–B7, PT1–PT4a/b, CD1 — không bin/ obj/)
└── README.md
```

---

## 2. Bảng ảnh các bước (B1–B7 & CD1)

| Ảnh | Nội dung | Dấu hiệu chính chủ | Minh chứng |
| --- | --- | --- | --- |
| **B1** | Bước 0: `docker run --hostname rmq-dtc245200321` + trang Overview RabbitMQ | `rabbit@rmq-dtc245200321` | ![B1](anh/B1.png) |
| **B2** | PubSubDemo chạy 4 cửa sổ: `order.*` (3), `user.*` (2), `#` (5), publisher (5) | `EVT-0321-91abb8`, `[dtc245200321]` | ![B2](anh/B2.png) |
| **B3** | Tab Exchanges → `demo.events` → bảng `Bindings` 3 dòng (`#`, `order.*`, `user.*`) | `rabbit@rmq-dtc245200321` | ![B3](anh/B3.png) |
| **B4** | EduSubmit 7.3 chạy 4 cửa sổ: client nhận SignalR sau ~2 giây (`16:10:53 → 16:10:55`, `score=8`) | Mã bài nộp `32101`, `[dtc245200321]` | ![B4](anh/B4.png) |
| **B5** | Tab Connections: `Notification.Api-dtc245200321`, `Grading.Worker-dtc245200321` | Tên kết nối + `rabbit@rmq-dtc245200321` | ![B5](anh/B5.png) |
| **B6** | `requests.http` (9 ca) + phản hồi thực tế Ca 4 (`200 Processing`), Ca 5 (`200 Graded`, `score=8`) | `"submissionId":32101`, `"studentId":"dtc245200321"` | ![B6](anh/B6.png) |
| **B7** | **BT1 (cộng điểm):** `Analytics.Worker` nhận đủ `submission.received` (`da nhan 1, da cham 0`) và `submission.graded` (`da nhan 1, da cham 1`) | `"SubmissionId":32101`, `"StudentId":"dtc245200321"` | ![B7](anh/B7.png) |
| **CD1** | Ảnh chạy đúng toàn bộ luồng EduSubmit khép vòng | Mã bài nộp `32101`, `[dtc245200321]` | ![CD1](anh/CD1.png) |

---

## 3. Bảng 4 ca phá thử (PT1–PT4)

| # | Thao tác | Dự đoán (trước khi chạy) | Kết quả thực tế | Giải thích vì sao | Ảnh minh chứng |
| --- | --- | --- | --- | --- | --- |
| **PT1** | PubSubDemo: đang chạy `order.*`, bật thêm `order.#`, phát khóa 3 cấp `order.created.v2` | `order.*` không nhận, `order.#` nhận | Đúng dự đoán: publisher phát `EVT-0321-6ca366 key=order.created.v2 (164 byte)`. Cửa sổ `order.#` in `Nhan: EVT-0321-6ca366 [order.created.v2]`; cửa sổ `order.*` không có dòng nào mới. | Trong topic exchange, `*` chỉ khớp **đúng 1 từ** giữa dấu chấm nên `order.*` chỉ nhận khóa 2 cấp. `order.created.v2` có 3 cấp nên bị bỏ qua âm thầm (không báo lỗi). Còn `#` khớp **0 hoặc nhiều từ** nên `order.#` vẫn nhận được. | ![PT1](anh/PT1.png) |
| **PT2** | EduSubmit: tắt `Notification.Api`, nộp 2 bài (`32102`, `32103`), mở tab Queues; sau đó bật lại `Notification.Api` | Nghĩ rằng sự kiện sẽ bị mất khi `Notification.Api` tắt | `Grading.Worker` vẫn chấm xong `32102` (`score=6`, `08:27:23`) và `32103` (`score=6`, `08:27:25`) không lỗi. Tab Queues hiện `edusubmit.notifications.submission-graded` **`Ready 2`, `Total 2`**. Khi bật lại `Notification.Api` (`08:27:36`), dịch vụ nhận đủ cả `32102` và `32103`. | Vì hàng đợi `edusubmit.notifications.submission-graded` khai báo `durable: true, exclusive: false, autoDelete: false` và đã bind vào `edusubmit.submission.events` từ trước, nên RabbitMQ giữ sự kiện chờ thay vì xóa như hàng đợi tạm ở `PubSubDemo`. Đây là tách rời theo thời gian (temporal decoupling). | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| **PT3** | Sửa tạm `Grading.Worker`: `routingKey: "submission.grade"` (thiếu chữ `d`), chạy lại worker + client | Client không nhận được điểm và báo quá thời gian | Worker vẫn chấm `32101` (`score=8`, `08:28:25`) và **in không có lỗi** (`Da phat event submission.graded.` vì log ghi chuỗi cứng). `Notification.Api` không nhận được sự kiện nào. Sau 15 giây, client in `Qua thoi gian cho thong bao SubmissionGraded.`. Đã khôi phục lại `MessagingNames.SubmissionGradedRoutingKey` ngay sau khi chụp. | Không có binding nào khớp `submission.grade` và `mandatory: false` nên exchange lặng lẽ hủy bỏ sự kiện mà không báo lỗi cho publisher. Đây là cái giá "khó lần theo lỗi" của EDA; cách phòng tránh là luôn dùng hằng số chung trong `EduSubmit.Contracts`. | ![PT3](anh/PT3.png) |
| **PT4** | PubSubDemo: bật `order.*`, phát `-- dup` (2 lần cùng `EventId`) khi **có** khối `TryAdd` và khi **comment bỏ** khối `TryAdd` | Có `TryAdd` chỉ xử lý 1 lần; bỏ `TryAdd` sẽ xử lý 2 lần | **PT4a (có `TryAdd`):** publisher phát `EVT-0321-f83ed3` 2 lần (`08:36:39`), subscriber `Nhan` đúng 1 lần (`lan 1`) rồi in `Bo qua trung lap: EVT-0321-f83ed3`.<br>**PT4b (bỏ `TryAdd`):** publisher phát `EVT-0321-a7ab48` 2 lần (`08:37:00`), subscriber xử lý **cả 2 lần** (`lan 1` và `lan 2 - TRUNG`). Đã khôi phục khối `TryAdd` ngay sau khi chụp. | RabbitMQ giao tin theo cơ chế **at-least-once** nên tin có thể bị giao lại (mất ack, restart broker). Nếu subscriber không tự chống trùng (idempotent) bằng `EventId`, trong thực tế một sự kiện như "đã thanh toán" có thể bị trừ tiền hoặc gửi thông báo hai lần. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 4. Kết quả kiểm thử `requests.http` (9 ca)

Tệp kiểm thử: [`EventDrivenNotificationSystem/requests.http`](EventDrivenNotificationSystem/requests.http)

| # | Request | Mong đợi | Kết quả thực tế | Đánh giá |
| --- | --- | --- | --- | --- |
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `Submission.Api (Bai 7) [dtc245200321] dang chay.` | ĐẠT |
| 2 | `GET http://localhost:5300/` | `200`, có MSSV | `{"service":"Notification.Api","student":"dtc245200321","status":"running"}` | ĐẠT |
| 3 | `POST http://localhost:5200/api/submissions` | `202 Processing` | `{"submissionId":32101,"status":"Processing","statusUrl":"/api/submissions/32101"}` | ĐẠT |
| 4 | `GET http://localhost:5200/api/submissions/32101` | `200 Processing` | `{"submissionId":32101,"status":"Processing"}` | ĐẠT |
| 5 | `GET http://localhost:5300/api/submissions/32101/notifications` | `200 Graded + score` | `{"submissionId":32101,"studentId":"dtc245200321","score":8,"status":"Graded","gradedAt":"2026-12-26T01:27:02.0777176+00:00"}` | ĐẠT |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | `404` | `404 Not Found` | ĐẠT |
| 7 | `GET http://localhost:5200/api/submissions/99999` | `404` | `404 Not Found` | ĐẠT |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | `400` | `400 Bad Request` | ĐẠT |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | `200` | `200 OK` (có `connectionId` và 3 transport: WebSockets, SSE, LongPolling) | ĐẠT |

---

## 5. Ba câu giải thích (dùng số liệu thực tế của `dtc245200321`)

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP? Vẽ luồng với mã bài nộp thật.

- **Khác biệt chính:**
  - **Yêu cầu (Request)** là mệnh lệnh điểm–điểm (1–1), đồng bộ, bên gửi phải biết URL/địa chỉ bên nhận và chờ phản hồi (ví dụ: `POST :5200/api/submissions` trả `202` với mã `32101`, hoặc `GET :5200/api/submissions/32101` trả `Processing`).
  - **Sự kiện (Event)** là một sự thật **đã xảy ra** (viết thì quá khứ: `SubmissionGraded`, routing key `submission.graded`), một–nhiều (1–N), bất đồng bộ, bắn-và-quên; bên phát chỉ gửi vào exchange mà **không biết** ai đang lắng nghe (0, 1 hay nhiều dịch vụ).
- **Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?**
  - Nếu gọi HTTP trực tiếp, worker bị phụ thuộc chặt vào địa chỉ và trạng thái sống/chết của `Notification.Api` (khi `Notification.Api` tắt ở PT2, worker sẽ lỗi hoặc phải tự retry).
  - Ngoài ra, mỗi lần thêm dịch vụ mới (như `Analytics.Worker` ở **BT1** — nhận đủ `submission.received` và `submission.graded` cho bài `32101`), nếu dùng HTTP ta phải sửa `Grading.Worker`; còn dùng pub/sub thì **sửa 0 dòng** ở `Grading.Worker` và `Notification.Api`.
- **Luồng thực tế trên máy của em (`dtc245200321`, mã bài `32101`):**

```text
RealtimeClient
   │  (1) POST http://localhost:5200/api/submissions  (REST -> 202 Processing, submissionId=32101)
   ▼
Submission.Api (:5200)
   │  (2) Publish job -> queue: edusubmit.grading.jobs   (Bài 6: point-to-point, 1 worker)
   ▼
Grading.Worker
   │  (3) Chấm ~2 giây (16:10:53 -> 16:10:55): score=8
   │  (4) Publish event (key: submission.graded) -> exchange: edusubmit.submission.events (topic)
   ▼
   ├──► queue: edusubmit.notifications.submission-graded (durable)
   │        ▼
   │    Notification.Api (:5300) -> lưu kho + đẩy SignalR nhóm "submission:32101"
   │        ▼
   │    RealtimeClient nhận: "SignalR: submission 32101 da cham xong, score=8" (16:10:55)
   │
   └──► queue: edusubmit.analytics.submission-events (BT1, bind submission.received & submission.graded)
            ▼
        Analytics.Worker -> "da nhan 1 bai, da cham 1 bai" (08:36:09 -> 08:36:11)
```

---

### Câu 2: Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.

- **Bài 6 (hàng đợi công việc — competing consumers):** Nhiều worker đọc **chung 1 hàng đợi** (`edusubmit.grading.jobs`) để **chia việc** — mỗi job chỉ được giao cho đúng 1 worker để tránh chấm trùng một bài nộp.
- **Bài 7 (pub/sub — fan-out qua topic exchange):** Mỗi dịch vụ subscriber phải tạo **1 hàng đợi riêng** và bind vào exchange theo pattern mình quan tâm, nhờ đó RabbitMQ **chép bản sao** sự kiện tới tất cả hàng đợi khớp mẫu (không tranh nhau mất tin). Nếu hai dịch vụ dùng chung tên hàng đợi, mỗi dịch vụ chỉ nhận một phần sự kiện (lỗi thiết kế).
- **Dẫn chứng B2:** Khi `EventPublisher` phát **5 sự kiện** một lần (`EVT-0321-91abb8`, `8bf197`, `839899`, `6df7c6`, `44815f`):
  - `demo.subscriber.order.star` (bind `order.*`) nhận **3 bản** (`order.created`, `order.paid`, `order.shipped`).
  - `demo.subscriber.user.star` (bind `user.*`) nhận **2 bản** (`user.registered`, `user.updated`).
  - `demo.subscriber.hash` (bind `#`) nhận **đủ 5 bản** — cùng `EventId` với hai subscriber trên (chứng tỏ RabbitMQ **chép bản sao**, không chia).
- **Dẫn chứng PT1:** Khi thêm subscriber thứ tư `demo.subscriber.order.hash` (bind `order.#`) và phát khóa 3 cấp `EVT-0321-6ca366 [order.created.v2]`, chỉ `order.#` nhận được, còn `order.*` không nhận (vì `*` khớp đúng 1 từ, `#` khớp 0 hoặc nhiều từ). Nếu các subscriber dùng chung hàng đợi, ta không thể định tuyến theo từng mẫu riêng biệt như vậy.

---

### Câu 3: Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.

- **So sánh hai thứ tự:**
  - **Đúng (`publish → ack`):** `Grading.Worker` chấm bài `32101`, gọi `PublishGradedEventAsync(...)` phát `submission.graded` **trước**, sau đó mới gọi `BasicAckAsync(...)`. Nếu worker sập ở giữa hai bước này, job vẫn còn trong `edusubmit.grading.jobs` và sẽ được giao lại để chấm lại & phát lại — kết quả **không bao giờ bị mất** (chỉ có nguy cơ trùng sự kiện).
  - **Sai (`ack → publish`):** Nếu ack job trước rồi sập trước khi phát sự kiện, RabbitMQ đã xóa job vĩnh viễn → mất hẳn kết quả ("chấm rồi nhưng không ai biết").
- **RabbitMQ giao "ít nhất một lần" (at-least-once) → subscriber phải làm gì?**
  - Vì sự kiện có thể đến nhiều hơn 1 lần (do worker sập trước ack, mất gói ack qua mạng hoặc broker khởi động lại), subscriber **bắt buộc phải xử lý lũy đẳng (idempotent)**: lưu các `EventId` đã xử lý (trong bài dùng `ConcurrentDictionary<string, byte>`, hệ thống thực tế dùng CSDL hoặc Redis có TTL). Khi gặp lại `EventId` cũ thì bỏ qua nghiệp vụ nhưng **vẫn gọi `BasicAckAsync`** để RabbitMQ xóa tin trùng khỏi hàng đợi.
- **Dẫn chứng PT4:**
  - Ở **PT4a** (có `processedIds.TryAdd(evt.EventId, 0)`): cùng mã `EVT-0321-f83ed3` phát 2 lần lúc `08:36:39` nhưng `order.*` chỉ xử lý **1 lần** (`lan 1`), lần thứ 2 in `Bo qua trung lap: EVT-0321-f83ed3` rồi ack bỏ qua.
  - Ở **PT4b** (bỏ khối `TryAdd`): cùng mã `EVT-0321-a7ab48` phát 2 lần lúc `08:37:00` bị `order.*` xử lý **cả 2 lần** (`lan 1` và `lan 2 - TRUNG`). Điều này chứng minh chọn "có thể trùng" (`publish → ack`) kết hợp idempotency phía subscriber an toàn hơn hẳn nguy cơ mất dữ liệu.

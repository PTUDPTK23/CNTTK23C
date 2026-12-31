# Bài 7: Kiến trúc hướng sự kiện (Event-driven) và Pub/Sub với RabbitMQ

- **Sinh viên:** Nguyễn Thành Long
- **MSSV:** `dtc245200171`
- **Nhánh Git:** `bai7`
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục
- `PubSubDemo/`: Solution minh họa Phần 2 (`EventContracts`, `EventPublisher`, `EventSubscriber`) — một publisher phát vào topic exchange `demo.events`, nhiều subscriber tạo hàng đợi riêng bind theo mẫu `order.*`, `user.*`, `#`, `order.#`.
- `EventDrivenNotificationSystem/`: Solution EduSubmit Phần 3 (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Api`, `Submission.RealtimeClient`, `Analytics.Worker` cho BT1, `requests.http`). Mã bài nộp bắt đầu từ `17101` (`0171 * 100 + 1`).
- `anh/`: 13 ảnh minh chứng chụp đầy đủ thao tác, kết quả thật, dấu hiệu chính chủ (`dtc245200171`, `rabbit@rmq-dtc245200171`, `EVT-0171-...`, `17101`–`17105`), mã commit ngắn (`7ad857a`) và thời gian chạy.

---

## 2. Ảnh minh chứng từng bước (B1–B7)

| Bước | Nội dung | Dấu hiệu chính chủ | Ảnh |
|---|---|---|---|
| **B1** | Khởi động RabbitMQ Docker với `--hostname rmq-dtc245200171` và mở trang Overview | `Node name: rabbit@rmq-dtc245200171`, `TIME: 2026-12-24 20:43:28`, đường dẫn `dtc245200171\Bai7` | ![B1](anh/B1.png) |
| **B2** | Chạy 4 cửa sổ `PubSubDemo`: `EventPublisher` phát 5 sự kiện; `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 | Log `[dtc245200171]` và các mã `EVT-0171-d53120`, `EVT-0171-930562`, `EVT-0171-8d682e`, `EVT-0171-70a0d5`, `EVT-0171-15df40` | ![B2](anh/B2.png) |
| **B3** | Trang quản trị RabbitMQ `Exchanges -> demo.events -> Bindings` hiển thị đủ 3 hàng đợi đang bind | `Cluster rabbit@rmq-dtc245200171`, 3 binding (`#`, `order.*`, `user.*`), đường dẫn `dtc245200171` | ![B3](anh/B3.png) |
| **B4** | Chạy 4 tiến trình `EventDrivenNotificationSystem` end-to-end: nộp `17101`, worker chấm và phát `submission.graded`, `Notification.Api` đẩy SignalR về client | `[dtc245200171]`, client nhận `SignalR: submission 17101 da cham xong, score=8` (`20:46:28` → `20:46:30`) | ![B4](anh/B4.png) |
| **B5** | Trang quản trị RabbitMQ tab `Connections` kiểm tra các kết nối đang mở | `Grading.Worker-dtc245200171`, `Analytics.Worker-dtc245200171`, `Notification.Api-dtc245200171` và `rabbit@rmq-dtc245200171` | ![B5](anh/B5.png) |
| **B6** | Kiểm thử đủ 9 ca trong `requests.http` | Ca 1–2 `200` (`dtc245200171`), Ca 3 `202` (`17102`), Ca 4 `200 Processing` (`17101`), Ca 5 `200 Graded score=8`, Ca 6–7 `404`, Ca 8 `400`, Ca 9 `200` SignalR negotiate | ![B6](anh/B6.png) |
| **B7 (BT1)** | Chạy `Analytics.Worker` nghe đồng thời `submission.received` và `submission.graded` không cần sửa worker/notification | `submission.received` (`17101`) → `da nhan 1 bai, da cham 0 bai`; `submission.graded` → `da nhan 1 bai, da cham 1 bai` | ![B7](anh/B7.png) |

---

## 3. Bảng Phá thử (PT1–PT4)

| Ca | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1** | `PubSubDemo`: giữ `order.*`, bật thêm `EventSubscriber -- "order.#"`, rồi chạy `EventPublisher -- order.created.v2` | `order.*` sẽ không nhận vì `order.created.v2` có 3 từ; `order.#` (và `#`) sẽ nhận | `EventPublisher` phát `EVT-0171-b13d39 key=order.created.v2`; cửa sổ `order.#` in `Nhan: EVT-0171-b13d39 [order.created.v2]`; cửa sổ `order.*` không có dòng mới | Trong topic exchange, `*` chỉ khớp đúng **1 từ** nên `order.*` chỉ khớp khóa 2 cấp; `#` khớp **0 hoặc nhiều từ** nên `order.#` khớp được khóa 3 cấp `order.created.v2`. Đổi cấu trúc routing key mà không đồng bộ mẫu bind sẽ làm subscriber cũ mất tin âm thầm | ![PT1](anh/PT1.png) |
| **PT2** | Tắt `Notification.Api`, gửi 2 bài nộp mới qua `POST :5200/api/submissions`, chờ `Grading.Worker` chấm xong rồi bật lại `Notification.Api` | Worker vẫn chấm bình thường và phát sự kiện; vì hàng đợi `edusubmit.notifications.submission-graded` là `durable: true, autoDelete: false` nên 2 sự kiện nằm chờ ở `Ready = 2`, bật lại `Notification.Api` sẽ nhận đủ cả 2 | Lúc tắt `Notification.Api`: `Grading.Worker` chấm xong `17103` và `17104` (`score=6`), tab `Queues` hiện `edusubmit.notifications.submission-graded` có `Ready = 2, Consumers = 0`. Khi bật lại `Notification.Api`: tự động nhận đủ `submission 17103` và `submission 17104`, tab `Queues` về `Ready = 0` | Nhờ hàng đợi bền (`durable: true`, `exclusive: false`, `autoDelete: false`) đã được khai báo và bind sẵn từ trước, exchange vẫn chuyển bản sao sự kiện vào hàng đợi ngay cả khi dịch vụ tiêu thụ tạm tắt — khác với hàng đợi tạm (`exclusive: true, autoDelete: true`) ở `PubSubDemo` | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) |
| **PT3** | Sửa tạm `Grading.Worker` phát với `routingKey: "submission.grade"` (thiếu chữ `d`), chạy lại worker và `Submission.RealtimeClient` | Worker vẫn publish không báo lỗi (`mandatory: false`), nhưng không binding nào khớp nên `Notification.Api` không nhận được sự kiện và client sẽ hết 15 giây chờ | `Grading.Worker` chấm `17105` (`score=8`) và vẫn in `Da phat event submission.graded.`; `Notification.Api` chỉ ghi nhận client theo dõi `submission:17105` mà không nhận sự kiện; client hết giờ in `Qua thoi gian cho thong bao SubmissionGraded.` | Với `mandatory: false`, RabbitMQ lặng lẽ bỏ qua thông điệp khi không có binding nào khớp `submission.grade`. Đây là cái giá về gỡ lỗi của EDA (lỗi im lặng nếu gõ chuỗi tay thay vì dùng hằng số chung trong `EduSubmit.Contracts`) | ![PT3](anh/PT3.png) |
| **PT4** | `PubSubDemo`: chạy `order.*` với `EventPublisher -- dup` khi có khối `processedIds.TryAdd(...)` (PT4a), sau đó tạm comment khối kiểm tra trùng lặp và phát `-- dup` lần nữa (PT4b) | Lần có `TryAdd`: chỉ xử lý sự kiện lần 1, lần 2 bỏ qua trùng lặp và vẫn ack; lần bỏ `TryAdd`: xử lý trùng lặp cả 2 lần cho cùng một `EventId` | **PT4a**: phát `EVT-0171-8de8f4` 2 lần → `order.*` nhận lần 1, lần 2 in `Bo qua trung lap: EVT-0171-8de8f4`. **PT4b**: phát `EVT-0171-0c0bb5` 2 lần → `order.*` xử lý cả `lan 1` và `lan 2 - TRUNG` | RabbitMQ đảm bảo giao ít nhất một lần (*at-least-once*): khi mạng lỗi hoặc worker sập trước khi ack, sự kiện có thể bị giao lại. Subscriber cần lưu `EventId` đã xử lý để bỏ qua bản trùng (idempotency) và **vẫn gọi `BasicAckAsync`** để broker xóa tin khỏi hàng đợi | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |

---

## 4. Trả lời 3 câu giải thích trọng tâm

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?
- **Yêu cầu (Request)** là mệnh lệnh hướng tới một đích cụ thể (biết URL/endpoint hoặc tên hàng đợi đích), mang tính chủ động hỏi–đáp (ví dụ `POST /api/submissions` → chờ `202`, `GET /api/assignments` → chờ `200`).
- **Sự kiện (Event)** là thông báo về một sự thật **đã xảy ra** (đặt tên thì quá khứ như `SubmissionGraded`, `OrderPaid`), phát một chiều lên exchange (*fire-and-forget*), bên phát không biết có bao nhiêu bên đang nghe (0, 1 hay nhiều).
- **`Grading.Worker` không gọi HTTP tới `Notification.Api`** để tránh phụ thuộc chặt: nếu gọi trực tiếp `POST http://localhost:5300/...`, worker phải biết địa chỉ `Notification.Api`, sẽ lỗi khi `Notification.Api` tạm tắt (như PT2), và mỗi khi thêm dịch vụ mới (`Analytics.Worker`, kiểm tra đạo văn, gửi email) lại phải sửa code của `Grading.Worker`.
- **Luồng thực tế đo được trên mã bài nộp `17101`** (ảnh `B4.png`):
  ```text
  Submission.RealtimeClient --(1. POST /api/submissions :5200)--> Submission.Api (202 Processing, id=17101, 20:46:28)
        |                                                               |
        |                                            (2. job -> queue edusubmit.grading.jobs)
        |                                                               v
        |                                                        Grading.Worker (chấm 2s -> score=8)
        |                                                               |
        |                                    (3. publish submission.graded -> edusubmit.submission.events)
        |                                           /                                       \
        |                     (queue notifications.submission-graded)              (queue analytics.submission-events)
        |                                         v                                           v
        |<--(4. SignalR SubmissionGraded)-- Notification.Api (20:46:30)                Analytics.Worker (B7)
  ```

### Câu 2: Vì sao mỗi subscriber một hàng đợi riêng? So sánh với Bài 6 (dẫn chứng B2 và PT1)
- **Bài 6 (Work Queue / Competing Consumers)**: Nhiều `Grading.Worker` cùng lắng nghe **một hàng đợi chung** (`edusubmit.grading.jobs`). RabbitMQ **chia việc** để mỗi bài chỉ giao cho **đúng 1 worker** chấm, tránh chấm trùng.
- **Bài 7 (Pub/Sub)**: Mỗi dịch vụ subscriber tự tạo **một hàng đợi riêng** và bind vào topic exchange `demo.events` (hoặc `edusubmit.submission.events`). RabbitMQ **sao chép** sự kiện tới mọi hàng đợi có mẫu binding khớp.
- **Dẫn chứng từ kết quả chạy thật**:
  - Ở **B2 (`B2.png`)**: `EventPublisher` phát đúng 5 sự kiện (`EVT-0171-d53120` → `EVT-0171-15df40`), nhưng cùng lúc cả 3 subscriber đều nhận đủ phần của mình: `order.*` nhận 3, `user.*` nhận 2, và `#` nhận đủ cả 5 bản sao (cùng `EventId` với 2 cửa sổ kia).
  - Ở **PT1 (`PT1.png`)**: khi phát 1 sự kiện `EVT-0171-b13d39` với routing key 3 cấp `order.created.v2`, hàng đợi bind `order.#` nhận được bản sao còn hàng đợi bind `order.*` không nhận được.

### Câu 3: Vì sao worker phát sự kiện trước rồi mới `BasicAckAsync`? Cơ chế chống xử lý trùng của subscriber (dẫn chứng PT4)
- **Phát sự kiện trước, `ack` job sau**: Nếu worker `ack` job trước rồi mới phát sự kiện mà tiến trình bị tắt ở giữa, RabbitMQ đã xóa job khỏi `edusubmit.grading.jobs` và sự kiện `submission.graded` không bao giờ được phát → **mất kết quả vĩnh viễn**. Ngược lại, khi phát sự kiện trước rồi mới `BasicAckAsync`, nếu sập ở giữa thì job quay lại hàng đợi, được chấm lại và phát lại sự kiện (chọn rủi ro *có thể trùng* thay vì *có thể mất*, vì trùng xử lý được bằng idempotency).
- **Chống xử lý trùng ở subscriber**: Vì RabbitMQ bảo đảm giao **ít nhất một lần** (*at-least-once*), subscriber phải tự nhớ `EventId` đã xử lý (trong `PubSubDemo` dùng `ConcurrentDictionary<string, byte>` với `processedIds.TryAdd(evt.EventId, 0)`). Nếu gặp lại `EventId` cũ thì bỏ qua logic nghiệp vụ nhưng **vẫn phải gọi `BasicAckAsync`** để broker xóa thông điệp.
- **Dẫn chứng PT4 (`PT4a.png`, `PT4b.png`)**:
  - Ở **PT4a**: với cùng mã `EVT-0171-8de8f4` phát 2 lần, subscriber chỉ xử lý lần đầu và in `Bo qua trung lap: EVT-0171-8de8f4` ở lần thứ hai.
  - Ở **PT4b**: khi tạm tắt kiểm tra `TryAdd`, subscriber xử lý trùng cả 2 lần cùng mã `EVT-0171-0c0bb5` (`lan 1` và `lan 2 - TRUNG`).

---

## 5. Bài tập mở rộng BT1 (`Analytics.Worker`)
- Đã thêm `SubmissionReceivedRoutingKey = "submission.received"`, `AnalyticsQueue = "edusubmit.analytics.submission-events"` và `SubmissionReceivedEvent` trong `EduSubmit.Contracts/Messages.cs`.
- `Submission.Api` sau khi đẩy job chấm bài sẽ phát thêm sự kiện `submission.received` lên exchange `edusubmit.submission.events` (API vẫn không biết `Analytics.Worker` tồn tại).
- `Analytics.Worker` tạo hàng đợi bền riêng `edusubmit.analytics.submission-events`, bind cả `submission.received` và `submission.graded` với **0 dòng sửa** ở `Grading.Worker` và `Notification.Api`. Kết quả ở `anh/B7.png`: với bài `17101`, `Analytics.Worker` đếm lần lượt `da nhan 1 bai, da cham 0 bai` → `da nhan 1 bai, da cham 1 bai`.

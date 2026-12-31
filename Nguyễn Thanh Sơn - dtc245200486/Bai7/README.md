# Bài 7: Lập trình hướng sự kiện và Pub/Sub với RabbitMQ

- **Sinh viên**: Nguyễn Thanh Sơn — `dtc245200486`
- **Container RabbitMQ**: `edusubmit-rabbitmq` (`--hostname rmq-dtc245200486` -> `rabbit@rmq-dtc245200486`)
- **Cấu trúc thư mục**:
  - `PubSubDemo/`: `EventContracts`, `EventPublisher`, `EventSubscriber`
  - `EventDrivenNotificationSystem/`: `EduSubmit.Contracts`, `Submission.Api` (`:5200`), `Grading.Worker`, `Notification.Api` (`:5300`), `Submission.RealtimeClient`, `Analytics.Worker` (BT1), `requests.http`
  - `anh/`: 13 ảnh minh chứng chụp thật (`B1`–`B7`, `PT1`, `PT2a/b`, `PT3`, `PT4a/b`)

---

## 1. Giải thích kiến trúc & cơ chế hoạt động

### 1.1. Vì sao tách `edusubmit.grading.jobs` (hàng đợi công việc) và `edusubmit.submission.events` (Topic Exchange sự kiện)?
- **`edusubmit.grading.jobs`** (Bài 6 — *work queue*): chứa **công việc (command)**. Mỗi bài nộp chỉ được phép giao cho **đúng một** `Grading.Worker` để chấm một lần, tránh chấm trùng lặp.
- **`edusubmit.submission.events`** (Bài 7 — *Topic Exchange*): phát **sự kiện (event)** như `submission.received` và `submission.graded`. Mỗi dịch vụ quan tâm (`Notification.Api`, `Analytics.Worker`) tự tạo **hàng đợi riêng** và *bind* theo mẫu (`submission.graded`, `submission.*`) để nhận **bản sao độc lập**, không tranh giành thông điệp với nhau.

### 1.2. Phân biệt `*` và `#` trong Topic Exchange & vì sao phát sự kiện TRƯỚC, `ack` job SAU
- **`*`** khớp **đúng 1 từ** phân tách bởi dấu `.` (ví dụ `order.*` khớp `order.created`, **không** khớp `order.created.v2`).
- **`#`** khớp **0 hoặc nhiều từ** (ví dụ `order.#` khớp cả `order.created` lẫn `order.created.v2`; `#` khớp mọi sự kiện).
- **`Grading.Worker` phát `submission.graded` TRƯỚC rồi mới `BasicAckAsync` job**: nếu worker sập ngay sau khi phát sự kiện nhưng trước khi `ack`, RabbitMQ giữ job và giao lại cho worker khác (*at-least-once*) thay vì làm mất kết quả chấm; các dịch vụ nhận dùng `EventId` / `SubmissionId` để chống xử lý trùng (*idempotency*).

### 1.3. Vì sao tắt `Notification.Api` vẫn không mất sự kiện & cơ chế đẩy realtime SignalR
- Hàng đợi `edusubmit.notifications.submission-graded` khai báo **`durable: true, exclusive: false, autoDelete: false`** và sự kiện phát với `Persistent = true`, nên khi `Notification.Api` tắt, RabbitMQ vẫn giữ nguyên sự kiện ở trạng thái `Ready` và tự động đẩy bù khi `Notification.Api` bật lại.
- Khi `Notification.Api` nhận sự kiện, `RabbitMqGradedEventSubscriber` lưu kết quả vào `NotificationStore`, đẩy thông báo `SubmissionGraded` qua `IHubContext<SubmissionHub>` tới đúng nhóm `submission:{SubmissionId}` (chỉ client gọi `WatchSubmission(id)` mới nhận) rồi mới `BasicAckAsync`.
- `Submission.Api` (`GET /api/submissions/{id}`) vẫn giữ `"Processing"` vì `Submission.Api` hoàn toàn không giao tiếp ngược với `Grading.Worker` hay `Notification.Api` (*decoupling*).

### 1.4. Bài tập cộng điểm BT1 — `Analytics.Worker`
- Thêm sự kiện `SubmissionReceivedEvent` (`submission.received`) do `Submission.Api` phát lên cùng exchange `edusubmit.submission.events` và tạo project `Analytics.Worker` bind hàng đợi bền `edusubmit.analytics.submissions` theo mẫu **`submission.*`**.
- `Analytics.Worker` tự động nhận cả `submission.received` và `submission.graded`, đếm số bài đã nhận, số bài đã chấm và tính điểm trung bình mà **không phải sửa** `Grading.Worker` hay `Notification.Api`.

---

## 2. Ảnh minh chứng chạy đúng (`B1`–`B7`)

- **B1 — RabbitMQ container `--hostname rmq-dtc245200486` & Management UI Overview (`rabbit@rmq-dtc245200486`)**:
  ![B1](anh/B1.png)
- **B2 — `PubSubDemo` 4 cửa sổ Terminal (`order.*` nhận 3, `user.*` nhận 2, `#` nhận 5, mã `EVT-0486-...`)**:
  ![B2](anh/B2.png)
- **B3 — Tab Exchanges -> `demo.events` -> Bindings (`#`, `order.*`, `user.*`)**:
  ![B3](anh/B3.png)
- **B4 — `EventDrivenNotificationSystem` 4 cửa sổ đầu-cuối (`48601` -> SignalR `score=8`)**:
  ![B4](anh/B4.png)
- **B5 — Tab Connections (`Grading.Worker-dtc245200486` & `Notification.Api-dtc245200486`)**:
  ![B5](anh/B5.png)
- **B6 — `requests.http` & phản hồi thực tế ca 5 (`200 OK`, `"status":"Graded"`)**:
  ![B6](anh/B6.png)
- **B7 — BT1 `Analytics.Worker` nhận đủ `submission.received` và `submission.graded` kèm thống kê**:
  ![B7](anh/B7.png)

---

## 3. Bảng phá thử (`PT1`–`PT4`, đã chạy thật & đối chiếu ảnh)

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích | Ảnh minh chứng |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | Chạy 2 subscriber `order.*` và `order.#`, sau đó chạy `EventPublisher -- order.created.v2` (3 cấp) | `order.*` không nhận được, chỉ `order.#` nhận | `order.*` không in gì; `order.#` nhận `[dtc245200486] Nhan: EVT-0486-263cb4 [order.created.v2] v1.0` | Ký tự `*` chỉ khớp **đúng 1 từ**, không khớp 2 từ `created.v2`; ký tự `#` khớp **0 hoặc nhiều từ** | ![PT1](anh/PT1.png) |
| **PT2** | Tắt `Notification.Api`, gửi ca 3 hai lần (`48601`, `48602`), kiểm tra tab Queues rồi bật lại `Notification.Api` | Hàng đợi bền của `Notification.Api` giữ `Ready = 2`; khi bật lại sẽ tự nhận bù cả 2 sự kiện | Khi tắt `Notification.Api`: `edusubmit.notifications.submission-graded` hiện **`Ready = 2, Consumers = 0`**. Bật lại: tự nhận bù ngay `48601` và `48602` (`score=8`) | Hàng đợi khai báo `durable: true, autoDelete: false` nên không mất sự kiện khi bên nhận tạm ngừng | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| **PT3** | Sửa tạm `Grading.Worker` thành `routingKey: "submission.grade"` (thiếu chữ `d`), chạy 4 dịch vụ và nộp bài qua `Submission.RealtimeClient` | `Grading.Worker` vẫn chấm xong nhưng exchange không khớp binding `submission.graded` nên `Notification.Api` im lặng, client quá giờ 15s | Worker chấm xong `48601` (`score=8`); `Notification.Api` không nhận được sự kiện; client sau 15s in `Qua thoi gian cho thong bao SubmissionGraded.` | Định tuyến ở Topic Exchange khớp chính xác từng ký tự; sai routing key khiến thông điệp bị hủy khi không có queue nào bind | ![PT3](anh/PT3.png) |
| **PT4** | Chạy `EventSubscriber -- order.*` rồi phát `EventPublisher -- dup` khi **còn** và khi **tạm comment** khối chống trùng `TryAdd` | Có `TryAdd`: chỉ xử lý 1 lần, lần 2 `Bo qua trung lap`. Comment `TryAdd`: xử lý trùng cả 2 lần | **PT4a** (có `TryAdd`): nhận `EVT-0486-7f8720` lần 1, lần 2 in `Bo qua trung lap`. **PT4b** (bỏ `TryAdd`): xử lý cả `(lan 1)` và `(lan 2 - TRUNG)` | RabbitMQ bảo đảm *at-least-once* nên có thể giao trùng; consumer phải kiểm tra `EventId` (*idempotency*) để không xử lý hai lần | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

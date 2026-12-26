# Bài 7: Event-driven và Pub/Sub

- **Họ và tên:** Cấn Văn Thái
- **MSSV:** `dtc245200867`
- **Lớp:** CNTTK23C
- **RabbitMQ Host:** `192.168.119.128` (`rabbit@rmq-dtc245200867`)

---

## 1. Bảng ảnh bắt buộc (B1–B6, B7)

| Ảnh | Nội dung | Kết quả chính chủ |
| :--- | :--- | :--- |
| `B1.png` | Bật RabbitMQ Docker mang MSSV | `rabbit@rmq-dtc245200867` |
| `B2.png` | `PubSubDemo` chạy 4 cửa sổ | `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 (`EVT-0867-...`) |
| `B3.png` | Trang quản trị RabbitMQ | Exchange `demo.events` (`topic`, `durable: true`), 3 bindings |
| `B4.png` | EduSubmit 7.3 chạy end-to-end | Bài `86701` → `score=8` qua SignalR lúc `15:10:41` |
| `B5.png` | Tab Connections RabbitMQ | `Grading.Worker-dtc245200867`, `Notification.Api-dtc245200867` |
| `B6.png` | Kiểm thử `requests.http` | Bài `86702` → `200`, `"status": "Graded"`, `"score": 8` |
| `B7.png` | Điểm cộng BT1 (`Audit.Subscriber`) | Nghe queue riêng `edusubmit.audit.submission-graded` |

![B1](Anh/B1.png)
![B2](Anh/B2.png)
![B3](Anh/B3.png)
![B4](Anh/B4.png)
![B5](Anh/B5.png)
![B6](Anh/B6.png)
![B7](Anh/B7.png)

---

## 2. Bảng ca phá thử (PT1–PT4)

| Ca | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
| :--- | :--- | :--- | :--- | :--- |
| **PT1** | Phát `order.created.v2` (3 từ): `order.*` **không nhận**, `order.#` và `#` **nhận được**. | Đúng như dự đoán: `order.*` không nhận, `order.#` và `#` nhận được `EVT-0867-349776` (`order.created.v2`). | Trên Topic Exchange, dấu `*` chỉ khớp **đúng 1 từ** phân tách bởi dấu chấm, còn `#` khớp **0 hoặc nhiều từ**. | ![PT1](Anh/PT1.png) |
| **PT2** | Tắt `Notification.Api`, nộp bài mới (`86703`): `Grading.Worker` vẫn chấm xong, sự kiện nằm chờ trong hàng đợi bền `edusubmit.notifications.submission-graded`. Bật lại thì nhận đủ. | **PT2a:** Queue có cờ `D`, `Ready = 1` (bài `86703`). **PT2b:** Bật lại `Notification.Api` tự nhận ngay sự kiện `86703` (`score=8`). | Queue được khai báo `durable: true` và đã bind sẵn vào exchange nên RabbitMQ giữ tin nhắn an toàn khi subscriber tạm ngưng. | ![PT2a](Anh/PT2a.png) ![PT2b](Anh/PT2b.png) |
| **PT3** | Sửa tạm `routingKey` ở `Grading.Worker` thành `"submission.grade"` (thiếu chữ `d`): worker vẫn in `Da phat event` (không lỗi), nhưng `Notification.Api` không nhận được, client bị timeout. | Worker vẫn chấm bài `86701` (`score=8`) và in `Da phat event submission.graded.` không báo lỗi; không có queue nào khớp `"submission.grade"` nên client in `Qua thoi gian cho thong bao SubmissionGraded.`. | RabbitMQ Topic Exchange không báo lỗi khi phát sự kiện sai routing key — nếu không có queue nào khớp binding, message sẽ bị âm thầm bỏ qua (drop). | ![PT3](Anh/PT3.png) |
| **PT4** | Phát trùng `EventId` (`EVT-0867-3c99a5`): bật `TryAdd` (**PT4a**) thì chỉ xử lý 1 lần; tắt `TryAdd` (**PT4b**) thì xử lý 2 lần. | **PT4a:** Bỏ qua bản trùng. **PT4b:** Cả `order.*` và `#` đều in `Nhan` **2 lần** cùng mã `EVT-0867-3c99a5`. | RabbitMQ giao tin theo cơ chế **at-least-once** nên tin có thể lặp lại; subscriber cần cài đặt **idempotent** (dùng `TryAdd` lưu `EventId`) để tránh xử lý trùng. | ![PT4a](Anh/PT4a.png) ![PT4b](Anh/PT4b.png) |

---

## 3. Ba câu giải thích (tiêu chí 3)

### Câu 1. Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?
- **Yêu cầu (Command/Request):** Ra lệnh cho một dịch vụ cụ thể làm một việc và chờ kết quả (ví dụ `POST /api/submissions` gửi bài chấm).
- **Sự kiện (Event):** Thông báo **việc đã xảy ra** trong quá khứ (`submission.graded`), bên phát không cần biết ai đang nghe.
- **Lý do không gọi HTTP trực tiếp:** Giúp **tách rời (loose coupling)** giữa `Grading.Worker` và `Notification.Api`. Nếu `Notification.Api` tắt (như ca **PT2**), worker không bị lỗi hay nghẽn; khi cần thêm subscriber mới (như `Audit.Subscriber` ở **BT1**), chỉ cần tạo queue riêng bind vào exchange mà không phải sửa code worker.
- **Luồng thực tế với mã bài `86701` (`B4.png`):**
  ```text
  Submission.RealtimeClient -> Submission.Api (POST /api/submissions -> 202, mã 86701)
    -> Queue edusubmit.grading.jobs
    -> Grading.Worker (chấm bài 86701, score=8)
    -> Exchange edusubmit.submission.events (routingKey: submission.graded)
    -> Queue edusubmit.notifications.submission-graded
    -> Notification.Api (đẩy SignalR nhóm submission:86701)
    -> Submission.RealtimeClient (nhận thông báo lúc 15:10:41: score=8)
  ```

### Câu 2. Vì sao mỗi subscriber một hàng đợi riêng? So sánh với Bài 6.
- **Bài 6 (Work Queue):** Nhiều worker dùng **chung 1 hàng đợi** (`edusubmit.grading.queue`) để **chia việc** theo kiểu Round-Robin (mỗi job chỉ giao cho **1** worker xử lý).
- **Bài 7 (Pub/Sub):** Mỗi subscriber tạo **1 hàng đợi riêng** bind vào exchange `demo.events` để exchange **sao chép (fan-out)** cùng một sự kiện đến mọi subscriber khớp pattern.
- **Dẫn chứng thực tế:**
  - **`B2.png`:** Publisher phát 5 sự kiện → `order.*` nhận **3**, `user.*` nhận **2**, `#` nhận đủ **5** (các tin được sao chép độc lập sang 3 queue).
  - **`PT1.png`:** Phát `order.created.v2` → `order.*` không nhận, còn `order.#` và `#` đều nhận được bản sao `EVT-0867-349776`.

### Câu 3. Vì sao worker phát sự kiện trước, ack job sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì?
- **Phát sự kiện trước, ack job sau:** Để đảm bảo **không mất dữ liệu**. Nếu worker ack job trước rồi mới crash trước khi kịp phát `submission.graded`, bài nộp coi như đã bị lấy khỏi queue nhưng kết quả sẽ không bao giờ được phát đi. Khi phát trước rồi mới ack, nếu worker sập trước lúc ack thì RabbitMQ sẽ giao lại job để chấm và phát lại sự kiện.
- **Cơ chế "ít nhất một lần" (at-least-once delivery):** Có thể khiến subscriber nhận cùng một `EventId` nhiều lần. Do đó, subscriber **bắt buộc phải xử lý lũy đẳng (idempotent)** bằng cách lưu các `EventId` đã xử lý (ví dụ `ConcurrentDictionary.TryAdd`) và bỏ qua bản trùng.
- **Dẫn chứng `PT4`:** Khi bật `TryAdd` (`PT4a`), bản trùng `EVT-0867-3c99a5` bị bỏ qua; khi tạm tắt `TryAdd` (`PT4b`), cả `order.*` và `#` đều xử lý **2 lần** cùng một sự kiện.

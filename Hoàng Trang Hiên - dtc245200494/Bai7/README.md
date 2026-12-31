# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Hoàng Trang Hiên
- **MSSV:** `dtc245200494`
- **RabbitMQ hostname:** `rabbit@rmq-dtc245200494`

> Lưu ý: Nếu giảng viên có cung cấp tệp `README-mau_Bai7.md`, hãy chép nội dung từ tệp mẫu đó thay vào tệp này.

---

## 1. Cấu trúc thư mục

- `PubSubDemo/` – Phần 2: Một bên phát, nhiều bên nhận (`order.*`, `user.*`, `#`)
- `EventDrivenNotificationSystem/` – Phần 3: EduSubmit 7.3 (chấm bài → phát sự kiện → SignalR)
- `anh/` – Ảnh minh chứng (`B1.png` – `B6.png`, `B7.png` nếu làm BT1, và `PT1.png` – `PT4b.png`)

---

## 2. Ảnh minh chứng (B1 – B7) & Nhật ký kiểm thử

### Bước 0 – Kiểm tra máy và bật RabbitMQ mang MSSV (`B1.png`)

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P0-1` | Trang Overview, góc phải trên | `rabbit@rmq-dtc245200494` | `rabbit@rmq-dtc245200494` | ĐẠT |
| `P0-2` | Tab Exchanges | Chỉ có các exchange mặc định `amq.*` và `(AMQP default)` | 7 exchange mặc định | ĐẠT |

![B1](anh/B1.png)

### Phần 2 – Bước 1: Tạo solution `PubSubDemo` và 3 project (`P1.png`)

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P1-1` | `dotnet build` | `0 Error(s)` | `0 Warning(s) 0 Error(s)` | ĐẠT |
| `P1-2` | Mở `PubSubDemo.slnx` | 3 dòng `<Project Path=...>` | Đúng 3 dòng (`EventContracts`, `EventPublisher`, `EventSubscriber`) | ĐẠT |

![P1](anh/P1.png)

### Phần 2 – Bước 2: Hợp đồng sự kiện và MSSV (`StudentInfo.cs`, `EventContracts.cs`)

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P2-1` | Chạy `EventPublisher` | 3 dòng, đầu dòng là MSSV của em | `[dtc245200494] Exchange se dung: demo.events` | ĐẠT |
| `P2-2` | Số routing key | `5` | `[dtc245200494] So routing key: 5` | ĐẠT |
| `P2-3` | Mã sự kiện | Có 4 số cuối MSSV (`0494`), 6 ký tự sau đổi mỗi lần chạy | `EVT-0494-2deb60`, `EVT-0494-e52808` | ĐẠT |

### Phần 2 – Bước 3: Publisher kết nối RabbitMQ và khai báo exchange

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P3-1` | `dotnet run --project src/EventPublisher` | In `Da khai bao exchange demo.events (topic)` | `[dtc245200494] Da khai bao exchange demo.events (topic). Nhan Enter de thoat...` | ĐẠT |
| `P3-2` | Trang quản trị, tab Exchanges | `demo.events`, Type `topic`, Features `D` (durable) | `demo.events`, `type=topic`, `durable=true` | ĐẠT |

![P3](anh/P3.jpg)

### Phần 2 – Bước 4: Publisher phát 5 sự kiện

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P4-1` | `dotnet run --project src/EventPublisher` | 5 dòng `Da phat`, mã `EVT-0494-…`, kết thúc `Xong. Publisher khong biet ai da nhan` | Phát đủ 5 sự kiện (`order.created`, `order.paid`, `order.shipped`, `user.registered`, `user.updated`), ví dụ `EVT-0494-c8bcd2` | ĐẠT |
| `P4-2` | Tab Queues | Không có hàng đợi `demo.subscriber.*` nào (chưa có subscriber) | 0 hàng đợi subscriber | ĐẠT |
| `P4-3` | 5 sự kiện vừa phát đi đâu? | Mất hẳn | Mất hẳn vì exchange không lưu tin, chưa có hàng đợi nào bind tới `demo.events` | ĐẠT |

![P4](anh/P4.jpg)

### Phần 2 – Bước 5: Subscriber tạo hàng đợi riêng và đăng ký theo mẫu (chưa nhận tin)

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P5-1` | Bật 2 subscriber (`order.*`, `#`) | Mỗi cửa sổ in tên hàng đợi riêng | `Queue: demo.subscriber.order.star`, `Queue: demo.subscriber.hash` | ĐẠT |
| `P5-2` | Exchanges → `demo.events` → Bindings | 2 dòng: `order.*`, `#` | `demo.subscriber.order.star (order.*)` và `demo.subscriber.hash (#)` | ĐẠT |
| `P5-3` | Chạy publisher, xem Queues | `order.star`: Ready 3 · `hash`: Ready 5 · Consumers 0 | `demo.subscriber.order.star`: Ready 3, Consumers 0 · `demo.subscriber.hash`: Ready 5, Consumers 0 | ĐẠT |
| `P5-4` | Enter ở 2 subscriber, xem lại Queues | 2 hàng đợi biến mất (`autoDelete`) | 0 hàng đợi subscriber | ĐẠT |

![P5](anh/P5.jpg)

### Phần 2 – Bước 6: Subscriber nhận tin và ack (`B2.png`, `B3.png`)

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P6-1` | Subscriber `order.*` | Nhận 3 (`order.created`, `order.paid`, `order.shipped`) | Nhận đủ 3 dòng (`EVT-0494-945400`, `EVT-0494-586e46`, `EVT-0494-ccdbef`) | ĐẠT |
| `P6-2` | Subscriber `user.*` | Nhận 2 (`user.registered`, `user.updated`) | Nhận đủ 2 dòng (`EVT-0494-713946`, `EVT-0494-9b8f4e`) | ĐẠT |
| `P6-3` | Subscriber `#` | Nhận 5 (tất cả sự kiện) | Nhận đủ 5 dòng | ĐẠT |
| `P6-4` | Cùng `EventId` giữa các subscriber | Cùng một sự kiện có cùng `EventId` ở `order.*` và `#` | `EVT-0494-945400` có ở cả `order.*` và `#` (exchange nhân bản) | ĐẠT |
| `P6-5` | Exchanges → `demo.events` → Bindings | 3 dòng: `#`, `order.*`, `user.*` | Đủ 3 dòng `demo.subscriber.hash`, `demo.subscriber.order.star`, `demo.subscriber.user.star` | ĐẠT |

#### B2 – 4 cửa sổ PubSubDemo (`order.*` nhận 3, `user.*` nhận 2, `#` nhận 5, publisher phát 5)
![B2](anh/B2.png)
#### B3 – Trang quản trị RabbitMQ (`demo.events` → 3 bindings `#`, `order.*`, `user.*`)
![B3](anh/B3.png)

### Phần 2 – Bước 7: Chống xử lý trùng và các chế độ phát

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `P7-1` | Phát `-- dup` | Lần 1 `Nhan`, lần 2 `Bo qua trung lap` cùng mã | `Nhan: EVT-0494-be47fc` rồi `Bo qua trung lap: EVT-0494-be47fc` | ĐẠT |
| `P7-2` | Phát `-- v2` | Subscriber cũ vẫn đọc được `v2.0`, bỏ qua trường lạ `Priority` | `Nhan: EVT-0494-ed2b6c [order.created] v2.0 - Don hang moi (phien ban 2.0, co Priority)` | ĐẠT |
| `P7-3` | Bật thêm subscriber `order.*` thứ hai | Sập với lỗi `RESOURCE_LOCKED` (`exclusive`) | `405 RESOURCE_LOCKED - cannot obtain exclusive access to locked queue 'demo.subscriber.order.star'` | ĐẠT |

### Phần 3 – Bước 1: Tạo solution `EventDrivenNotificationSystem` và 5 project

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `E1-1` | `dotnet build` | `0 Error(s)` | `0 Warning(s) 0 Error(s)` | ĐẠT |
| `E1-2` | Mở `EventDrivenNotificationSystem.slnx` | 5 dòng `<Project Path=...>` | Đủ 5 project (`EduSubmit.Contracts`, `Grading.Worker`, `Notification.Api`, `Submission.Api`, `Submission.RealtimeClient`) | ĐẠT |

### Phần 3 – Bước 2 → Bước 9: EduSubmit 7.3 (`B4.png`, `B5.png`, `B6.png`)

| Mã ca | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| `E2–E7` | Build & tích hợp API + Worker + Notification + SignalR | `0 Error`, `negotiate` trả `200`, binding `submission.graded` | `0 Warning(s) 0 Error(s)`, `POST /hubs/submissions/negotiate` → `200`, binding `edusubmit.notifications.submission-graded` | ĐẠT |
| `E8-1` | Máy khách nhận SignalR sau ~2 giây | `SignalR: submission 49401 da cham xong, score=8` | `16:49:33` nộp `49401` → `16:49:36` nhận `SignalR: submission 49401 da cham xong, score=8` | ĐẠT |
| `E8-2` | Mã bài nộp theo MSSV | `<4 số cuối>01` (`49401`) | `49401` | ĐẠT |
| `E8-3` | Tab Connections RabbitMQ | `Grading.Worker-dtc245200494`, `Notification.Api-dtc245200494` | Có đủ cả hai | ĐẠT |
| `E9` | 8 ca `requests.http` | Ca 1–5 (`200`/`202`), Ca 6–7 (`404`), Ca 8 (`400`) | Ca 1: `200`, Ca 2: `200`, Ca 3: `202`, Ca 4: `200 Processing`, Ca 5: `200 Graded score=8`, Ca 6: `404`, Ca 7: `404`, Ca 8: `400` | ĐẠT |
#### B4 – 4 cửa sổ EduSubmit 7.3 (`Submission.Api`, `Notification.Api`, `Grading.Worker`, `RealtimeClient` nhận SignalR `49401`, `score=8`)
![B4](anh/B4.png)

#### B5 – Trang quản trị RabbitMQ tab Connections (`Grading.Worker-dtc245200494`, `Notification.Api-dtc245200494`, `rabbit@rmq-dtc245200494`)
![B5](anh/B5.png)
#### B6 – VS Code `requests.http` và phản hồi Ca 5 (`200 OK`, `"submissionId": 49401`, `"status": "Graded"`, `"score": 8`)
![B6](anh/B6.png)
- **B7 (`anh/B7.png` – cộng điểm BT1):** `Analytics.Worker` nhận `submission.received` và `submission.graded`.

---

## 3. Phá thử PT1 – PT4

### PT1 – Wildcard `*` và `#` (`anh/PT1.png`)
- **Dự đoán trước khi chạy:** Với routing key 3 từ `order.created.v2`, subscriber `order.*` sẽ không nhận được vì `*` chỉ khớp đúng 1 từ sau `order.`, còn subscriber `order.#` sẽ nhận được vì `#` khớp 0 hoặc nhiều từ.
- **Kết quả thực tế:** Đúng như dự đoán — publisher phát `EVT-0494-c63c2a key=order.created.v2`, cửa sổ `order.#` in `Nhan: EVT-0494-c63c2a [order.created.v2]`, còn cửa sổ `order.*` không in dòng nhận nào.
- **Giải thích:** Trong topic exchange của RabbitMQ, các từ trong routing key được tách bằng dấu chấm (`.`). Ký tự `*` thay cho **đúng một từ**, nên `order.*` chỉ khớp khóa 2 từ (như `order.created`), không khớp khóa 3 từ (`order.created.v2`). Ký tự `#` thay cho **không hoặc nhiều từ**, nên `order.#` khớp cả `order`, `order.created` lẫn `order.created.v2`.

![PT1](anh/PT1.png)

### PT2 – Tắt `Notification.Api` khi worker đang chấm (`anh/PT2a.png`, `anh/PT2b.png`)
- **Dự đoán trước khi chạy:** Khi tắt `Notification.Api`, `Grading.Worker` vẫn chấm bài và phát sự kiện `submission.graded` bình thường không báo lỗi. Vì hàng đợi `edusubmit.notifications.submission-graded` là hàng đợi bền (`durable: true`, `autoDelete: false`) và đã bind sẵn vào exchange, 2 sự kiện sẽ nằm chờ trong hàng đợi (`Ready = 2`, `Consumers = 0`). Khi bật lại `Notification.Api`, dịch vụ sẽ tự nhận hết 2 sự kiện tồn và `Ready` trở về `0`.
- **Kết quả thực tế:**
  - Tắt `Notification.Api`, gửi Ca 3 hai lần (`49406`, `49407`): `Grading.Worker` chấm xong không lỗi; tab **Queues** hiện `edusubmit.notifications.submission-graded` (`Features: D`) có **`Ready = 2`**, **`Total = 2`** (`PT2a.png`).
  - Bật lại `Notification.Api` (`PT2b.png`): dịch vụ kết nối lại và tiêu thụ hết 2 sự kiện tồn, hàng đợi trở về `Ready = 0`, `Consumers = 1`.
- **Giải thích:** Khác với `P4-3` (phát sự kiện khi **chưa có hàng đợi nào bind** nên tin bị bỏ mất vì exchange không lưu tin), ở `PT2` hàng đợi `edusubmit.notifications.submission-graded` đã được tạo với `durable: true`, `autoDelete: false` và đã bind sẵn tới `edusubmit.submission.events`. Nhờ đó RabbitMQ giữ an toàn các sự kiện trong hàng đợi dù dịch vụ nhận tạm ngừng, đảm bảo tách rời (*decoupling*) và chịu lỗi giữa `Grading.Worker` và `Notification.Api`.

![PT2a](anh/PT2a.png)

![PT2b](anh/PT2b.png)

### PT3 – Sai routing key `submission.grade` (`anh/PT3.png`)
- **Dự đoán trước khi chạy:** *(điền trước khi chạy)*
- **Kết quả thực tế:** *(điền sau khi chạy)*
- **Giải thích:** *(tự giải thích bằng lời của mình)*

### PT4 – Chống xử lý trùng với `-- dup` (`anh/PT4a.png`, `anh/PT4b.png`)
- **Dự đoán trước khi chạy:** Khi bật chống trùng (`processedIds.TryAdd`), sự kiện trùng `EventId` chỉ được xử lý 1 lần ở lần đầu, lần 2 bị bỏ qua (nhưng vẫn ack). Khi comment khối kiểm tra trùng, cùng một `EventId` sẽ bị xử lý 2 lần.
- **Kết quả thực tế:**
  - Có chống trùng (`PT4a`): Publisher phát 2 lần `EVT-0494-554a79` (`order.paid`); cả `order.*` và `order.#` đều nhận lần 1 (`Nhan: EVT-0494-554a79`) và bỏ qua lần 2 (`Bo qua trung lap: EVT-0494-554a79`).
  - Đã comment khối chống trùng (`PT4b`): *(chờ chụp `PT4b.png`)*
- **Giải thích:** RabbitMQ đảm bảo giao ít nhất một lần (*at-least-once*), nên cùng một sự kiện có thể bị gửi lại khi mạng chập chờn hoặc consumer sập trước khi ack. Nếu không kiểm tra trùng (`idempotency`), trong hệ thống thật một sự kiện "đã thanh toán" có thể bị trừ tiền hoặc cộng điểm hai lần cho cùng một đơn hàng.

![PT4a](anh/PT4a.png)

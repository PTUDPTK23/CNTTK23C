# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **MSSV:** `dtc245200533`
- **RabbitMQ:** `3.13.7` chạy trong Docker (`rabbit@rmq-dtc245200533`, cổng `5672` và quản trị `http://localhost:15672`, `guest` / `guest`).

## 1. Cấu trúc thư mục

- `PubSubDemo/` — Phần 2: `EventContracts`, `EventPublisher`, `EventSubscriber` (chống trùng + `dup` + `v2` + routing key 3 cấp).
- `EventDrivenNotificationSystem/` — Phần 3 & BT1:
  - `Submission.Api` (`http://localhost:5200`): nhận bài, đẩy job vào `edusubmit.grading.jobs`, phát sự kiện `submission.received` (BT1), trả `202 Accepted`.
  - `Grading.Worker`: nhận job, chấm điểm, phát `submission.graded` lên `edusubmit.submission.events`, ack job sau khi phát.
  - `Notification.Api` (`http://localhost:5300`): `BackgroundService` nhận `submission.graded` từ hàng đợi bền `edusubmit.notifications.submission-graded`, lưu in-memory, đẩy SignalR qua `/hubs/submissions`.
  - `Submission.RealtimeClient`: máy khách kết nối SignalR, nộp bài qua REST, theo dõi nhóm `submission:<id>`.
  - `Analytics.Worker` (BT1): subscriber thứ ba đếm `submission.received` và `submission.graded`.
  - `requests.http`: 9 ca kiểm thử REST Client (đã sửa `@id = 53301` và `studentId = "dtc245200533"`).
- `anh/` — Chứa các ảnh minh chứng `B1.png`–`B7.png`, `PT1.png`, `PT2a.png`, `PT2b.png`, `PT3.png`, `PT4a.png`, `PT4b.png`.

## 2. Lệnh bật RabbitMQ

- **Bằng Docker (đúng PDF, cần cài WSL trước):**
  ```powershell
  docker rm -f edusubmit-rabbitmq
  docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200533 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
  ```
- **Bằng RabbitMQ portable (không cần WSL):**
  ```powershell
  .\start-rabbitmq.ps1
  ```

## 3. Kết quả kiểm thử thực tế (đã chạy trên máy)

### Phần 2 – `PubSubDemo`
- **P6 (`all`):** Publisher phát 5 sự kiện (`EVT-0533-...`):
  - `order.*` nhận **3** (`order.created`, `order.paid`, `order.shipped`)
  - `user.*` nhận **2** (`user.registered`, `user.updated`)
  - `#` nhận **5** (cùng `EventId` với `order.*` và `user.*`)
- **P7 (`dup`):** Phát 2 lần cùng `EVT-0533-e308fb` → lần 1 `Nhan`, lần 2 `Bo qua trung lap: EVT-0533-e308fb`.
- **P7 (`v2`):** Phát `EVT-0533-0bf8a8` có thêm trường `Priority` → subscriber cũ đọc thành công `v2.0`.
- **Bindings trên `demo.events`:** `#`, `order.#`, `order.*`, `user.*`.

### Phần 3 – `EduSubmit 7.3` + `BT1`
- **Connections:** `Grading.Worker-dtc245200533`, `Analytics.Worker-dtc245200533`, `Notification.Api-dtc245200533` (`running`).
- **E8 (`Submission.RealtimeClient`):**
  - `[14:35:36] Da nop submission 53301, status=Processing`
  - `[14:35:38] SignalR: submission 53301 da cham xong, score=8`
- **Ca 1–9 (`requests.http`):**
  - Ca 1: `200` — `Submission.Api (Bai 7) [dtc245200533] dang chay.`
  - Ca 2: `200` — `{"service":"Notification.Api","student":"dtc245200533","status":"running"}`
  - Ca 3: `202` — `{"submissionId":53302,"status":"Processing","statusUrl":"/api/submissions/53302"}`
  - Ca 4: `200` — `{"submissionId":53302,"status":"Processing"}`
  - Ca 5: `200` — `{"submissionId":53302,"studentId":"dtc245200533","score":8,"status":"Graded",...}`
  - Ca 6: `404`
  - Ca 7: `404`
  - Ca 8: `400`
  - Ca 9: `200` (`WebSockets`, `ServerSentEvents`, `LongPolling`)
- **BT1 (`Analytics.Worker`):**
  - `submission.received` (53301) → `da nhan 1 bai, da cham 0 bai`
  - `submission.graded` (53301) → `da nhan 1 bai, da cham 1 bai`
  - `submission.received` (53302) → `da nhan 2 bai, da cham 1 bai`
  - `submission.graded` (53302) → `da nhan 2 bai, da cham 2 bai`

## 4. Phá thử PT1–PT4

| Mã | Thao tác | Dự đoán | Kết quả thực tế | Giải thích vì sao | Ảnh |
|----|----------|---------|-----------------|-------------------|-----|
| **PT1** | `PubSubDemo`: chạy `order.*` và `order.#`, phát `order.created.v2` | `order.#` nhận được vì `#` khớp nhiều từ; `order.*` không nhận vì `*` chỉ khớp đúng 1 từ. | `order.#` nhận `EVT-0533-328f88 [order.created.v2]`; `order.*` **không** nhận. | Routing key `order.created.v2` có **3 từ** ngăn bởi dấu chấm. Trong topic exchange, `*` chỉ khớp **đúng 1 từ** nên `order.*` chỉ khớp loại 2 từ (`order.created`, `order.paid`), còn `#` khớp **0 hoặc nhiều từ** nên `order.#` nhận được cả `order.created.v2`. | `anh/PT1.png` |
| **PT2** | `EduSubmit`: tắt `Notification.Api`, gửi ca 3 hai lần, xem tab Queues, bật lại | Worker vẫn chấm bình thường; 2 sự kiện sẽ nằm chờ trong hàng đợi của `Notification.Api` rồi được nhận bù khi bật lại. | Hàng đợi bền `edusubmit.notifications.submission-graded` giữ `Ready: 2`, `Consumers: 0` (`PT2a`). Bật lại `Notification.Api` nhận bù ngay `53303` và `53304` (`PT2b`). | Worker chỉ phát sự kiện lên exchange nên không phụ thuộc `Notification.Api` đang sống hay chết. Khác với `PubSubDemo` (hàng đợi `exclusive`/`autoDelete`, tắt là mất), hàng đợi `edusubmit.notifications.submission-graded` được khai báo **`durable: true`, `autoDelete: false`** nên vẫn tồn tại và giữ tin chờ cho tới khi `Notification.Api` bật lại. Khác với P4-3 (phát khi chưa từng có hàng đợi bind nên tin mất hẳn). | `anh/PT2a.png`, `anh/PT2b.png` |
| **PT3** | Sửa tạm routing key ở `Grading.Worker` thành `"submission.grade"`, chạy lại worker + máy khách | Worker vẫn chạy không lỗi, nhưng `Notification.Api` không nhận được sự kiện nên máy khách hết giờ. | Worker in `Da cham submission 53305: score=8. Da phat event submission.graded.` (không báo lỗi). Máy khách chờ 15s và in `Qua thoi gian cho thong bao SubmissionGraded.` *(đã khôi phục lại routingKey đúng)* | Với `mandatory: false`, RabbitMQ âm thầm bỏ qua tin khi không có hàng đợi nào bind khớp routing key `"submission.grade"` (hàng đợi thông báo bind đúng `"submission.graded"`). Vì vậy lỗi sai chính tả routing key không gây exception phía worker mà làm mất sự kiện âm thầm. | `anh/PT3.png` |
| **PT4** | `PubSubDemo`: phát `-- dup` khi có chống trùng và khi comment khối `if (!processedIds.TryAdd(...))` | Khi có chống trùng chỉ xử lý 1 lần; khi bỏ chống trùng sẽ xử lý cả 2 lần cùng `EventId`. | **PT4a** (có khối): nhận 1 lần, bỏ qua trùng `EVT-0533-1f02e4`. **PT4b** (comment khối): xử lý 2 lần cùng mã `EVT-0533-70e225` *(đã bỏ comment lại)* | RabbitMQ giao tin theo cơ chế **at-least-once** nên tin có thể bị giao lặp. Khi không có kiểm tra `EventId` (`ConcurrentDictionary.TryAdd`), subscriber xử lý lặp sự kiện; trong hệ thống thật, xử lý 2 lần sự kiện `"đã thanh toán"` có thể gây trừ tiền/tạo đơn/gửi thông báo **hai lần**. Do đó bên nhận bắt buộc phải thiết kế **idempotent** và vẫn `ack` tin trùng để RabbitMQ xóa tin. | `anh/PT4a.png`, `anh/PT4b.png` |

## 5. Danh sách ảnh minh chứng cần chụp vào `anh/`

- `B1.png` — Cửa sổ chạy RabbitMQ + trình duyệt `http://localhost:15672` (Overview)
- `B2.png` — 4 cửa sổ `PubSubDemo`: publisher + `order.*` (3) + `user.*` (2) + `#` (5)
- `B3.png` — Trang quản trị → Exchanges → `demo.events` → bảng Bindings 3 dòng
- `B4.png` — 4 cửa sổ `EduSubmit`: `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient`
- `B5.png` — Trang quản trị → Connections: `Grading.Worker-dtc245200533`, `Notification.Api-dtc245200533`
- `B6.png` — VS Code: `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`) bên phải
- `B7.png` — `Analytics.Worker` in đủ `submission.received` và `submission.graded`

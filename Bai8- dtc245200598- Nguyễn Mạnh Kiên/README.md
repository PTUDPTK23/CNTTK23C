# Bài 8 – Vận hành hệ thống phân tán

- **Họ tên:** Nguyễn Mạnh Kiên
- **MSSV:** `dtc245200598`
- **Mã job / mã bài nộp bắt đầu từ:** `59801`

## 1. Cấu trúc thư mục

- `OpsDemo/` – Phần 2: WebApi + BackendWorker (cấu hình phân lớp, health check, Dockerfile hai giai đoạn, Docker Compose, timeout + retry, Idempotency-Key, dừng êm).
- `EduSubmitCompose/` – Phần 3: Chép code Bài 7 (`EventDrivenNotificationSystem`), thêm `/health`, sửa `RabbitMq__HostName` trong `Grading.Worker`, cập nhật `Submission.RealtimeClient` nhận đối số URL service, tạo 4 Dockerfile và `compose.yaml`.
- `anh/` – Thư mục chứa ảnh chụp nộp bài (`B1.png`–`B6.png`, `PT1a.png`–`PT4.png`).

## 2. Kết quả kiểm thử đã chạy thực tế

### EduSubmitCompose (E5–E7)
- `docker compose ps`: 4 container `edusubmit-dtc245200598-*` đang chạy (`rabbitmq-1`, `submission-api-1`, `notification-api-1` đều `(healthy)`, `grading-worker-1` `Up`).
- `docker compose run --rm realtime-client`:
  ```text
  [dtc245200598] Da ket noi SignalR: http://notification-api:8080/hubs/submissions
  [09:15:32] Da nop submission 59801, status=Processing
  Dang theo doi submission:59801, cho toi da 15 giay...
  [09:15:34] SignalR: submission 59801 da cham xong, score=8
  ```
- E7 HTTP checks:
  - `GET http://localhost:5200/health` → `200 Healthy`
  - `GET http://localhost:5300/health` → `200 Healthy`
  - `GET http://localhost:5300/` → `{"service":"Notification.Api","student":"dtc245200598","machine":"a1efbc3dc185","status":"running","signalRHub":"/hubs/submissions"}`
  - `POST http://localhost:5200/api/submissions` → `{"submissionId":59802,"status":"Processing","statusUrl":"/api/submissions/59802"}`
  - `GET http://localhost:5300/api/submissions/59802/notifications` → `{"submissionId":59802,"studentId":"dtc245200598","score":8,"status":"Graded","gradedAt":"2026-12-31T09:16:43.1280118+00:00"}`
  - `GET http://localhost:5200/api/submissions/59802` → `{"submissionId":59802,"status":"Processing"}`

## 3. Kết quả phá thử PT1–PT4

| Ca | Dự đoán (trước khi chạy) | Ảnh | Kết quả thật & Giải thích |
| --- | --- | --- | --- |
| **PT1a** – OpsDemo POST không có `Idempotency-Key` (`lose-reply`) | Backend vẫn tạo task nhưng trả 500; Polly retry sẽ gửi lại POST và tạo thêm task trùng. | `PT1a.png` | Khi bật `lose-reply` (dạng lỗi **bỏ sót khi gửi – send-omission**), Backend xử lý xong task nhưng trả 500. `StandardResilienceHandler` mặc định retry cả POST nên gửi lại lần 2 không có khóa lũy đẳng → **tạo trùng task** cho cùng 1 yêu cầu. |
| **PT1b** – OpsDemo POST có `Idempotency-Key` (`lose-reply`) | Backend nhận ra cùng `Idempotency-Key` nên lần thử lại trả lại kết quả cũ, không tạo task mới. | `PT1b.png` | Nhờ header `Idempotency-Key: dtc245200598-bai-01`, lần gọi lại của Polly khớp khóa trong `TaskStore._byKey` nên trả về kết quả cũ (`replay: true`, HTTP `200`) và **không tạo task trùng** (đảm bảo tính **lũy đẳng**). |
| **PT2** – EduSubmit dừng `grading-worker` | `Submission.Api` vẫn nhận bài trả `202 Processing`, message nằm chờ trong hàng đợi bền RabbitMQ; khi bật lại worker sẽ chấm bù đúng thứ tự. | `PT2a.png`, `PT2b.png` | **Đã chạy thực tế:** dừng `grading-worker`, gửi 2 bài **`59803`** và **`59804`** đều thành công (`Processing`). Khi `docker compose start grading-worker`, worker tự kết nối và chấm đúng thứ tự: `[09:18:14] Da cham submission 59803: score=6`, `[09:18:16] Da cham submission 59804: score=6`. Bài nộp không mất nhờ hàng đợi bền (`durable: true`, `Persistent = true`) — minh họa **lỗi một phần**. |
| **PT3** – EduSubmit dừng `rabbitmq` | `Submission.Api` không đẩy được job (lỗi 500), nhưng `/health` vẫn `Healthy` vì `/health` chỉ kiểm tra tiến trình còn sống (không kiểm tra RabbitMQ). | `PT3a.png`, `PT3b.png` | RabbitMQ là **phụ thuộc chung** của cả 3 service .NET. Khi tắt `rabbitmq`, `/health` của API vẫn `200 Healthy` (vì không ping RabbitMQ), nhưng `POST /api/submissions` thất bại. Khi bật lại RabbitMQ, cần đợi `healthy` rồi nộp bài mới. |
| **PT4** – Đặt `RabbitMq__HostName: localhost` cho worker | Worker sẽ kết nối thất bại và thoát vì trong container, `localhost` là chính container worker chứ không phải container RabbitMQ. | `PT4.png` | Trong Docker Compose, mỗi container là một máy riêng; Bài 7 chạy trực tiếp trên host nên `localhost` trỏ đúng vào RabbitMQ, còn trong container phải dùng **tên service** `rabbitmq`. *(Sau khi chụp PT4 phải sửa lại `RabbitMq__HostName: rabbitmq`.)* |

## 4. Danh sách ảnh chụp nộp bài (`anh/`)

| Ảnh | Bước | Nội dung cần thấy |
| --- | --- | --- |
| `anh/B1.png` | O3 | 2 terminal `dotnet run` (BackendWorker, WebApi) + phản hồi ca 4 (`200`, `"student":"dtc245200598"`) |
| `anh/B2.png` | O8 | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200598-...` + phản hồi ca 3 có `"runMode":"docker-compose"` |
| `anh/B3.png` | O9 | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200598]` |
| `anh/B4.png` | E5 | `docker compose ps` thấy 4 container `edusubmit-dtc245200598-...`, 3 `(healthy)`, cột `PORTS` |
| `anh/B5.png` | E6 | `docker compose run --rm realtime-client` nhận điểm + trình duyệt tab **Connections** có tên kết nối mang `dtc245200598`, góc phải `rabbit@rmq-dtc245200598` |
| `anh/B6.png` | E7 | VS Code: tệp `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200598"`) bên phải |
| `anh/PT1a.png` | PT1 | Phản hồi ca 13 và danh sách task ở ca 16 |
| `anh/PT1b.png` | PT1 | Phản hồi ca 15 và danh sách task ở ca 16 |
| `anh/PT2a.png` | PT2 | Terminal máy khách + tab **Queues**, hàng `edusubmit.grading.jobs` (`Ready`, `Consumers`) |
| `anh/PT2b.png` | PT2 | Log `grading-worker` sau khi start lại |
| `anh/PT3a.png` | PT3 | Phản hồi ca 9, ca 1 và bảng `docker compose ps` |
| `anh/PT3b.png` | PT3 | Bài nộp mới sau khi bật lại RabbitMQ |
| `anh/PT4.png` | PT4 | Dòng đã sửa trong `compose.yaml` + kết quả `ps -a` + log `grading-worker` |

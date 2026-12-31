# Bài 8 – Vận hành hệ thống phân tán (Docker Compose, quan sát và xử lý lỗi)

- **Họ tên:** Bùi Duy Hưng
- **MSSV:** `dtc245200362`

## Ảnh minh họa Phần 2 (OpsDemo)
- `anh/B1.png` – 2 terminal `dotnet run` (BackendWorker `:5100`, WebApi `:5000`) + phản hồi ca 4 (`200`, `"student":"dtc245200362"`)
- `anh/B2.png` – `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200362-...`, phản hồi ca 3 (`"runMode":"docker-compose"`)
- `anh/B3.png` – Phản hồi ca 6 (`200`, `elapsedMs > 1000`) + log WebApi có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200362]`

## Ảnh minh họa Phần 3 (EduSubmitCompose)
- `anh/B4.png` – `docker compose ps` thấy 4 container `edusubmit-dtc245200362-...`, 3 `(healthy)`, cột `PORTS`
- `anh/B5.png` – `docker compose run --rm realtime-client` nhận điểm + RabbitMQ tab `Connections` mang `dtc245200362`
- `anh/B6.png` – VS Code: `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200362"`) bên phải

## Phần 4 – Phá thử PT1–PT4

| Mã | Dự đoán (trước khi chạy) | Kết quả thật & giải thích (số liệu, mã job, tên container) | Ảnh |
|---|---|---|---|
| **PT1a** | `BackendWorker` xử lý xong rồi mới trả `500` (`lose-reply`). Vì `WebApi` bật retry mặc định cho cả `POST` và không có `Idempotency-Key`, nên có thể tạo trùng task. | Thuộc dạng lỗi **bỏ sót khi gửi (send-omission)**: `BackendWorker` (`opsdemo-dtc245200362-backendworker-1`) đã lưu task nhưng giả lập mất phản hồi trả `500`. `WebApi` (`opsdemo-dtc245200362-webapi-1`) nhận lỗi `500` và tự động retry `POST /api/tasks`, do **không có `Idempotency-Key`** nên Backend xem lần thử lại là yêu cầu mới và **tạo trùng task** cho cùng một job. | `anh/PT1a.png` |
| **PT1b** | Có gửi kèm `Idempotency-Key: dtc245200362-bai-01` nên dù `WebApi` retry sau lỗi `500`, `BackendWorker` sẽ nhận ra khóa trùng và chỉ tạo **1 task duy nhất**. | `WebApi` vẫn retry khi nhận `500` từ `lose-reply`, nhưng chuyển tiếp header `Idempotency-Key: dtc245200362-bai-01`. `TaskStore` trên `BackendWorker` phát hiện khóa đã tồn tại nên trả lại kết quả cũ (`replay: true`), **không tạo task thứ hai**. Đây là tính **lũy đẳng (idempotency)** giúp retry an toàn. | `anh/PT1b.png` |
| **PT2a** | Dừng `grading-worker` thì `submission-api` và `rabbitmq` vẫn chạy; người dùng vẫn nộp bài được (`202 Processing`) nhưng không nhận được điểm ngay, bài nằm chờ trong hàng đợi. | Đúng như dự đoán (**lỗi một phần**): `edusubmit-dtc245200362-submission-api-1`, `notification-api-1` và `rabbitmq-1` vẫn hoạt động. `realtime-client` nộp bài thành công (`status=Processing`) nhưng chờ quá giờ vì không có consumer chấm bài. Trên RabbitMQ tab `Queues`, hàng đợi `edusubmit.grading.jobs` có `Consumers = 0`, cột `Ready` tăng lên theo số bài đã nộp. | `anh/PT2a.png` |
| **PT2b** | Khi bật lại `grading-worker`, vì hàng đợi `edusubmit.grading.jobs` là hàng đợi bền (`durable: true`) nên bài nộp không mất và sẽ được chấm lần lượt. | Sau `docker compose start grading-worker`, container `edusubmit-dtc245200362-grading-worker-1` kết nối lại RabbitMQ, lấy các bài đang chờ trong `edusubmit.grading.jobs` và chấm đúng thứ tự, gửi sự kiện `submission.graded` bình thường. **Không bài nào bị mất.** | `anh/PT2b.png` |
| **PT3a** | Dừng `rabbitmq` (phụ thuộc chung) thì không đẩy được job mới khi nộp bài (ca 9 lỗi `500/503`), nhưng `/health` của `submission-api` (ca 1) vẫn trả `200 Healthy`. | Đúng như dự đoán: trên `docker compose ps`, `edusubmit-dtc245200362-rabbitmq-1` ngừng chạy; ca 9 (`POST /api/submissions`) thất bại do không kết nối được RabbitMQ, nhưng ca 1 (`GET /health`) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra **tiến trình còn sống** chứ **không kiểm tra kết nối RabbitMQ**. | `anh/PT3a.png` |
| **PT3b** | Khi bật lại `rabbitmq`, các dịch vụ kết nối lại và nộp bài mới sẽ hoạt động bình thường trở lại. | Sau `docker compose start rabbitmq` và chờ ~25–30s cho RabbitMQ `healthy`, nộp bài mới qua `realtime-client` (hoặc ca 4 → ca 5) nhận `202 Processing` và chấm điểm bình thường. | `anh/PT3b.png` |
| **PT4** | Sửa `RabbitMq__HostName: localhost` cho `grading-worker` sẽ làm worker không kết nối được RabbitMQ và thoát với lỗi vì trong container `localhost` là chính container đó. | `edusubmit-dtc245200362-grading-worker-1` thoát với mã **`Exited (139)`**; log báo `BrokerUnreachableException` → **`Connection failed, host 127.0.0.1:5672` (`Connection refused`)**. Lý do: trong Docker mỗi container có mạng riêng nên `localhost` trỏ về chính `grading-worker`, không phải `rabbitmq`. Bài 7 dùng `localhost` vẫn chạy vì tất cả chạy chung máy thật; trong Compose phải dùng **tên service** (`rabbitmq`). Đã sửa lại `RabbitMq__HostName: rabbitmq` sau khi chụp ảnh. | `anh/PT4.png` |

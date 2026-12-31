# Bài 8 – Vận hành hệ thống phân tán (PI 8.2 – 8.3)

- **Họ và tên:** Lương Hải Anh
- **MSSV:** `245200257`

---

## Phần 4 – Phá thử có kiểm soát (PT1–PT4)

> Lưu ý: Ghi **Dự đoán** trước khi chạy thao tác. Sau khi chạy, chụp ảnh đúng tên vào thư mục `anh/` và điền **Kết quả thật** + **Giải thích** kèm số liệu, mã job/bài nộp, tên container.

### PT1 – OpsDemo: Backend làm xong nhưng "mất phản hồi" (`lose-reply`)

| Ca | Thao tác | Dự đoán (ghi trước khi chạy) | Ảnh | Kết quả thật & Giải thích |
| --- | --- | --- | --- | --- |
| **PT1a** | Bật `lose-reply` 1 lần (`ca 12`) → Gửi `POST /api/jobs` **KHÔNG** có `Idempotency-Key` (`ca 13`) → Xem `GET /api/tasks` (`ca 16`) | `BackendWorker` xử lý tạo task lần đầu rồi trả HTTP 500 (giả lập mất phản hồi). `WebApi` thấy lỗi 500 nên tự động retry lần 2. Vì không có `Idempotency-Key`, `BackendWorker` sẽ tạo thêm 1 task trùng nữa (tổng 2 task cho cùng 1 `jobId`) rồi trả về `201 Created`. | `anh/PT1a.png` | *(Điền kết quả thật: dạng lỗi send-omission, WebApi retry, số task bị tạo trùng, ...)* |
| **PT1b** | Bật `lose-reply` 1 lần (`ca 14`) → Gửi `POST /api/jobs` **CÓ** `Idempotency-Key: 245200257-bai-01` (`ca 15`) → Xem `GET /api/tasks` (`ca 16`) | Lần 1 `BackendWorker` tạo task rồi trả 500. `WebApi` retry lần 2 và chuyển tiếp `Idempotency-Key`. `BackendWorker` nhận ra khóa trùng trong `TaskStore`, không tạo task mới mà trả lại kết quả cũ (`replay: true`, `200 OK`). Chỉ có 1 task được tạo. | `anh/PT1b.png` | *(Điền kết quả thật: vai trò của `Idempotency-Key`, tính lũy đẳng, chỉ có 1 task được tạo, ...)* |

---

### PT2 – EduSubmit: Dừng `Grading.Worker`

| Ca | Thao tác | Dự đoán (ghi trước khi chạy) | Ảnh | Kết quả thật & Giải thích |
| --- | --- | --- | --- | --- |
| **PT2a** | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → Gửi `ca 4` thêm 2 lần → Xem RabbitMQ UI tab **Queues** (`edusubmit.grading.jobs`) | `Submission.Api` vẫn sống và nhận bài (`202 Processing`), đẩy job vào RabbitMQ. Do `grading-worker` đã dừng, `realtime-client` chờ tối đa 15s rồi timeout (không nhận được điểm). Trên RabbitMQ UI, queue `edusubmit.grading.jobs` có `Consumers = 0` và `Ready = 3` (tin nhắn được giữ bền, không mất). | `anh/PT2a.png` | *(Điền kết quả thật: thành phần nào còn chạy, hàng đợi bền, số message Ready, Consumers=0, lỗi một phần)* |
| **PT2b** | `docker compose start grading-worker` → chờ ~10s → `docker compose logs grading-worker` | Khi `grading-worker` bật lại, nó tự kết nối RabbitMQ, lấy toàn bộ 3 bài đang tồn trong `edusubmit.grading.jobs` và chấm bù lần lượt theo đúng thứ tự FIFO. | `anh/PT2b.png` | *(Điền kết quả thật: worker tự động chấm bù các bài tồn đọng theo thứ tự, ...)* |

---

### PT3 – EduSubmit: Dừng `RabbitMQ`

| Ca | Thao tác | Dự đoán (ghi trước khi chạy) | Ảnh | Kết quả thật & Giải thích |
| --- | --- | --- | --- | --- |
| **PT3a** | `docker compose stop rabbitmq` → Gửi `ca 9` rồi `ca 1` → `docker compose ps` | `ca 9` (`POST /api/submissions`) thất bại (lỗi 500/503) vì `Submission.Api` không kết nối được RabbitMQ để publish job. Tuy nhiên `ca 1` (`GET /health`) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra tiến trình web còn sống, không kiểm tra phụ thuộc RabbitMQ. | `anh/PT3a.png` | *(Điền kết quả thật: phụ thuộc chung, `/health` vẫn Healthy nhưng nộp bài lỗi, ...)* |
| **PT3b** | `docker compose start rabbitmq` → chờ 25–30s → Chạy `realtime-client` (hoặc `ca 4` rồi `ca 5`) | Sau khi RabbitMQ khởi động lại và healthy, các dịch vụ tự kết nối lại (hoặc cần xem log nếu worker thoát), bài nộp mới được xử lý và trả điểm bình thường. | `anh/PT3b.png` | *(Điền kết quả thật: khả năng tự kết nối lại và xử lý bài nộp mới)* |

---

### PT4 – EduSubmit: Đặt `localhost` cho `Grading.Worker`

| Ca | Thao tác | Dự đoán (ghi trước khi chạy) | Ảnh | Kết quả thật & Giải thích |
| --- | --- | --- | --- | --- |
| **PT4** | Sửa `RabbitMq__HostName: localhost` trong `compose.yaml` (`grading-worker`) → `docker compose up -d` → chờ ~5s → `docker compose ps -a` & `docker compose logs grading-worker` | Container `grading-worker` sẽ bị crash (`Exited`) vì bên trong container, `localhost` trỏ vào chính container `grading-worker` (không có RabbitMQ chạy ở cổng 5672 của nó), thay vì trỏ tới service `rabbitmq` trong mạng Docker Compose. | `anh/PT4.png` | *(Điền kết quả thật: ý nghĩa `localhost` bên trong container vs tên service `rabbitmq`, vì sao Bài 7 dùng `localhost` vẫn chạy)* |

> **Quan trọng:** Sau khi chụp `PT4.png`, phải sửa lại `RabbitMq__HostName: rabbitmq` trong `compose.yaml` và chạy `docker compose up -d` để `grading-worker` `Up` bình thường.

# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Sinh viên**: Dương Minh Quang
- **MSSV**: `dtc245200225`

## Phần 4 – Phá thử PT1–PT4

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi”
| Ca | Dự đoán | Kết quả thật & Giải thích |
|---|---|---|
| **PT1a** (`POST /api/jobs` **không** có `Idempotency-Key`, bật `lose-reply` 1 lần) | Khi Backend xử lý xong task đầu tiên nhưng trả 500 giả lập mất phản hồi, `WebApi` sẽ tự động retry (`StandardResilienceHandler` retry cả `POST`). Vì không có `Idempotency-Key`, Backend sẽ tạo thêm task trùng lặp ở lần gọi lại. | **Dạng lỗi**: *send-omission* (bỏ sót khi gửi – Backend đã xử lý xong nhưng phản hồi bị mất). `WebApi` nhận HTTP 500 nên tự động retry lần 2. Vì không có `Idempotency-Key`, `TaskStore` tạo **2 task** cho cùng 1 job (1 job bị thực hiện 2 lần). |
| **PT1b** (`POST /api/jobs` **có** `Idempotency-Key: dtc245200225-bai-01`, bật `lose-reply` 1 lần) | `WebApi` vẫn retry khi gặp 500 ở lần đầu, nhưng nhờ có `Idempotency-Key` gửi kèm, Backend nhận ra khóa trùng và trả lại kết quả cũ (`replay: true`) thay vì tạo task mới. | **Vai trò của `Idempotency-Key` & tính lũy đẳng**: `WebApi` retry lần 2, Backend kiểm tra `_byKey` thấy đã xử lý khóa `dtc245200225-bai-01` nên **không tạo task mới**, chỉ tạo **1 task duy nhất** và trả về `200 OK` với `replay: true`. |

### PT2 – EduSubmit: dừng `Grading.Worker`
| Bước | Dự đoán | Kết quả thật & Giải thích |
|---|---|---|
| Dừng `grading-worker`, chạy `realtime-client` (`--no-deps`) và gửi thêm 2 bài nộp | `Submission.Api` vẫn nhận bài (`202 Processing`) và đẩy job vào RabbitMQ. Người dùng không nhận được điểm vì không có worker chấm; bài nộp không mất vì hàng đợi `edusubmit.grading.jobs` là hàng đợi bền (`durable`). | **Lỗi một phần**: `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy bình thường. Trong RabbitMQ Management (tab Queues), hàng đợi `edusubmit.grading.jobs` có `Consumers = 0` và `Ready = 3` (3 bài nộp chờ). Khi `start` lại `grading-worker`, worker tự kết nối lại và chấm lần lượt cả 3 bài theo đúng thứ tự. |

### PT3 – EduSubmit: dừng `RabbitMQ`
| Bước | Dự đoán | Kết quả thật & Giải thích |
|---|---|---|
| Dừng `rabbitmq`, gửi ca 9 (`POST /api/submissions`) và ca 1 (`GET /health`) | `GET /health` của `Submission.Api` vẫn trả `200 Healthy` (vì `/health` chỉ kiểm tra tiến trình còn sống). `POST /api/submissions` sẽ lỗi vì không kết nối được tới RabbitMQ. | **Phụ thuộc chung**: `/health` chỉ kiểm tra liveness của tiến trình nên vẫn `200 Healthy`. `POST /api/submissions` thất bại (`500`) vì RabbitMQ đã tắt. Sau khi `start` lại `rabbitmq` (~25–30s), các dịch vụ kết nối lại và bài nộp mới hoạt động bình thường. |

### PT4 – EduSubmit: đặt `localhost` cho worker
| Bước | Dự đoán | Kết quả thật & Giải thích |
|---|---|---|
| Sửa `RabbitMq__HostName: localhost` trong `compose.yaml` cho `grading-worker` | `grading-worker` sẽ không kết nối được RabbitMQ và thoát lỗi vì trong container, `localhost` là chính container `grading-worker` chứ không phải container `rabbitmq`. | Trong container, `localhost` (`127.0.0.1`) trỏ về chính container đó. Ở Bài 7 chạy trực tiếp trên máy thật nên `localhost:5672` đúng; nhưng trong Docker Compose phải dùng tên service `rabbitmq` để Docker DNS phân giải đúng địa chỉ IP nội bộ. Đã sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d` để worker `Up` bình thường. |

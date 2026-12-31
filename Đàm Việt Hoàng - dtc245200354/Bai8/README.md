# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

## 1. Thông tin sinh viên
- **MSSV:** `dtc245200354`
- **Mã job / bài nộp bắt đầu từ:** `35401` (`354 × 100 + 1`)
- **Commit ngắn:** `12336ea` (mã nguồn gốc `e7fcffd`)

## 2. Cấu trúc thư mục
```text
bai8/
├── OpsDemo/                    # Phần 2: WebApi + BackendWorker (cấu hình phân lớp, health check, retry, Idempotency-Key, dừng êm)
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── requests.http           # 18 ca kiểm thử
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/
│       └── BackendWorker/
├── EduSubmitCompose/           # Phần 3: EduSubmit Bài 7 chạy bằng Docker Compose
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── requests.http           # 9 ca kiểm thử
│   ├── docker/                 # 4 Dockerfile
│   └── src/
├── anh/                        # Ảnh minh chứng
└── README.md
```

## 3. Ảnh minh chứng

| Ảnh | Nội dung | Tệp |
| --- | --- | --- |
| B1 | `OpsDemo` chạy tay 2 tiến trình `dotnet run` + ca 4 (`200 OK`, `"student":"dtc245200354"`) | ![B1](anh/B1.jpg) |
| B2 | `OpsDemo` chạy bằng Docker Compose (`docker compose ps` & ca 3 `"runMode":"docker-compose"`) | ![B2_ps](anh/B2_ps.jpg) ![B2](anh/B2.jpg) |
| B3 | `OpsDemo` retry khi Backend lỗi 503 (ca 6 trả `200`, `elapsedMs: 2654`, `calls: 4`) | ![B3](anh/B3.jpg) |
| B5 | Trang quản trị RabbitMQ tab **Connections** (`rabbit@rmq-dtc245200354`) | ![B5](anh/B5.png) |
| B6 | `EduSubmitCompose` chạy `realtime-client` và kiểm thử `requests.http` | ![B6](anh/B6.jpg) |

## 4. Bảng kết quả phá thử (PT1–PT4)

| Ca | Dự đoán | Thao tác | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| **PT1a** (`OpsDemo` mất phản hồi, **không** có `Idempotency-Key`) | Backend đã xử lý xong rồi trả 500 (`lose-reply`), WebApi tưởng lỗi nên thử lại và có thể tạo task trùng. | Gửi ca 12 (`lose-reply` x 1) → ca 13 (POST không có `Idempotency-Key`) → ca 16 (`GET /api/tasks`). | Backend trả 500 sau khi đã lưu task; sau khi retry, phản hồi ca 13 trả `201 Created` (`jobId: 35405`, `taskNo: 7`, `replay: false`), danh sách `tasks` có `count: 7`. | Đây là lỗi **bỏ sót khi gửi (send-omission)**: việc đã làm xong nhưng phản hồi bị mất. Vì không có `Idempotency-Key`, Backend không phân biệt được yêu cầu gửi lại nên tạo task mới. | ![PT1a_ca13](anh/PT1a_ca13.jpg) ![PT1a](anh/PT1a.jpg) |
| **PT1b** (`OpsDemo` mất phản hồi, **có** `Idempotency-Key`) | Backend nhận ra khóa trùng và trả lại kết quả cũ thay vì tạo task mới. | Gửi ca 14 (`lose-reply` x 1) → ca 15 (POST có `Idempotency-Key: dtc245200354-bai-01`) → ca 16 (`GET /api/tasks`). | Phản hồi ca 15 trả `200 OK`, `idempotencyKey: "dtc245200354-bai-01"`, **`replay: true`** (`taskNo: 8`, `jobId: 35406`). | Nhờ `Idempotency-Key`, thao tác POST trở nên **lũy đẳng (idempotent)**: dù WebApi retry do mất phản hồi, Backend vẫn trả lại kết quả cũ và không tạo task trùng. | ![PT1b](anh/PT1b.jpg) |
| **PT2** (`EduSubmitCompose`: dừng `Grading.Worker`) | `Submission.Api` vẫn nhận bài được, nhưng bài nằm trong hàng đợi RabbitMQ và chưa có điểm cho tới khi bật lại worker. | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi ca 4 thêm 2 lần → xem tab Queues → `docker compose start grading-worker`. | Máy khách quá giờ chờ `SubmissionGraded`; ca 4 vẫn trả `202 Accepted` (`submissionId: 35407`); tab Queues thấy `edusubmit.grading.jobs` có **`Ready: 4`**, `Unacked: 0`. Khi bật lại worker, worker lấy các bài tồn đọng ra xử lý. | Đây là **lỗi một phần**: worker chết không làm sập API. Nhờ hàng đợi **bền (durable)** của RabbitMQ, bài nộp không bị mất mà xếp hàng chờ worker sống lại. | ![PT2a_terminal](anh/PT2a_terminal.jpg) ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.jpg) |
| **PT3** (`EduSubmitCompose`: dừng `RabbitMQ`) | `Submission.Api` và `Notification.Api` vẫn `healthy` vì `/health` chỉ kiểm tra tiến trình còn sống, không kiểm tra kết nối RabbitMQ. | `docker compose stop rabbitmq` → gửi ca 9 và ca 1 → `docker compose ps` → `docker compose start rabbitmq` → chờ ~25s → chạy lại `realtime-client`. | Ca 1 (`GET /health`) vẫn trả **`200 Healthy`**, `docker compose ps` vẫn ghi `submission-api` và `notification-api` **`(healthy)`**. Sau khi bật lại RabbitMQ, các dịch vụ khởi động/kết nối lại. | RabbitMQ là **phụ thuộc chung** của cả hệ thống. `/health` (liveness) chỉ hỏi "còn sống không?" chứ không hỏi "kết nối được RabbitMQ không?", nên container vẫn báo `healthy`. | ![PT3a](anh/PT3a.jpg) ![PT3b](anh/PT3b.jpg) |
| **PT4** (`EduSubmitCompose`: đặt `RabbitMq__HostName: localhost` cho worker) | Worker sẽ không kết nối được RabbitMQ vì `localhost` bên trong container là chính container đó. | Sửa `compose.yaml` khối `grading-worker`: `RabbitMq__HostName: localhost` → `docker compose up -d` → `docker compose logs grading-worker`. Sau đó sửa lại `rabbitmq`. | `grading-worker` văng lỗi kết nối RabbitMQ (`RabbitMQ.Client.Impl.SocketFactory...` tại `Program.cs:line 18`) và thoát. | Trong Docker Compose, mỗi container là một máy riêng nên `localhost` không trỏ tới RabbitMQ. Phải dùng **tên service** (`rabbitmq`) để Docker DNS phân giải đúng địa chỉ trong mạng nội bộ. | ![PT4](anh/PT4.jpg) |

## 5. Cách chạy lại

### OpsDemo
```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps
# Test bằng requests.http, xong thì tắt:
docker compose down
```

### EduSubmitCompose
```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
# Test bằng requests.http, xong thì tắt:
docker compose down
```

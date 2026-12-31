# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Cấn Văn Thái
- **MSSV:** `dtc245200867`
- **Học phần:** Phát triển ứng dụng phân tán (PI 8.2 – 8.3)

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/          (Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
│       └── BackendWorker/   (Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/
│       ├── Notification.Api/
│       ├── Grading.Worker/
│       ├── Submission.RealtimeClient/
│       └── Audit.Subscriber/
├── anh/
│   └── B1.png … B6.png, PT1a.png, PT1b.png, PT2a.png, PT2b.png, PT3a.png, PT3b.png, PT4.png
└── README.md
```

---

## 2. Kết quả chạy kiểm thử

### Phần 2 – OpsDemo (`opsdemo-dtc245200867`)
- **O8 (`compose.yaml`):** `opsdemo-dtc245200867-backendworker-1` và `opsdemo-dtc245200867-webapi-1` đều đạt trạng thái `Up (healthy)`. `GET /api/config` trả về `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`.
- **O9 (Timeout & Retry):**
  - Ca 5 + Ca 6 (`fail x 2`): `WebApi` tự thử lại 2 lần (`Thu lai lan 1 sau 1291 ms`, `Thu lai lan 2 sau 1491 ms`, lý do `HTTP 503`), người dùng vẫn nhận `200 OK` với `elapsedMs: 2879`.
  - Ca 7 + Ca 8 (`slow 3000ms x 1`): lần đầu quá `AttemptTimeout` (2s) nên log `TimeoutRejectedException`, lần thử lại thành công trả `200 OK` sau `elapsedMs: 2794`.
  - Ca 9 + Ca 10 (`fail x 10`): thử đủ 4 lần (1 lần đầu + 3 lần thử lại) rồi trả `503` với `"detail":"Da thu toi da 4 lan trong 5378 ms. Loi cuoi: HttpRequestException"`.
- **O10 (`POST /api/jobs`):** Ca 18 tạo `jobId: 86701` (`taskNo: 1`), sau ~5 giây `DemoWorkerService` xử lý xong (`"done":true`). Ca 17 JSON hỏng trả `400 Bad Request`.
- **O11 (Dừng êm & giết ngay):** `docker compose stop backendworker` gửi `SIGTERM`, worker chạy `StopAsync` ghi log `[dtc245200867] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 4 task. Tam biet!`. `docker compose kill backendworker` gửi `SIGKILL` khiến container thoát ngay với mã `Exited (137)`.

### Phần 3 – EduSubmit trong Docker Compose (`edusubmit-dtc245200867`)
- **E5:** `docker compose ps` có 4 container đang chạy: `edusubmit-dtc245200867-rabbitmq-1` (`healthy`), `edusubmit-dtc245200867-submission-api-1` (`healthy`), `edusubmit-dtc245200867-notification-api-1` (`healthy`), `edusubmit-dtc245200867-grading-worker-1` (`Up`).
- **E6:** `docker compose run --rm realtime-client` kết nối SignalR tới `http://notification-api:8080/hubs/submissions`, nộp `submission 86701`, nhận điểm `score=8`. Trang quản trị RabbitMQ hiển thị cluster `rabbit@rmq-dtc245200867` và các kết nối `Grading.Worker-dtc245200867`, `Notification.Api-dtc245200867`.
- **E7 (`requests.http`):** Ca 1–2 trả `200 Healthy`; Ca 3 trả mã container `b858a208c570`; Ca 4 trả `202 Processing` (`submissionId: 86702`); Ca 5 trả `200 Graded` (`score: 8`); Ca 6 tại `Submission.Api` vẫn là `Processing`; Ca 7 trả `404`; Ca 8 trả `400`.

---

## 3. Bảng phá thử PT1–PT4

| Mã | Thao tác | Dự đoán | Kết quả thật & Số liệu | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1a** | Bật `lose-reply` 1 lần (ca 12), gửi `POST /api/jobs` **không có** `Idempotency-Key` (ca 13), xem `GET /api/tasks` (ca 16) | Backend xử lý xong task nhưng trả `500` ở lần gọi đầu; `WebApi` tự retry nên Backend sẽ tạo trùng 2 task cho cùng một `jobId`. | Ca 13 trả `201 Created` (`jobId: 86701`, `taskNo: 2`, `elapsedMs: 679`). Nhưng ca 16 có **2 task trùng nhau** cho `jobId: 86701` (`taskNo: 1` và `taskNo: 2`). | Đây là lỗi **bỏ sót khi gửi (send-omission)**: Backend đã tạo `taskNo: 1` rồi mới trả `500` giả lập mất phản hồi. `StandardResilienceHandler` trên `WebApi` mặc định retry cả `POST` (`Thu lai lan 1 sau 661 ms. Ly do: HTTP 500`), nên gửi lại yêu cầu và tạo thêm `taskNo: 2`. | `anh/PT1a.png` |
| **PT1b** | Bật `lose-reply` 1 lần (ca 14), gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200867-bai-01` (ca 15), xem `GET /api/tasks` (ca 16) | Lần đầu Backend tạo task rồi trả `500`; khi `WebApi` retry với cùng `Idempotency-Key`, Backend nhận ra khóa trùng và trả lại kết quả cũ (`replay: true`), không tạo thêm task. | Ca 15 trả `200 OK` (`jobId: 86702`, `taskNo: 3`, `replay: true`, `elapsedMs: 941`). Ca 16 chỉ có **1 task duy nhất** (`taskNo: 3`) cho `jobId: 86702` (tổng `count: 3`). | Nhờ header `Idempotency-Key` được chuyển tiếp từ `WebApi` sang `BackendWorker` và lưu trong `TaskStore`, thao tác `POST` đạt tính **lũy đẳng (idempotency)**: retry (`Thu lai lan 1 sau 933 ms`) an toàn mà không bị trùng dữ liệu. | `anh/PT1b.png` |
| **PT2** | Dừng `grading-worker`, chạy `realtime-client --no-deps`, nộp thêm 2 bài (ca 4 x 2), xem tab `Queues` (`PT2a`); bật lại `grading-worker` và xem log (`PT2b`) | `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy; bài nộp vẫn vào hàng đợi bền `edusubmit.grading.jobs` (`Ready > 0`, `Consumers = 0`), `realtime-client` bị timeout; khi bật lại worker, các bài tồn đọng được chấm bù. | `realtime-client` nộp được `submission 86704` nhưng sau 15s báo `Qua thoi gian cho thong bao SubmissionGraded`. Tab `Queues` thấy `edusubmit.grading.jobs` có `Ready = 1` (sau đó tăng thêm bài nộp), `D` (durable). Khi `start grading-worker`, worker lập tức chấm `86704` (`score=8`) và các bài tồn. | Đây là **lỗi một phần (partial failure)**: chỉ worker chấm bài dừng, các thành phần khác vẫn nhận bài bình thường. Nhờ hàng đợi bền (`durable: true`) trên RabbitMQ, bài nộp không bị mất mà được giữ lại chờ worker hồi phục để xử lý tiếp theo thứ tự. | `anh/PT2a.png`, `anh/PT2b.png` |
| **PT3** | Dừng `rabbitmq`, gửi ca 9 (`POST /api/submissions`) và ca 1 (`GET /health`), xem `docker compose ps` (`PT3a`); bật lại `rabbitmq`, nộp bài mới (`PT3b`) | `Submission.Api` vẫn sống (`/health` trả `200 Healthy`) nhưng không đẩy được job lên RabbitMQ nên ca 9 báo lỗi `500`. Sau khi bật lại RabbitMQ, các dịch vụ tự kết nối lại hoặc nhận bài mới bình thường. | Ca 9 trả `500` (không kết nối được RabbitMQ); ca 1 vẫn trả `200 Healthy`; `docker compose ps` thấy `submission-api` và `notification-api` vẫn `Up (healthy)`. Sau khi `start rabbitmq` (~28s), chạy `realtime-client` nộp `submission 86705` chấm xong `score=8`. | `RabbitMQ` là **phụ thuộc chung**. Endpoint `/health` chỉ kiểm tra tiến trình còn sống (liveness) chứ không kiểm tra kết nối RabbitMQ, nên container vẫn `healthy` dù nghiệp vụ `POST /api/submissions` bị lỗi khi RabbitMQ tắt. | `anh/PT3a.png`, `anh/PT3b.png` |
| **PT4** | Sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker` trong `compose.yaml`, `docker compose up -d`, xem `ps -a` và logs (`PT4`), rồi sửa lại `rabbitmq` | Trong container, `localhost` trỏ vào chính container `grading-worker` chứ không phải container `rabbitmq`, nên worker sẽ không kết nối được RabbitMQ và thoát với mã lỗi. | `edusubmit-dtc245200867-grading-worker-1` thoát sau vài giây với trạng thái `Exited (139)` / lỗi kết nối RabbitMQ trong log. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `up -d`, worker chạy lại `Up` bình thường. | Trong mạng nội bộ Docker Compose, mỗi container là một máy riêng biệt nên `localhost` là chính container đó. Bài 7 chạy trực tiếp trên máy thật dùng `localhost` được vì cùng máy host; trong Docker phải dùng **tên service** (`rabbitmq`). | `anh/PT4.png` |

---

## 4. Danh sách ảnh minh chứng

- `anh/B1.png` – OpsDemo O3: 2 terminal `dotnet run` + phản hồi ca 4 (`200`, `dtc245200867`)
- `anh/B2.png` – OpsDemo O8: `docker compose ps` (2 container healthy) + phản hồi ca 3 (`runMode: docker-compose`)
- `anh/B3.png` – OpsDemo O9: phản hồi ca 6 (`200`, `elapsedMs > 1000`) + log `WebApi` có `Thu lai lan 1`, `Thu lai lan 2`
- `anh/B4.png` – EduSubmit E5: `docker compose ps` (4 container `edusubmit-dtc245200867-...`, 3 `healthy`, cột `PORTS`)
- `anh/B5.png` – EduSubmit E6: `docker compose run --rm realtime-client` nhận điểm + RabbitMQ `Connections` (`rabbit@rmq-dtc245200867`)
- `anh/B6.png` – EduSubmit E7: phản hồi ca 5 (`200`, `status: Graded`, `studentId: dtc245200867`) và ca 6 (`Processing`)
- `anh/PT1a.png`, `anh/PT1b.png` – Phá thử PT1 (mất phản hồi `lose-reply`, không khóa vs có `Idempotency-Key`)
- `anh/PT2a.png`, `anh/PT2b.png` – Phá thử PT2 (dừng/bật `grading-worker`, hàng đợi `edusubmit.grading.jobs`)
- `anh/PT3a.png`, `anh/PT3b.png` – Phá thử PT3 (dừng/bật `rabbitmq`, ca 9 & ca 1)
- `anh/PT4.png` – Phá thử PT4 (`RabbitMq__HostName: localhost` trong `compose.yaml`)

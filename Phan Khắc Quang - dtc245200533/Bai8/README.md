# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

- **Họ tên:** Phan Khắc Quang
- **MSSV:** `dtc245200533` (mã job / bài nộp bắt đầu từ `53301`)
- **Môn học:** Phát triển ứng dụng phân tán (PI 8.2 – 8.3)
- **Môi trường chạy thật:** .NET `10.0.404`, Docker Desktop `4.103.0` (Engine `29.10.2`), RabbitMQ `3-management` (`3.13.7`), Windows máy `GIOMUADONGBAC`
- **Ngày thực hiện:** 31/12/2026

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                  # Phần 2 – 8 kỹ thuật vận hành trên 2 dịch vụ nhỏ
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                  # MSSV=dtc245200533
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http         # 18 ca test
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/           # Program.cs, WebApi.csproj, appsettings.json, Dockerfile
│       └── BackendWorker/    # Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile
├── EduSubmitCompose/         # Phần 3 – EduSubmit (Bài 7) trong Docker Compose + BT4 Analytics.Worker
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env                  # MSSV=dtc245200533
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http         # 9 ca test
│   ├── docker/               # 5 Dockerfile (4 bắt buộc + Analytics.Worker.Dockerfile cho BT4)
│   └── src/
├── anh/                      # B1..B6, PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4, B7
└── README.md
```

---

## 2. Kết quả kiểm thử chính

### Phần 2 – OpsDemo (B1–B3, O9, O11)
- **B1 (chạy tay `dotnet run`):** `WebApi` và `BackendWorker` cùng chạy trên máy `GIOMUADONGBAC` (PID Backend `22720`). `GET /api/status` trả `200 OK` (`elapsedMs: 249`), `/health` và `/health/ready` trả `200 Healthy`.
- **B2 (Docker Compose):** 2 container `opsdemo-dtc245200533-backendworker-1` và `opsdemo-dtc245200533-webapi-1` đều `(healthy)`. `GET /api/config` trả `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"`. `GET /api/status` cho 2 mã máy khác nhau (`webapi: "a74853624bf0"`, `backend: "bd634ac94063"`, `processId: 1`).
- **B3 (Retry + backoff + jitter):** Sau `POST /admin/fault` `{ "mode": "fail", "count": 2 }`, `GET /api/status` vẫn trả **`200 OK`** (`elapsedMs: 1507`). Log `webapi-1` ghi rõ:
  - `[dtc245200533] Thu lai lan 1 sau 1159 ms. Ly do: HTTP 503`
  - `[dtc245200533] Thu lai lan 2 sau 324 ms. Ly do: HTTP 503`
  - `[dtc245200533] /api/status OK sau 1506 ms`
- **O9-3 (`slow` 3000ms):** `200 OK`, `elapsedMs: 2984` (vượt `AttemptTimeout` 2s nên tự thử lại thành công).
- **O9-4 (`fail` x 10):** `503 Service Unavailable`, detail: `"Da thu toi da 4 lan trong 4763 ms. Loi cuoi: HttpRequestException"`.
- **O11 (`stop` vs `kill`):** `docker compose stop backendworker` gửi `SIGTERM`, log ghi `[dtc245200533] Worker dang dung (SIGTERM)... Tam biet!`. `docker compose kill backendworker` gửi `SIGKILL`, `docker compose ps -a` ghi **`Exited (137)`**.
- **Kích thước image:** `opsdemo-dtc245200533-webapi` = `343MB`, `backendworker` = `342MB` (nhỏ hơn gần 4 lần so với `sdk:10.0` = `1.3GB`).

### Phần 3 – EduSubmitCompose (B4–B6)
- **B4 (`docker compose ps`):** 4 container `edusubmit-dtc245200533-*` đều `Up`, trong đó 3 container `(healthy)` (`rabbitmq`, `submission-api`, `notification-api`), `grading-worker` chỉ `Up` (không mở cổng HTTP).
- **B5 (`realtime-client` + RabbitMQ Connections):**
  - `realtime-client` kết nối SignalR tới `http://notification-api:8080/hubs/submissions`, nộp `53301` (`status=Processing`), sau 2 giây nhận `score=8`.
  - Trang RabbitMQ (`rabbit@rmq-dtc245200533`) tab **Connections** hiển thị `Notification.Api-dtc245200533` và `Grading.Worker-dtc245200533`.
- **B6 (`requests.http`):**
  - Ca 1–2 (`/health`): `200 Healthy` cả 2 API.
  - Ca 3 (`GET /` Notification.Api): `machine: "98213221b1a0"` (mã container).
  - Ca 4 (`POST /api/submissions`): `202 Accepted`, `submissionId: 53302`, `status: "Processing"`.
  - Ca 5 (`GET /api/submissions/53302/notifications`): `200 OK`, `score: 8`, `status: "Graded"`.
  - Ca 6 (`GET /api/submissions/53302`): `200 OK`, vẫn `"Processing"` (đúng thiết kế Bài 7).
  - Ca 7 (`99999`): `404 Not Found`. Ca 8 (JSON hỏng): `400 Bad Request`.

---

## 3. Kết quả phá thử PT1–PT4

| Ca | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| --- | --- | --- | --- | --- |
| **PT1a** (OpsDemo, `lose-reply`, **không có** `Idempotency-Key`) | Backend đã tạo task nhưng trả 500; WebApi retry POST nên có thể tạo trùng 2 task giống nhau. | `POST /api/jobs` trả `201`, `jobId: 53301`, `taskNo: 2`, `replay: false`. `GET /api/tasks` cho **`count: 2`** gồm **2 task trùng nhau** (`taskNo: 1` và `taskNo: 2`) cùng `jobId: 53301`. Log `webapi-1` ghi `Thu lai lan 1 sau 476 ms. Ly do: HTTP 500`. | Đây là lỗi **bỏ sót khi gửi (send-omission)**: Backend đã xử lý xong nhưng phản hồi bị mất (trả 500). Vì `StandardResilienceHandler` mặc định retry cả `POST`, WebApi gửi lại lần 2. Không có `Idempotency-Key` nên Backend không nhận ra yêu cầu trùng và tạo task thứ 2. | `PT1a.png` |
| **PT1b** (OpsDemo, `lose-reply`, **có** `Idempotency-Key: dtc245200533-bai-01`) | Lần 1 tạo task và trả 500; khi WebApi retry cùng khóa, Backend nhận ra khóa cũ và trả lại kết quả cũ, không tạo task mới. | `POST /api/jobs` trả `200`, `jobId: 53302`, `taskNo: 3`, **`replay: true`**. `GET /api/tasks` cho **`count: 3`** — chỉ tăng thêm **đúng 1 task** (`taskNo: 3`) cho `jobId: 53302`. Log `webapi-1` ghi `Thu lai lan 1 sau 1348 ms. Ly do: HTTP 500` → `Backend 200`. | Nhờ header `Idempotency-Key`, thao tác trở nên **lũy đẳng (idempotent)**: lần gọi lại cùng khóa chỉ trả về kết quả đã lưu (`replay: true`) mà không tạo bản ghi trùng. | `PT1b.png` |
| **PT2a / PT2b** (EduSubmit, dừng rồi bật lại `grading-worker`) | Người dùng vẫn nộp được bài (202 Processing) nhưng không nhận được điểm ngay; job nằm chờ trong hàng đợi bền. Khi bật lại worker sẽ chấm bù đúng thứ tự. | Lúc dừng worker: `realtime-client` (`53303`) báo `Qua thoi gian cho thong bao SubmissionGraded.`. Nộp thêm `53304`, `53305` đều `202 Processing`. RabbitMQ tab **Queues** hiện `edusubmit.grading.jobs` (`Features: D`, **`Consumers: 0`**, **`Ready: 3`**). Sau khi `start grading-worker`, worker chấm bù đúng thứ tự FIFO: `53303` (`08:47:03`), `53304` (`08:47:05`), `53305` (`08:47:07`), tất cả `score=8`. | **Lỗi một phần (partial failure):** worker sập nhưng `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn sống. Vì hàng đợi `edusubmit.grading.jobs` có `durable=true` (`D`) và message `Persistent=true`, không có bài nào bị mất; khi worker lên lại, các bài tồn đọng được tiêu thụ đúng thứ tự. | `PT2a.png`, `PT2b.png` |
| **PT3a / PT3b** (EduSubmit, dừng rồi bật lại `rabbitmq`) | `POST /api/submissions` sẽ lỗi vì RabbitMQ là phụ thuộc chung, nhưng `/health` vẫn Healthy. Khi bật lại RabbitMQ hệ thống sẽ hoạt động lại. | Lúc dừng RabbitMQ: ca 9 trả **`500 Internal Server Error`**, trong khi ca 1 `GET /health` vẫn trả **`200 Healthy`**, `docker compose ps` vẫn ghi `submission-api-1` và `notification-api-1` là `(healthy)`. Sau khi `start rabbitmq`, `realtime-client` nộp bài `53307` nhận `score=8` sau 2 giây. | `RabbitMQ` là **phụ thuộc chung (shared dependency)**. Endpoint `/health` hiện chỉ kiểm tra liveness (tiến trình còn chạy) chứ không kiểm tra readiness (kết nối được RabbitMQ hay không). Sau khi bật lại RabbitMQ, client tự khôi phục kết nối nên bài mới (`53307`) xử lý bình thường. | `PT3a.png`, `PT3b.png` |
| **PT4** (EduSubmit, đặt `RabbitMq__HostName: localhost` cho `grading-worker`) | Worker sẽ lỗi không kết nối được RabbitMQ và thoát, vì `localhost` trong container trỏ về chính container đó. | `docker compose ps -a` ghi `edusubmit-dtc245200533-grading-worker-1` **`Exited (139)`**. Log ghi `System.Net.Sockets.SocketException (111): Connection refused`. Đã khôi phục lại `rabbitmq` trong `compose.yaml` và xác nhận container `Up` bình thường. | Trong Docker Compose, mỗi container có network namespace riêng nên `localhost` là chính container `grading-worker` (không có RabbitMQ). Ở Bài 7 chạy tay trên cùng máy Windows nên `localhost` dùng được; trong Compose phải dùng tên service **`rabbitmq`**. | `PT4.png` |

---

## 4. Phần 5 – Bài tập cộng điểm (BT4 – `Analytics.Worker`)

- Đã thêm `docker/Analytics.Worker.Dockerfile` và service `analytics-worker` (`profiles: ["bonus"]`) vào `EduSubmitCompose/compose.yaml`, **không sửa code `Grading.Worker` hay `Notification.Api`**.
- Kiểm thử bằng bài nộp `53308`: log `analytics-worker-1` ghi nhận cả `submission.received` (`da nhan 1 bai, da cham 0 bai`) và `submission.graded` (`Score: 10`, `da nhan 1 bai, da cham 1 bai`).
- Trang RabbitMQ **Exchanges → `edusubmit.submission.events` → Bindings** hiển thị đủ 3 binding:
  1. `edusubmit.analytics.submission-events` ← `submission.graded`
  2. `edusubmit.analytics.submission-events` ← `submission.received`
  3. `edusubmit.notifications.submission-graded` ← `submission.graded`
- Ảnh minh chứng: **`anh/B7.png`**.

---

## 5. Tổng hợp ảnh minh chứng (`anh/`)

| Ảnh | Nội dung |
| --- | --- |
| `B1.png` | OpsDemo chạy tay 2 terminal `dotnet run` + ca 4 `200 OK` |
| `B2.png` | OpsDemo Compose `docker compose ps` (2 container healthy) + ca 3 `docker-compose` + ca 4 |
| `B3.png` | OpsDemo Retry: ca 6 `200 OK` (`elapsedMs: 1507`) + log `Thu lai lan 1, lan 2` |
| `B4.png` | EduSubmitCompose `docker compose ps` (4 container Up, 3 healthy) |
| `B5.png` | `realtime-client` trong container (`53301`, `score=8`) + RabbitMQ Connections thật |
| `B6.png` | EduSubmitCompose kiểm thử `requests.http` (ca 3, 4, 5 `Graded`, 6 `Processing`) |
| `PT1a.png` | OpsDemo `lose-reply` không có `Idempotency-Key` (trùng 2 task) |
| `PT1b.png` | OpsDemo `lose-reply` có `Idempotency-Key` (`replay: true`, không trùng) |
| `PT2a.png` | EduSubmit dừng `grading-worker` (`realtime-client` timeout + RabbitMQ Queues thật: `Ready: 3`, `Consumers: 0`) |
| `PT2b.png` | EduSubmit bật lại `grading-worker` chấm bù `53303`, `53304`, `53305` |
| `PT3a.png` | EduSubmit dừng `rabbitmq` (ca 9 lỗi `500`, ca 1 `/health` vẫn `200 Healthy`) |
| `PT3b.png` | EduSubmit bật lại `rabbitmq` (nộp `53307` nhận `score=8`) |
| `PT4.png` | Đặt `RabbitMq__HostName: localhost` (`Exited 139`, `Connection refused`, đã sửa lại `rabbitmq`) |
| `B7.png` | BT4 `Analytics.Worker` log + RabbitMQ Exchange Bindings thật |

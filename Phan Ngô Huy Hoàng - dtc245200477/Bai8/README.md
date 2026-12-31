# Bài 8 – Vận hành hệ thống phân tán: Nhiều tiến trình, Docker Compose, Quan sát và Xử lý lỗi

- **Sinh viên:** Phan Ngô Huy Hoàng
- **MSSV:** `dtc245200477`
- **Lớp:** CNTTK23C
- **Nhánh Git:** `bai8` (tách sạch từ `upstream/main`)

## Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                          # Phần 2: Hai dịch vụ nhỏ WebApi (:5000) -> BackendWorker (:5100)
│   ├── OpsDemo.slnx
│   ├── compose.yaml                  # Chạy 2 container opsdemo-dtc245200477-webapi-1 & backendworker-1
│   ├── .env                          # MSSV=dtc245200477
│   ├── .dockerignore
│   ├── .gitignore                    # Kèm !.env để đưa .env lên GitHub
│   ├── requests.http                 # 18 ca kiểm thử REST Client
│   └── src/
│       ├── Shared/StudentInfo.cs     # MSSV=dtc245200477, IdBase=47700 (job từ 47701)
│       ├── WebApi/                   # Cấu hình phân lớp, /health, /health/ready, Resilience retry, POST /api/jobs
│       └── BackendWorker/            # Công tắc lỗi (/admin/fault), TaskStore lũy đẳng, BackgroundService, StopAsync
├── EduSubmitCompose/                 # Phần 3 & 5: EduSubmit chạy bằng Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                  # RabbitMQ + Submission.Api + Notification.Api + Grading.Worker + Analytics.Worker + Client
│   ├── .env                          # MSSV=dtc245200477
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                 # 9 ca kiểm thử REST Client
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Analytics.Worker.Dockerfile       # BT4
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src/                          # Code Bài 7 + /health (E2) + BT3 (retry RabbitMQ, 503 Failed) + BT4 (Analytics.Worker)
├── anh/                              # Ảnh minh chứng B1–B7, PT1a–PT4
└── README.md
```

---

## Phần 2 – OpsDemo (8 kỹ thuật vận hành)

### 1. Chạy tay bằng `dotnet run` (O1–O6)

- **O1:** Solution `OpsDemo.slnx` gồm 2 project `net10.0` dùng chung `src/Shared/StudentInfo.cs` qua `<Compile Include="..\Shared\StudentInfo.cs" Link="StudentInfo.cs" />`.
- **O3 (B1):** Hai tiến trình chạy trên cùng máy thật (`webapi: "ADMIN-PC"`, `backend.backend: "ADMIN-PC"`). Khi tắt `BackendWorker`, `WebApi` vẫn sống và trả `503 Service Unavailable` (`"Sau 4138 ms. Loi: HttpRequestException"`) thay vì sập toàn bộ.

![B1 - OpsDemo 2 terminal dotnet run va Ca 4](anh/B1.png)

- **O4 – Cấu hình phân lớp:** Kiểm chứng thứ tự ưu tiên tăng dần (`AddEnvironmentVariables("DEMO_")` → `AddCommandLine(args)` nạp lại để giữ quyền cao nhất):

| Nguồn cấu hình khi chạy `WebApi` | Kết quả `runMode` ở `/api/config` |
|---|---|
| Chỉ `appsettings.json` | `"appsettings.json"` |
| Thêm `$env:DEMO_RunMode="bien-moi-truong"` | `"bien-moi-truong"` |
| Giữ `DEMO_RunMode`, thêm `-- --RunMode=dong-lenh` | `"dong-lenh"` |
| Trong Docker Compose (`DEMO_RunMode=docker-compose`) | `"docker-compose"` |

- **O5 – Health check:** `/health` (`Predicate = _ => false`) kiểm tra tiến trình còn sống (`200 Healthy` kể cả khi Backend tắt); `/health/ready` kiểm tra `BackendReachableCheck` qua `HttpClient` riêng `"BackendNoRetry"` (`200 Healthy` khi Backend bật, `503 Unhealthy` khi Backend tắt).
- **O6 – `BackendWorker` đầy đủ:** Công tắc lỗi `POST /admin/fault` (`fail`, `slow`, `lose-reply`), dịch vụ nền `DemoWorkerService` xử lý task mỗi `5` giây và `StopAsync` xử lý nốt việc khi dừng êm (`ShutdownTimeout = 8s`).

### 2. Đóng gói Docker & Docker Compose (O7–O8, B2)

- **O7:** Dockerfile 2 giai đoạn dùng `mcr.microsoft.com/dotnet/sdk:10.0` để restore/publish rồi chỉ chép kết quả sang `mcr.microsoft.com/dotnet/aspnet:10.0` (~`342–343 MB` thay vì `1.3 GB`). Vì image `aspnet:10.0` không có `curl`, `HEALTHCHECK` gọi `dotnet <App>.dll --health`.
- **O8 (B2):** `compose.yaml` dùng biến `MSSV=dtc245200477` từ `.env`, ghi đè `BackendUrl=http://backendworker:8080` bằng **tên service** trong mạng nội bộ Compose, và dùng `depends_on: backendworker: condition: service_healthy`. Trong phản hồi Ca 4, `webapi` (`f448585ff166`) và `backend.backend` (`3cbe7d3f9c9f`) mang 2 mã container 12 ký tự khác nhau (`processId: 1`).

![B2 - docker compose ps 2 container healthy va Ca 3](anh/B2.png)

### 3. Timeout, Retry, Idempotency-Key và Dừng êm (O9–O11, B3)

- **O9 (B3):** Gắn `AddStandardResilienceHandler` cho `"Backend"` với `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, backoff hàm mũ (`Delay = 1s`) + `UseJitter = true` (bỏ `client.Timeout = 5s` để không cắt ngang chuỗi retry):
  - **Ca 5 (`fail` × 2) → Ca 6:** Người dùng vẫn nhận `200 OK` (`elapsedMs: 2163`), log `webapi-1` ghi `Thu lai lan 1 sau 620 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 1431 ms. Ly do: HTTP 503`.
  - **Ca 7 (`slow` 3000 ms × 1) → Ca 8:** `AttemptTimeout = 2s` ngắt lần 1 (`Thu lai lan 1 sau 466 ms. Ly do: TimeoutRejectedException`), lần 2 thành công (`200 OK`, `elapsedMs: 2502`).
  - **Ca 9 (`fail` × 10) → Ca 10:** Thử đủ `4` lần (1 đầu + 3 thử lại sau `983 ms`, `698 ms`, `1857 ms`) rồi trả `503` (`"Da thu toi da 4 lan trong 3552 ms. Loi cuoi: HttpRequestException"`).

![B3 - Ca 6 200 OK va log retry voi jitter](anh/B3.png)

- **O10:** `POST /api/jobs` gán `jobId` tăng dần từ `47701` và chuyển tiếp header `Idempotency-Key` sang `/api/tasks`. Ca 18 trả `201` (`jobId: 47701`), Ca 16 chuyển `"done": true` sau chu kỳ `5s`, Ca 17 JSON hỏng trả `400 Bad Request`.
- **O11 (Dừng êm, giết ngay, quan sát):**
  - `docker compose stop backendworker` (gửi `SIGTERM`): `.NET` gọi `StopAsync`, log `[dtc245200477] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 1 task. Tam biet!` rồi thoát mã `0`.
  - `docker compose kill backendworker` (gửi `SIGKILL`): tiến trình chết ngay, không kịp ghi log dừng êm, `docker compose ps -a` ghi `Exited (137)`.
  - `docker stats`: `webapi-1` dùng `30.67MiB`, `backendworker-1` dùng `23.31MiB`.
  - `docker images`: `opsdemo-dtc245200477-webapi` (`343MB`), `opsdemo-dtc245200477-backendworker` (`342MB`) so với `sdk:10.0` (`1.3GB`).

---

## Phần 3 – EduSubmit trong Docker Compose (`EduSubmitCompose`)

- **E1–E5 (B4):** Giữ nguyên nghiệp vụ EduSubmit Bài 7, thêm `/health` và `--health` cho `Submission.Api` & `Notification.Api`, đóng 4 Dockerfile (hai API dùng `aspnet:10.0`, `Grading.Worker` & `Submission.RealtimeClient` dùng `runtime:10.0`). RabbitMQ dùng `rabbitmq:3-management` với `hostname: rmq-dtc245200477` và healthcheck `rabbitmq-diagnostics -q check_port_connectivity`.

![B4 - docker compose ps EduSubmit 4 container Up 3 healthy](anh/B4.png)

- **E6 (B5):** Chạy `docker compose run --rm realtime-client` (profile `client`, truyền tham số `http://submission-api:8080` `http://notification-api:8080`): nộp thành công `submission 47701` và nhận thông báo SignalR `score=8` sau 2 giây. Trên RabbitMQ Management (`rabbit@rmq-dtc245200477`), tab **Connections** hiển thị `Grading.Worker-dtc245200477` và `Notification.Api-dtc245200477`.

![B5 - realtime-client nhan diem qua SignalR va tab Connections](anh/B5.png)

- **E7 (B6):** Kiểm thử 8 ca đầu trong `EduSubmitCompose/requests.http` với `@id = 47702`:

| Ca | Yêu cầu | Mong đợi | Thực tế |
|---|---|---|---|
| 1 | `GET http://localhost:5200/health` | `200 Healthy` | `200 Healthy` |
| 2 | `GET http://localhost:5300/health` | `200 Healthy` | `200 Healthy` |
| 3 | `GET http://localhost:5300/` | `machine` là mã container | `"machine":"31d483872e2c"` |
| 4 | `POST http://localhost:5200/api/submissions` | `202 Processing` | `202 {"submissionId":47702,"status":"Processing",...}` |
| 5 | `GET .../47702/notifications` (sau ~2s) | `200 Graded + score` | `200 {"submissionId":47702,"studentId":"dtc245200477","score":8,"status":"Graded",...}` |
| 6 | `GET .../api/submissions/47702` | `200 Processing` | `200 {"submissionId":47702,"status":"Processing"}` |
| 7 | `GET .../api/submissions/99999` | `404` | `404 Not Found` |
| 8 | `POST` JSON hỏng | `400` | `400 Bad Request` |

![B6 - VS Code REST Client Ca 5 200 Graded](anh/B6.png)

---

## Phần 4 – Phá thử PT1–PT4

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi” (`lose-reply`)

1. **Dự đoán trước khi chạy:**
   - **PT1a (không có `Idempotency-Key`):** `BackendWorker` đã xử lý xong task đầu tiên rồi trả `500`. Do `StandardResilienceHandler` mặc định retry mọi phương thức HTTP (kể cả `POST`), `WebApi` sẽ thử lại khiến `BackendWorker` nhận yêu cầu thứ hai và tạo thêm một task trùng lặp cho cùng `jobId`.
   - **PT1b (có `Idempotency-Key: dtc245200477-bai-01`):** `WebApi` vẫn thử lại khi nhận `500` ở lần đầu, nhưng chuyển tiếp cùng `Idempotency-Key`. `BackendWorker` tra trong `_byKey`, nhận ra khóa đã tồn tại nên trả lại kết quả cũ (`replay: true`) mà không tạo thêm task mới.
2. **Ảnh chụp:**

![PT1a - lose-reply khong co Idempotency-Key tao 2 task trung](anh/PT1a.png)

![PT1b - lose-reply co Idempotency-Key chi tao 1 task va replay true](anh/PT1b.png)

3. **Kết quả thật:**
   - **PT1a (`jobId: 47702`, không có khóa):** `webapi-1` nhận `HTTP 500` từ Backend, chờ `1290 ms` rồi thử lại (`Thu lai lan 1 sau 1290 ms. Ly do: HTTP 500`). `Ca 13` trả `201` (`taskNo: 2`, `elapsedMs: 1317`). Kiểm tra `Ca 16` (`GET /api/tasks`) thấy **`count: 2`**, gồm cả `taskNo: 1` và `taskNo: 2` đều mang `jobId: 47702`.
   - **PT1b (`jobId: 47703`, có `Idempotency-Key: dtc245200477-bai-01`):** Backend xử lý `task #3` rồi giả lập mất phản hồi (`500`). `webapi-1` thử lại sau `907 ms`, Backend log `TRUNG KHOA - tra lai ket qua cu`, `Ca 15` trả `200` với `"replay": true`, `taskNo: 3`. Kiểm tra `Ca 16` thấy **`count: 3`** (chỉ tăng đúng `1` task mới `#3` cho `job=47703`).
4. **Giải thích:** Đúng như dự đoán. `lose-reply` mô phỏng dạng lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán: máy chủ đã thực hiện xong tác vụ nhưng phản hồi không tới được máy khách. Khi `WebApi` tự động retry `POST` (một thao tác **không tự nhiên lũy đẳng**), việc gửi lại tạo tác dụng phụ lặp (`2` task cho `jobId 47702`). Header `Idempotency-Key` giúp máy chủ nhận diện yêu cầu gửi lại dựa trên khóa duy nhất do client gắn kèm và biến `POST /api/tasks` thành thao tác **lũy đẳng (idempotent)** — thực hiện nhiều lần cho kết quả trạng thái như đúng 1 lần.

---

### PT2 – EduSubmit: Dừng `Grading.Worker`

1. **Dự đoán trước khi chạy:**
   - Khi dừng `grading-worker`, `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy bình thường. Người dùng nộp bài vẫn nhận `202 Processing` ngay, nhưng `realtime-client` (chạy với `--no-deps` để Compose không tự bật lại worker) sẽ chờ hết `15` giây rồi báo quá thời gian.
   - Các bài nộp không bị mất mà tích tụ trong hàng đợi bền `edusubmit.grading.jobs` (`Consumers: 0`, `Ready: 3`). Khi bật lại `grading-worker`, worker sẽ lần lượt chấm bù cả 3 bài theo đúng thứ tự FIFO.
2. **Ảnh chụp:**

![PT2a - realtime-client timeout va tab Queues Ready 3 Consumers 0](anh/PT2a.png)

![PT2b - grading-worker bat lai cham bu 47703 47704 47705](anh/PT2b.png)

3. **Kết quả thật:**
   - `docker compose run --rm --no-deps realtime-client` nộp `47703` (`status=Processing`), chờ `15` giây rồi in `Qua thoi gian cho thong bao SubmissionGraded.`. Hai lần gửi Ca 4 tiếp theo đều nhận ngay `202 Processing` với `submissionId: 47704` và `47705`.
   - Trên tab **Queues** của RabbitMQ (`rabbit@rmq-dtc245200477`), hàng đợi `edusubmit.grading.jobs` (`durable: true`, biểu tượng `D`) hiển thị **`Ready: 3`**, **`Consumers: 0`**, **`Total: 3`**.
   - Sau `docker compose start grading-worker`, worker kết nối lại và chấm tuần tự từng bài (`2s`/bài): `47703` (`10:07:58`), `47704` (`10:08:00`), `47705` (`10:08:02`, đều `score=8`), `notification-api-1` cũng nhận đủ 3 sự kiện tương ứng.
4. **Giải thích:** Đúng như dự đoán. Đây là minh họa **lỗi một phần (partial failure)** trong hệ thống hướng sự kiện: chỉ bộ phận chấm bài dừng trong khi tiếp nhận bài và thông báo vẫn hoạt động độc lập. Nhờ RabbitMQ đóng vai trò bộ đệm trung gian với **hàng đợi bền (`durable: true`)** và thông điệp lưu đĩa (`Persistent = true`), `3` bài nộp được giữ an toàn cho tới khi worker sống lại và tiêu thụ theo đúng thứ tự vào trước ra trước (FIFO).

---

### PT3 – EduSubmit: Dừng RabbitMQ

1. **Dự đoán trước khi chạy:**
   - Vì RabbitMQ là **phụ thuộc chung**, khi `rabbitmq` dừng: Ca 9 (`POST /api/submissions`) gọi tới RabbitMQ sẽ lỗi (`500`), nhưng Ca 1 (`GET /health` của `Submission.Api`) vẫn trả `200 Healthy` do `/health` chỉ kiểm tra tiến trình web còn sống.
   - Khi bật lại `rabbitmq`, nhờ `RabbitMQ.Client` bật cơ chế tự phục hồi kết nối mặc định, `grading-worker` và `notification-api` sẽ tự kết nối lại và bài nộp mới sau đó sẽ chấm bình thường.
2. **Ảnh chụp:**

![PT3a - rabbitmq stopped Ca 9 loi 500 Ca 1 van 200 Healthy](anh/PT3a.png)

![PT3b - bat lai RabbitMQ cham duoc 47707 va 47706 ket Processing](anh/PT3b.png)

3. **Kết quả thật:**
   - Sau `docker compose stop rabbitmq`: Ca 9 trả **`500 Internal Server Error`** (`BrokerUnreachableException` tại `Submission.Api/Program.cs`), trong khi Ca 1 (`GET /health`) vẫn trả **`200 Healthy`**. `docker compose ps` chỉ còn 3 container `.NET` (`ps -a` hiện `rabbitmq-1 Exited (0)`).
   - Sau `docker compose start rabbitmq` và chờ `25` giây (`rabbitmq-1` lên `healthy`): chạy `realtime-client` nộp `submission 47707` và nhận được **`score=8`** qua SignalR (cho thấy `grading-worker-1` và `notification-api-1` đã tự kết nối lại). Tuy nhiên khi kiểm tra Ca 6 với mã `47706` (bài bị lỗi 500 ở bước 2), `Submission.Api` vẫn trả **`200 {"submissionId":47706,"status":"Processing"}`**.
4. **Giải thích:** Đúng với dự đoán, đồng thời bộc lộ một thiếu sót ở bản Bài 7: `Submission.Api` lưu `"Processing"` vào `SubmissionStore` **trước** khi gọi RabbitMQ và không bắt ngoại lệ khi publish thất bại, nên bài `47706` bị kẹt vĩnh viễn ở trạng thái `"Processing"` dù chưa từng vào hàng đợi (lỗi này được xử lý ở **BT3**). Ngoài ra, `/health` chỉ hỏi trạng thái sống của tiến trình (*liveness*), không hỏi khả năng kết nối RabbitMQ (*readiness*), nên dù hệ thống không nhận được bài mới thì `/health` vẫn báo `Healthy`.

---

### PT4 – EduSubmit: Đặt `localhost` cho worker

1. **Dự đoán trước khi chạy:** Trong container `grading-worker-1`, `localhost` trỏ tới chính container `grading-worker-1`, không có dịch vụ RabbitMQ nào mở cổng `5672` bên trong nó. Do đó worker sẽ văng `BrokerUnreachableException` (`SocketException: Connection refused`) và thoát ngay với mã lỗi khác `0`.
2. **Ảnh chụp:**

![PT4 - RabbitMq__HostName localhost lam grading-worker Exited 139](anh/PT4.png)

3. **Kết quả thật:**
   - Khi đổi `RabbitMq__HostName: localhost` trong `compose.yaml` và chạy `docker compose up -d`: chỉ riêng `grading-worker-1` bị tạo lại; sau vài giây `docker compose ps -a` ghi `edusubmit-dtc245200477-grading-worker-1 Exited (139)` và log ghi `System.Net.Sockets.SocketException (111): Connection refused` tại `Grading.Worker/Program.cs:line 20`.
   - Đã **khôi phục lại** `RabbitMq__HostName: rabbitmq` trong `compose.yaml`, chạy `docker compose up -d` và xác nhận `grading-worker-1` chạy lại (`Up`), sau đó `docker compose down`.
4. **Giải thích:** Đúng như dự đoán. Trong Bài 7 khi chạy trực tiếp trên máy thật, cả RabbitMQ (publish cổng `5672` ra host) và `Grading.Worker` đều dùng chung loopback của máy thật nên `localhost` hoạt động. Trong Docker Compose, mỗi container có network namespace và loopback `127.0.0.1` riêng biệt; các container phải gọi nhau qua **tên service** (`rabbitmq`) để DNS nội bộ của Compose phân giải tới đúng container RabbitMQ.

---

## Phần 5 – Bài tập mở rộng (BT3 & BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt

- **Retry khi kết nối RabbitMQ (`Grading.Worker/Program.cs`):** Bổ sung `ConnectWithRetryAsync` thử lại tối đa `4` lần với exponential backoff (`1s, 2s, 4s, 8s`) cộng jitter ngẫu nhiên (đúng kỹ thuật Bước O9). Khi thử bật `grading-worker` trước `rabbitmq` (`docker compose up -d --no-deps grading-worker`), log ghi rõ 4 nhịp thử lại (`1264 ms`, `1824 ms`, `4026 ms`, `8115 ms`) rồi tự kết nối ngay khi `rabbitmq` sẵn sàng.
- **Tự khởi động lại khi gặp lỗi (`compose.yaml`):** Thêm `restart: on-failure` cho các dịch vụ (`rabbitmq`, `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`).
- **Đánh dấu `Failed` và trả `503` (`Submission.Api/Program.cs`):** Thêm `MarkFailed(submissionId)` vào `SubmissionStore`; bọc thao tác publish RabbitMQ trong `try/catch` để đánh dấu `"Failed"` và trả `503 Service Unavailable` kèm thông báo lỗi rõ ràng. Khi dừng RabbitMQ và gửi `POST /api/submissions`, API trả `503` (`"Bai nop 47702 da duoc danh dau Failed. Loi: BrokerUnreachableException: ..."`) và `GET /api/submissions/47702` trả đúng `{"submissionId":47702,"status":"Failed"}`.

### BT4 – Đưa `Analytics.Worker` vào Compose

- Tạo [Analytics.Worker.Dockerfile](EduSubmitCompose/docker/Analytics.Worker.Dockerfile) (chép khuôn từ `Grading.Worker.Dockerfile`, đổi project sang `Analytics.Worker`) và khai báo service `analytics-worker` trong [compose.yaml](EduSubmitCompose/compose.yaml) mà **không sửa `Grading.Worker`**.
- Chạy `realtime-client` (`submissionId: 47701`): `analytics-worker-1` nhận cả 2 sự kiện và in `Thong ke: da nhan 1 bai, da cham 1 bai`. Trên trang quản trị RabbitMQ, mục **Bindings** của exchange `edusubmit.submission.events` hiển thị đủ `edusubmit.analytics.submission-events` (`submission.received`, `submission.graded`) và `edusubmit.notifications.submission-graded` (`submission.graded`).

![B7 - BT3 retry 503 Failed va BT4 Analytics.Worker Bindings](anh/B7.png)

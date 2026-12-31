# BÁO CÁO THỰC HÀNH BÀI 8: VẬN HÀNH HỆ THỐNG PHÂN TÁN & DOCKER COMPOSE

* **Họ và tên:** Phạm Vũ Quang Hưng
* **MSSV:** `dtc245200483`
* **Cấu trúc thư mục `Bai8`:**
  * `OpsDemo/` (Phần 2 – Bài 1)
  * `EduSubmitCompose/` (Phần 3 – Bài 2)
  * `anh/` (Ảnh minh chứng từng bước `B1...B6`, `PT1a...PT4`, và ảnh các bước)
  * `README.md`

---

## PHẦN 1: CHUẨN BỊ (BƯỚC 0)

* **Kiểm tra môi trường:**
  * `.NET SDK`: `10.0.403`
  * `Docker`: `29.9.2`, `Docker Compose`: `v5.6.1`
  * Đã có sẵn 4 image yêu cầu: `mcr.microsoft.com/dotnet/sdk:10.0`, `mcr.microsoft.com/dotnet/aspnet:10.0`, `mcr.microsoft.com/dotnet/runtime:10.0`, `rabbitmq:3-management`.

---

## PHẦN 2: BÀI 1 — `OpsDemo` (TÁM KỸ THUẬT VẬN HÀNH)

### Bước O1 – Tạo solution, hai project và tệp MSSV dùng chung
* **Thao tác:** Tạo `OpsDemo.slnx` với `WebApi` (`5000`), `BackendWorker` (`5100`), tệp dùng chung `src/Shared/StudentInfo.cs` (`Mssv = "dtc245200483"`, `IdBase = 48300`, `Tag = "[dtc245200483]"`), cấu hình `launchSettings.json`, `appsettings.json` và `.gitignore`.
* **Kiểm tra (`O1-1`, `O1-2`):** `dotnet build` đạt `0 Warning(s), 0 Error(s)`; `OpsDemo.slnx` có đủ 2 project.
* **Minh chứng:**
  ![Bai1_O1 - Tạo solution OpsDemo và StudentInfo.cs](anh/Bai1_O1.png)

---

### Bước O2 – `BackendWorker`: một API nhỏ để được gọi
* **Thao tác:** Viết endpoint `/` và `/api/work` (đếm số lần gọi bằng `Interlocked.Increment`) trong `src/BackendWorker/Program.cs`, chạy trên cổng `5100`.
* **Kiểm tra (`O2-1` – `O2-3`):** `GET /` trả câu chào có `[dtc245200483]`; `GET /api/work` trả JSON `student`, `backend`, `processId`, `calls: 1`; terminal ghi log có cấu trúc `[dtc245200483] Nhan GET /api/work lan 1`.
* **Minh chứng:**
  ![Bai1_O2 - BackendWorker API nhỏ](anh/Bai1_O2.png)

---

### Bước O3 – `WebApi` gọi `BackendWorker` qua HTTP (`B1`)
* **Thao tác:** Cấu hình `AddHttpClient("Backend")` đọc `BackendUrl` (`http://localhost:5100`), viết `GET /api/status` đo `elapsedMs` và bắt lỗi trả `503`. Tạo `requests.http` với ca 4.
* **Kiểm tra (`O3-1` – `O3-3`):**
  * `O3-1`, `O3-2`: Ca 4 trả `200`, `webapi` và `backend.backend` cùng tên máy `DESKTOP-P5FMOGL`.
  * `O3-3`: Tắt `BackendWorker`, gửi lại ca 4 nhận `503 Backend khong tra loi` (`HttpRequestException`) — minh họa lỗi một phần.
* **Minh chứng (`B1`):**
  ![B1 - 2 terminal dotnet run và phản hồi ca 4 (200)](anh/B1.png)

---

### Bước O4 – Cấu hình phân lớp: nguồn nạp sau thắng nguồn nạp trước
* **Thao tác:** Nạp `AddEnvironmentVariables("DEMO_")` và nạp lại `AddCommandLine(args)` trong `src/WebApi/Program.cs`, thêm `GET /api/config` và ca 3 vào `requests.http`.
* **Kiểm tra (`O4-1` – `O4-4`):**
  * Lần 1 (mặc định): `"runMode":"appsettings.json"`
  * Lần 2 (`$env:DEMO_RunMode="bien-moi-truong"`): `"runMode":"bien-moi-truong"`
  * Lần 3 (`--RunMode=dong-lenh`): `"runMode":"dong-lenh"` (đối số dòng lệnh thắng tất cả)
* **Minh chứng:**
  ![Bai1_O4 - Cấu hình phân lớp 3 nguồn](anh/Bai1_O4.png)

---

### Bước O5 – Health check: “còn sống?” và “làm được việc?”
* **Thao tác:** Thêm chế độ tự khám `--health` cho Docker, `AddHealthChecks()` (`/health`) cho `BackendWorker` và `/health` + `/health/ready` (`BackendReachableCheck` dùng `BackendNoRetry`) cho `WebApi`; thêm ca 1, ca 2 vào `requests.http`.
* **Kiểm tra (`O5-1` – `O5-3`):**
  * `O5-1`, `O5-2`: Cả `BackendWorker` và `WebApi` đều trả `200 Healthy`.
  * `O5-3`: Tắt `BackendWorker` → `/health` vẫn `200 Healthy` (tiến trình còn sống), `/health/ready` trả `503 Unhealthy` (không gọi được phụ thuộc).
* **Minh chứng:**
  ![Bai1_O5 - Health check /health và /health/ready](anh/Bai1_O5.png)

---

### Bước O6 – `BackendWorker` đầy đủ: công tắc lỗi, task, dịch vụ nền, dừng êm
* **Thao tác:** Hoàn thiện `src/BackendWorker/Program.cs` với `FaultSwitch` (`fail`, `slow`, `lose-reply`), `TaskStore` hỗ trợ `Idempotency-Key`, `DemoWorkerService` (log có cấu trúc, `StopAsync` dừng êm với `ShutdownTimeout = 8s`). Thêm ca 5 và ca 11 vào `requests.http`.
* **Kiểm tra (`O6-1` – `O6-3`):**
  * `O6-1`, `O6-3`: Terminal ghi `[dtc245200483] Worker bat dau. PID=21740, May=DESKTOP-P5FMOGL` và `BAT loi gia lap: fail x 2 lan (delay 3000 ms)`.
  * `O6-2`: Gửi ca 5, rồi gọi ca 4 ba lần → lần 1, 2 trả `503` (chưa có retry); lần 3 trả `200`.
* **Minh chứng:**
  ![Bai1_O6 - BackendWorker đầy đủ và công tắc lỗi](anh/Bai1_O6.png)

---

### Bước O7 – `Dockerfile` hai giai đoạn: đóng code vào image
* **Thao tác:** Tạo `.dockerignore`, `src/WebApi/Dockerfile` và `src/BackendWorker/Dockerfile` sử dụng multi-stage build (`sdk:10.0` để restore/publish, `aspnet:10.0` để chạy gọn nhẹ ~340 MB kèm `HEALTHCHECK` dùng `--health`).
* **Minh chứng:**
  ![Bai1_O7 - Dockerfile hai giai đoạn và .dockerignore](anh/Bai1_O7.png)

---

### Bước O8 – `compose.yaml`: chạy hai container bằng một lệnh (`B2`)
* **Thao tác:** Tạo `.env` (`MSSV=dtc245200483`) và `compose.yaml` (`name: opsdemo-${MSSV}`, `webapi` ánh xạ `5000:8080` với `BackendUrl=http://backendworker:8080`, `DEMO_RunMode=docker-compose`, `depends_on: backendworker: condition: service_healthy`; `backendworker` ánh xạ `5100:8080`). Chạy `docker compose up -d --build`.
* **Kiểm tra (`O8-1` – `O8-6`):**
  * `O8-1`, `O8-2`: `backendworker-1` đạt `Healthy` rồi `webapi-1` mới `Started`; `docker compose ps` hiện cả 2 container `opsdemo-dtc245200483-backendworker-1` và `opsdemo-dtc245200483-webapi-1` ở trạng thái `(healthy)`.
  * `O8-3`, `O8-4`: Ca 3 trả `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`; Ca 4 cho thấy `webapi` (`b8d0e5b047bf`) và `backend` (`076f5d36ff6b`) là 2 container độc lập, `processId: 1`.
  * `O8-5`, `O8-6`: Dừng `backendworker` → `/health` vẫn `200 Healthy`, `/health/ready` trả `503 Unhealthy`; bật lại `backendworker` bình thường.
* **Minh chứng (`B2`):**
  ![B2 - docker compose ps 2 container healthy và phản hồi ca 3](anh/B2.png)

---

### Bước O9 – Timeout và retry cho `HttpClient` (`B3`)
* **Thao tác:** Cài `Microsoft.Extensions.Http.Resilience` (`10.11.1`) cho `WebApi`, cấu hình `AddStandardResilienceHandler` (`AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, `BackoffType = Exponential`, `Delay = 1s`, `UseJitter = true`, ghi log `OnRetry` với `[dtc245200483]`). Bổ sung ca 6–10 vào `requests.http` và chạy `docker compose up -d --build`.
* **Kiểm tra (`O9-1` – `O9-5`):**
  * `O9-1`, `O9-2` (Ca 5 → Ca 6): Phản hồi vẫn `200`, `elapsedMs: 1620` (thay vì 503 như O6-2); log `webapi` ghi rõ `Thu lai lan 1 ... Ly do: HTTP 503` và `Thu lai lan 2 ... Ly do: HTTP 503` mang `[dtc245200483]`.
  * `O9-3` (Ca 7 → Ca 8): Backend chậm 3s (> `AttemptTimeout` 2s) 1 lần → `WebApi` thử lại và trả `200` sau `elapsedMs: 2431`.
  * `O9-4` (Ca 9 → Ca 10): Lỗi 10 lần 503 (vượt quá 4 lần thử) → trả `503` `"Da thu toi da 4 lan trong 4144 ms. Loi cuoi: HttpRequestException"`.
  * `O9-5` (Ca 11): `DELETE /admin/fault` trả `204`.
* **Minh chứng (`B3`):**
  ![B3 - Phản hồi ca 6 (200, elapsedMs > 1000) và log retry](anh/B3.png)

---

### Bước O10 – Tạo job qua `POST` và header `Idempotency-Key`
* **Thao tác:** Hoàn thiện `src/WebApi/Program.cs` với endpoint `POST /api/jobs` (sinh `jobId` từ `StudentInfo.IdBase = 48300`, chuyển tiếp header `Idempotency-Key` sang `BackendWorker /api/tasks`). Cập nhật `requests.http` đầy đủ 17 ca + ca 18, chạy `docker compose up -d --build`.
* **Kiểm tra (`O10-1` – `O10-3`):**
  * `O10-1` (Ca 18): Trả `201 Created`, `jobId: 48301`, `taskNo: 1`.
  * `O10-2` (Ca 16): Ban đầu `done: false`; sau ~5 giây dịch vụ nền `DemoWorkerService` xử lý xong nên `done: true`.
  * `O10-3` (Ca 17): JSON hỏng trả `400 Bad Request`.
* **Minh chứng:**
  ![Bai1_O10 - POST /api/jobs và Idempotency-Key](anh/Bai1_O10.png)

---

### Bước O11 – Dừng êm, giết ngay và quan sát
* **Thao tác:** Chạy `docker compose stop backendworker`, kiểm tra `docker compose logs backendworker`, bật lại rồi `docker compose kill backendworker`, kiểm tra `docker compose ps -a`, bật lại rồi chạy `docker stats` và `docker images`.
* **Kiểm tra (`O11-1` – `O11-4`):**
  * `O11-1`: `docker compose stop` gửi tín hiệu `SIGTERM`, `DemoWorkerService.StopAsync` ghi `[dtc245200483] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 1 task. Tam biet!`.
  * `O11-2`: `docker compose kill` gửi `SIGKILL` nên container thoát ngay với trạng thái `Exited (137)`.
  * `O11-3`, `O11-4`: `webapi` dùng ~`34.11MiB` RAM (`343MB` image), `backendworker` dùng ~`18.02MiB` RAM (`342MB` image) nhờ multi-stage build với `aspnet:10.0`.
* **Minh chứng:**
  ![Bai1_O11 - Dừng êm SIGTERM, Exited 137 và docker stats/images](anh/Bai1_O11.png)

---

## PHẦN 4: PHÁ THỬ `PT1` (`OpsDemo`)

| Ca | Dự đoán (trước khi chạy) | Thao tác | Kết quả thực tế | Giải thích | Ảnh |
|:---:|:---|:---|:---|:---|:---:|
| **PT1a** | Khi bật `lose-reply`, lần gửi đầu tiên của `POST /api/jobs` (không có `Idempotency-Key`) vẫn tạo task ở Backend nhưng trả `500`; `WebApi` tự thử lại nên Backend tạo thêm task thứ 2 bị trùng cho cùng 1 `jobId`. | Ca 12 (`lose-reply` x 1) → Ca 13 (`POST /api/jobs` không khóa) → Ca 16 (`GET /api/tasks`). | Ca 13 trả `201 Created` (`jobId: 48302`, `elapsedMs: 1122`, `taskNo: 2`); Ca 16 có `count: 2` gồm **2 task trùng nhau** (`taskNo: 1` và `taskNo: 2`) cùng thuộc `jobId: 48302`. | Đây là lỗi **bỏ sót khi gửi (send-omission)**: `opsdemo-dtc245200483-backendworker-1` đã xử lý xong `task #1` nhưng giả lập mất phản hồi (`500`). `StandardResilienceHandler` trong `opsdemo-dtc245200483-webapi-1` mặc định retry cả `POST`, gửi lại yêu cầu nên tạo thêm `task #2` trùng lặp. | ![PT1a](anh/PT1a.png) |
| **PT1b** | Khi gửi `POST /api/jobs` có header `Idempotency-Key`, lần retry thứ 2 sẽ được Backend nhận ra qua khóa và trả lại kết quả cũ (`replay: true`) thay vì tạo task mới. | Ca 14 (`lose-reply` x 1) → Ca 15 (`POST /api/jobs` có `Idempotency-Key: dtc245200483-bai-01`) → Ca 16 (`GET /api/tasks`). | Ca 15 trả `200 OK` (`jobId: 48303`, `taskNo: 3`, `replay: true`, `elapsedMs: 969`); Ca 16 có `count: 3`, chỉ thêm **1 task duy nhất** (`taskNo: 3`) cho `jobId: 48303`. | Nhờ header `Idempotency-Key` được `WebApi` chuyển tiếp sang `BackendWorker`, `TaskStore` nhận ra khóa đã tồn tại ở lần gọi đầu tiên nên trả lại kết quả cũ (`replay: true`) — đảm bảo tính **lũy đẳng (idempotency)** khi retry `POST`. | ![PT1b](anh/PT1b.png) |

---

## PHẦN 3: BÀI 2 — `EduSubmit` TRONG DOCKER COMPOSE (`EduSubmitCompose`)

### Bước E1 – Chép code Bài 7 sang Bài 8
* **Thao tác:** Chép `src/`, `EventDrivenNotificationSystem.slnx` và `.gitignore` từ `Bai7/EventDrivenNotificationSystem` sang `Bai8/EduSubmitCompose/`, xóa `bin/` và `obj/`, kiểm tra `StudentInfo.cs` (`dtc245200483`), `RabbitMq__HostName` (2 dấu gạch dưới) trong `Grading.Worker/Program.cs`, `RabbitMq:HostName` trong 2 API và chạy `dotnet build`.
* **Kiểm tra (`E1-1`):** `dotnet build` đạt `0 Warning(s), 0 Error(s)`.
* **Minh chứng:**
  ![Bai2_E1 - Chép code Bài 7 sang EduSubmitCompose và build thành công](anh/Bai2_E1.png)

---

### Bước E2 – Thêm `/health` cho hai API
* **Thao tác:** Thêm chế độ tự khám `--health`, `AddHealthChecks()` + `MapHealthChecks("/health")`, `return 0;` và bổ sung `Environment.MachineName` vào trang chào `/` của cả `Submission.Api/Program.cs` và `Notification.Api/Program.cs`.
* **Kiểm tra (`E2-1`):** `dotnet build` đạt `0 Warning(s), 0 Error(s)`.
* **Minh chứng:**
  ![Bai2_E2 - Thêm /health và --health cho 2 API](anh/Bai2_E2.png)

---

### Bước E3 – Bốn `Dockerfile`
* **Thao tác:** Tạo `.dockerignore` và 4 `Dockerfile` multi-stage trong `docker/` (`Submission.Api.Dockerfile`, `Notification.Api.Dockerfile` dùng `aspnet:10.0` kèm `HEALTHCHECK --start-period=15s`; `Grading.Worker.Dockerfile`, `Submission.RealtimeClient.Dockerfile` dùng `runtime:10.0`), chép `src/EduSubmit.Contracts/` trước khi `dotnet restore` để tận dụng cache.
* **Minh chứng:**
  ![Bai2_E3 - Bốn Dockerfile và .dockerignore cho EduSubmitCompose](anh/Bai2_E3.png)

---

### Bước E4 – `compose.yaml` cho cả `EduSubmit`
* **Thao tác:** Tạo `.env` (`MSSV=dtc245200483`) và `compose.yaml` (`name: edusubmit-${MSSV}`) gồm 5 service: `rabbitmq` (`rabbitmq:3-management`, `hostname: rmq-dtc245200483`, healthcheck `check_port_connectivity`), `submission-api` (`5200:8080`), `notification-api` (`5300:8080`), `grading-worker` (chờ `rabbitmq` healthy, `RabbitMq__HostName: rabbitmq`), và `realtime-client` (`profiles: ["client"]`).
* **Minh chứng:**
  ![Bai2_E4 - .env và compose.yaml cho EduSubmitCompose](anh/Bai2_E4.png)

---

### Bước E5 – Build và chạy cả hệ thống (`B4`)
* **Thao tác:** Chạy `docker compose --profile client build` để build cả 4 image (`edusubmit/submission-api:bai8`, `edusubmit/notification-api:bai8`, `edusubmit/grading-worker:bai8`, `edusubmit/realtime-client:bai8`), rồi chạy `docker compose up -d` và kiểm tra `docker compose ps`.
* **Kiểm tra (`E5-1`, `E5-2`):**
  * `E5-1`: Build thành công cả 4 image.
  * `E5-2`: `docker compose ps` hiện đủ 4 container mang MSSV `edusubmit-dtc245200483-...` đang `Up`, 3 container (`rabbitmq`, `submission-api`, `notification-api`) ở trạng thái `(healthy)`, đúng các cổng `5200`, `5300`, `5672`, `15672`.
* **Minh chứng (`B4`):**
  ![B4 - docker compose ps 4 container Up, 3 healthy](anh/B4.png)

---

### Bước E6 – Máy khách cũng là container (`B5`)
* **Thao tác:** Chạy `docker compose run --rm realtime-client` và kiểm tra trang quản trị RabbitMQ (`http://localhost:15672`).
* **Kiểm tra (`E6-1` – `E6-3`):**
  * `E6-1`: `realtime-client` kết nối SignalR tới `http://notification-api:8080/hubs/submissions`, nộp `submission 48301` (`status=Processing`) và nhận kết quả qua SignalR sau ~2 giây (`score=8`).
  * `E6-2`, `E6-3`: Trang quản trị RabbitMQ hiện node `rabbit@rmq-dtc245200483` và tab Connections có `Notification.Api-dtc245200483`, `Grading.Worker-dtc245200483`.
* **Minh chứng (`B5`):**
  ![B5 - realtime-client nhận điểm qua SignalR và RabbitMQ Connections](anh/B5.png)

---

### Bước E7 – Kiểm thử bằng `requests.http` (`B6`)
* **Thao tác:** Tạo `EduSubmitCompose/requests.http` gồm 9 ca, chạy lần lượt ca 1–8 (`@id = 48302`).
* **Kiểm tra (`E7-1` – `E7-7`):**
  * `E7-1` (Ca 1, 2): Cả `/health` của `Submission.Api` (`5200`) và `Notification.Api` (`5300`) đều trả `200 Healthy`.
  * `E7-2` (Ca 3): `GET {{noti}}/` trả `"student":"dtc245200483"`, `"machine":"c0bdf5aee925"` (mã container 12 ký tự).
  * `E7-3` (Ca 4): `POST /api/submissions` trả `202 Accepted`, `submissionId: 48302`, `"status":"Processing"`.
  * `E7-4` (Ca 5, sau ~2s): `GET /api/submissions/48302/notifications` trả `200 OK`, `"status":"Graded"`, `"score":8`.
  * `E7-5` (Ca 6): `GET /api/submissions/48302` trên `Submission.Api` vẫn `"status":"Processing"` (đúng thiết kế event-driven Bài 7).
  * `E7-6`, `E7-7` (Ca 7, 8): Trả `404 Not Found` và `400 Bad Request`.
* **Minh chứng (`B6`):**
  ![B6 - requests.http và phản hồi ca 5 (200 Graded)](anh/B6.png)
| **PT2a** | Dừng `grading-worker`: `Submission.Api` vẫn nhận bài `202`, `realtime-client` chờ hết 15s không nhận được điểm; RabbitMQ giữ các bài nộp chưa chấm trong hàng đợi bền `edusubmit.grading.jobs` (`Consumers: 0`). | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi ca 4 thêm 2 lần → xem tab Queues. | `realtime-client` nộp `48303` và hết giờ sau 15s; 2 lần gửi ca 4 trả `202` (`48304`, `48305`); hàng đợi `edusubmit.grading.jobs` (`Durable: True`) có `Ready: 1`, `Consumers: 0`. | Đây là **lỗi một phần**: `edusubmit-dtc245200483-submission-api-1` và `rabbitmq-1` vẫn chạy bình thường nên bài nộp **không mất** (nằm trong hàng đợi bền của RabbitMQ). | ![PT2a](anh/PT2a.png) |
| **PT2b** | Khi bật lại `grading-worker`, worker tự kết nối RabbitMQ và chấm lần lượt toàn bộ bài tồn theo đúng thứ tự. | `docker compose start grading-worker` → chờ ~10s → `docker compose logs grading-worker`. | `edusubmit-dtc245200483-grading-worker-1` chấm đủ 3 bài tồn theo đúng thứ tự FIFO: `48303` (`score=8`), `48304` (`score=3`), `48305` (`score=3`). | Nhờ hàng đợi bền `edusubmit.grading.jobs` và cơ chế ack của RabbitMQ, khi worker sống lại toàn bộ thông điệp tồn được tiêu thụ theo thứ tự. | ![PT2b](anh/PT2b.png) |
| **PT3a** | Dừng `rabbitmq` (phụ thuộc chung): `Submission.Api` không đẩy được job nên trả `500`, nhưng `/health` vẫn `200 Healthy` vì chỉ kiểm tra tiến trình. | `docker compose stop rabbitmq` → gửi ca 9 → gửi ca 1 → `docker compose ps`. | Ca 9 (`POST /api/submissions`) lỗi `500`; Ca 1 (`GET /health`) vẫn trả `200 Healthy`; `docker compose ps` không còn `rabbitmq-1` chạy. | RabbitMQ là **phụ thuộc chung** của hệ thống. `/health` chỉ hỏi tiến trình `Submission.Api` còn sống không nên vẫn `Healthy`, còn khi nhận bài thật thì lỗi `500`. | ![PT3a](anh/PT3a.png) |
| **PT3b** | Bật lại `rabbitmq`, nộp bài mới bằng `realtime-client` chạy lại bình thường; bài `48306` lúc RabbitMQ tắt vẫn kẹt ở `Processing`. | `docker compose start rabbitmq` → chờ ~28s → `docker compose run --rm realtime-client` → gửi ca 6 cho `48306`. | `realtime-client` nộp `48307` và nhận `score=8` qua SignalR; Ca 6 của `48306` vẫn trả `"status":"Processing"`. | Các dịch vụ dùng kết nối mới khi publish (`Submission.Api`) hoặc `AutorecoveringConnection` (`Notification.Api`, `Grading.Worker`) tự phục hồi sau khi RabbitMQ bật lại; riêng bài `48306` không đẩy được lên queue lúc RabbitMQ tắt nên kẹt mãi ở `Processing`. | ![PT3b](anh/PT3b.png) |
| **PT4** | Đặt `RabbitMq__HostName: localhost` trong container `grading-worker` làm worker kết nối vào chính nó thay vì container `rabbitmq` và bị crash. | Sửa `RabbitMq__HostName: localhost` → `docker compose up -d` → chờ 5s → `docker compose ps -a` + `logs grading-worker` → sửa lại `rabbitmq`. | `edusubmit-dtc245200483-grading-worker-1` thoát ngay với mã `Exited (139)` (`BrokerUnreachableException` tại `Program.cs:18`). Sau khi sửa lại `rabbitmq` và `up -d`, worker chạy `Up` bình thường. | Trong container, `localhost` là **chính container đó** (không có RabbitMQ). Ở Bài 7 chạy tay trên máy thật dùng `localhost` vẫn chạy vì RabbitMQ mở cổng ra máy thật; trong Docker Compose phải gọi đúng **tên service** `rabbitmq`. | ![PT4](anh/PT4.png) |

---

## PHẦN 5: BÀI TẬP CỘNG ĐIỂM (`BT3`, `BT4`)

* **BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt:**
  1. `Grading.Worker/Program.cs`: Bổ sung vòng lặp retry theo cấp số nhân (`1, 2, 4, 8` giây + jitter ngẫu nhiên `0–300 ms`) khi kết nối RabbitMQ lần đầu thất bại. Khi khởi động `grading-worker` trước `rabbitmq` rồi mới bật `rabbitmq`, worker tự thử lại và kết nối thành công (`Grading.Worker dang nghe job va se phat event submission.graded.`).
  2. `compose.yaml`: Thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker` và `analytics-worker`.
  3. `Submission.Api/Program.cs`: Bắt lỗi `PublishAsync` khi RabbitMQ tắt, gọi `store.MarkFailed(submissionId)` và trả `503 Service Unavailable` kèm lý do rõ ràng (`Bai 48302 da danh dau Failed. Loi: BrokerUnreachableException`). Gọi `GET /api/submissions/48302` xác nhận `"status":"Failed"`.
* **BT4 – Thêm dịch vụ mới (`Analytics.Worker`):**
  * Tạo `docker/Analytics.Worker.Dockerfile` (multi-stage `sdk:10.0` + `runtime:10.0`) và thêm service `analytics-worker` vào `compose.yaml` (không sửa code `Grading.Worker` về nghiệp vụ event).
  * Kiểm tra RabbitMQ `Exchanges → edusubmit.submission.events → Bindings` xác nhận có thêm hàng đợi `edusubmit.analytics.submission-events` bind với `submission.received` và `submission.graded`; log `analytics-worker-1` ghi nhận `Thong ke: da nhan 1 bai, da cham 1 bai`.
* **Minh chứng (`B7`):**
  ![B7 - Kết quả BT3 và BT4](anh/B7.png)

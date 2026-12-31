# Bài 8 – Vận hành hệ thống phân tán: Nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

## 1. Thông tin sinh viên
- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Lớp:** CNTT K23C
- **MSSV:** `dtc245200428` (`IdBase = 42800`, mã job / bài nộp đầu tiên `42801`)
- **Môn học:** Phát triển ứng dụng phân tán (PI 8.2 – 8.3)
- **Môi trường thực hiện:** Windows 11, Windows PowerShell 5.1, VS Code + REST Client, .NET `10.0.405`, Docker Desktop `4.103.0` (Docker Engine `29.10.2`, Docker Compose `v5.8.1`)

---

## 2. Kiến trúc hệ thống

### 2.1. Phần 2 – `OpsDemo` (8 kỹ thuật vận hành)
```text
requests.http ──► WebApi (:5000 -> :8080) ──HTTP (Resilience + Idempotency-Key)──► BackendWorker (:5100 -> :8080)
                    /health, /health/ready                                           /health
                    /api/config, /api/status                                         /api/work, /api/tasks
                    /api/jobs                                                        /admin/fault (fail | slow | lose-reply)
```
- **`WebApi`** và **`BackendWorker`** dùng chung tệp `src/Shared/StudentInfo.cs` thông qua `<Compile Include="..\Shared\StudentInfo.cs" Link="StudentInfo.cs" />`.
- Trong Docker Compose (`opsdemo-dtc245200428`), `WebApi` gọi `BackendWorker` bằng tên service `http://backendworker:8080` và chờ `backendworker` đạt `service_healthy` trước khi khởi động.

### 2.2. Phần 3 & 5 – `EduSubmitCompose` (EduSubmit nhiều tiến trình)
```text
                                 Mạng nội bộ Docker Compose (edusubmit-dtc245200428)
Máy thật                     ┌─────────────────────────────────────────────────────────────────────────┐
  :5200 ──────────────────►  │ submission-api (:8080) ──job/event──► rabbitmq (rmq-dtc245200428)        │
  :5300 ──────────────────►  │ notification-api (:8080) ◄──event────   ▲               ▲               │
  :15672 / :5672 ─────────►  │                                         │               │               │
                             │                          grading-worker ┘   analytics-worker (BT4)      │
                             │                          realtime-client (profile: client)              │
                             └─────────────────────────────────────────────────────────────────────────┘
```
- Mặc định `docker compose up -d` khởi động đúng **4 container**: `rabbitmq`, `submission-api`, `notification-api`, `grading-worker`.
- `realtime-client` thuộc profile `client` (chạy bằng `docker compose run --rm realtime-client`).
- `analytics-worker` (BT4) thuộc profile `analytics` (bật bằng `docker compose --profile analytics up -d --build`).

---

## 3. Cách build, chạy và dừng từng hệ thống

### 3.1. `OpsDemo`
```powershell
cd OpsDemo
dotnet build OpsDemo.slnx
docker compose config
docker compose up -d --build
docker compose ps
# ... gửi các ca trong OpsDemo/requests.http ...
docker compose down
```

### 3.2. `EduSubmitCompose` (cơ bản – 4 container)
```powershell
cd EduSubmitCompose
dotnet build EventDrivenNotificationSystem.slnx
docker compose --profile client build
docker compose up -d
docker compose ps
# Chạy máy khách realtime trong container:
docker compose run --rm realtime-client
# Dừng hệ thống:
docker compose down
```

### 3.3. `EduSubmitCompose` kèm `Analytics.Worker` (BT4 – 5 container)
```powershell
cd EduSubmitCompose
docker compose --profile analytics up -d --build
docker compose --profile analytics ps
docker compose logs -f analytics-worker
# Dừng sạch kể cả profile analytics:
docker compose --profile analytics down
```

---

## 4. Thứ tự kiểm thử và bảng kết quả mong đợi / thực tế

### 4.1. OpsDemo (`O1–O11`)

| Mã | Thao tác / Ca test | Mong đợi | Thực tế quan sát | Trạng thái |
| :--- | :--- | :--- | :--- | :--- |
| `O1-1` | `dotnet build OpsDemo.slnx` | 0 Error(s) | `0 Warning(s), 0 Error(s)` | Đạt |
| `O1-2` | Kiểm tra `OpsDemo.slnx` | 2 project | Có đủ `BackendWorker.csproj` và `WebApi.csproj` | Đạt |
| `O2-1` | `GET http://localhost:5100/` | Câu chào có `[dtc245200428]` | `BackendWorker (Bai 8) [dtc245200428] dang chay tren may ADMIN-PC.` | Đạt |
| `O2-2` | `GET http://localhost:5100/api/work` | JSON `student: dtc245200428`, `calls` tăng | `{"student":"dtc245200428","backend":"ADMIN-PC","processId":32824,"calls":1}` | Đạt |
| `O2-3` | Terminal Backend khi gọi `/api/work` | Log có `[dtc245200428]` | `[dtc245200428] Nhan GET /api/work lan 1` | Đạt |
| `O3-1` | Ca 4 `GET /api/status` (chạy tay) | HTTP 200, `student`, `webapi`, `backend` | `elapsedMs: 106`, `calls: 2` (`B1.png`) | Đạt |
| `O3-2` | So sánh `webapi` và `backend.backend` | Giống nhau (cùng máy thật) | Cả hai đều là `ADMIN-PC` | Đạt |
| `O3-3` | Dừng Backend, gửi lại Ca 4 | HTTP 503 `Backend khong tra loi` | `HTTP 503`, `"detail":"Sau 4112 ms. Loi: HttpRequestException"` | Đạt |
| `O4-1..3` | Ca 3 `/api/config` qua 3 lớp cấu hình | `appsettings.json` → `bien-moi-truong` → `dong-lenh` | Đúng thứ tự ưu tiên; `Remove-Item Env:DEMO_RunMode` sau khi thử | Đạt |
| `O5-1..3` | `/health` và `/health/ready` khi Backend bật/tắt | Bật: cả hai `200 Healthy`; Tắt Backend: `/health` `200 Healthy`, `/health/ready` `503 Unhealthy` | `/health` trả `Healthy`; `/health/ready` trả `HTTP 503: Unhealthy` | Đạt |
| `O6-1..3` | Ca 5 (`fail x 2`), gửi Ca 4 ba lần | Lần 1, 2 `503`; lần 3 `200` | Lần 1 `503 (84 ms)`, lần 2 `503 (3 ms)`, lần 3 `200 (27 ms, calls: 3)` | Đạt |
| `O8-1..4` | `docker compose up -d --build`, `ps`, Ca 3, Ca 4 | 2 container `(healthy)` mang `dtc245200428`, `runMode: docker-compose`, tên máy khác nhau | `opsdemo-dtc245200428-backendworker-1` & `webapi-1` đều `(healthy)`, `webapi: d71a0e8b81b5`, `backend: 9196be665714` (`B2.png`) | Đạt |
| `O8-5..6` | `stop backendworker`, test `/health`, `/health/ready`, `start` | `/health` `200`, `/health/ready` `503`, sau `start` khỏe lại | Đúng mong đợi | Đạt |
| `O9-1..2` | Ca 5 (`fail x 2`) → Ca 6 (`GET /api/status`) | HTTP 200, `elapsedMs > 1000`, log có `Thu lai lan 1`, `Thu lai lan 2` | `elapsedMs: 2537`, log có `Thu lai lan 1 sau 470 ms` & `Thu lai lan 2 sau 2056 ms` (`B3.png`) | Đạt |
| `O9-3` | Ca 7 (`slow 3000ms`) → Ca 8 | HTTP 200 sau ~3s, log `TimeoutRejectedException` | `elapsedMs: 2604`, log `Thu lai lan 1 sau 559 ms. Ly do: TimeoutRejectedException` | Đạt |
| `O9-4..5` | Ca 9 (`fail x 10`) → Ca 10, Ca 11 | Ca 10: `503` sau 4 lần thử; Ca 11: `204 No Content` | Ca 10: `503` (`Da thu toi da 4 lan trong 3115 ms`); Ca 11: `204` | Đạt |
| `O10-1..3` | Ca 18 (`POST /api/jobs`), Ca 16 (lúc mới tạo & sau 6s), Ca 17 | Ca 18: `201`, `jobId: 42801`; Ca 16: `done: false` → `done: true`; Ca 17: `400` | Đúng chính xác (`201`, `jobId: 42801`, sau 6s `done: true`, Ca 17 `400`) | Đạt |
| `O11-1..4` | `stop`, `logs`, `kill`, `ps -a`, `stats`, `images` | `stop` log `Tam biet!` + `Exited (0)`; `kill` `Exited (137)`; image ~343 MB | `Exited (0)` có log `SIGTERM`, `Exited (137)`, `webapi` `31.93MiB`, image `343MB`/`342MB` | Đạt |

![B1](anh/B1.png)
![B2](anh/B2.png)
![B3](anh/B3.png)

### 4.2. EduSubmitCompose (`E1–E7`)

| Mã | Thao tác / Ca test | Mong đợi | Thực tế quan sát | Trạng thái |
| :--- | :--- | :--- | :--- | :--- |
| `E1-1`, `E2-1` | `dotnet build EventDrivenNotificationSystem.slnx` | 0 Error(s) | `0 Warning(s), 0 Error(s)` | Đạt |
| `E5-1..2` | `docker compose --profile client build`, `up -d`, `ps` | 4 image Built; 4 container Up (RabbitMQ + 2 API `(healthy)`) | 4 container `edusubmit-dtc245200428-...` Up, 3 `(healthy)` (`B4.png`) | Đạt |
| `E6-1..3` | `docker compose run --rm realtime-client` & Tab `Connections` | Nhận điểm qua SignalR, kết nối mang `dtc245200428`, node `rabbit@rmq-dtc245200428` | `submission 42811 da cham xong, score=8`, `Grading.Worker-dtc245200428`, `Notification.Api-dtc245200428` (`B5.png`) | Đạt |
| `E7-1..2` | Ca 1, Ca 2 (`/health`), Ca 3 (`Notification.Api /`) | `200 Healthy`, `machine` là mã container | `Healthy`, `student: dtc245200428`, `machine: 3d6bcc29f424` | Đạt |
| `E7-3..4` | Ca 4 (`POST /api/submissions`) → Ca 5 (`/notifications`) | Ca 4: `202 Processing`; Ca 5: `200 Graded`, `score=8` | Ca 4: `submissionId: 42812`; Ca 5: `200`, `status: Graded`, `score: 8` (`B6.png`) | Đạt |
| `E7-5` | Ca 6 (`GET /api/submissions/42812`) | `200 Processing` | `{"submissionId":42812,"status":"Processing"}` | Đạt |
| `E7-6..7` | Ca 7 (`99999`), Ca 8 (JSON hỏng) | Ca 7: `404`; Ca 8: `400` | Ca 7: `404`; Ca 8: `400` | Đạt |

![B4](anh/B4.png)
![B5](anh/B5.png)
![B6](anh/B6.png)

---

## 5. Giải thích kỹ thuật (`O1–O11` và `E1–E7`)

1. **Tệp dùng chung (`O1`):** Dùng `<Compile Include="..\Shared\StudentInfo.cs" Link="StudentInfo.cs" />` để cả `WebApi` và `BackendWorker` biên dịch chung một tệp `StudentInfo.cs`, tránh trùng lặp và đồng bộ MSSV chỉ ở một nơi.
2. **Lỗi một phần (`O3`):** Khi `BackendWorker` tắt, `WebApi` vẫn sống và trả HTTP `503` kèm lý do rõ ràng thay vì sập toàn bộ hệ thống như kiến trúc nguyên khối.
3. **Cấu hình phân lớp (`O4`):** Thứ tự ưu tiên tăng dần: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường (`AddEnvironmentVariables("DEMO_")`) → đối số dòng lệnh (`AddCommandLine(args)`). Nhờ nạp lại `AddCommandLine(args)` sau cùng, đối số dòng lệnh luôn thắng khi cùng một khóa xuất hiện ở nhiều nguồn.
4. **Phân biệt `/health` và `/health/ready` (`O5`):** `/health` (`Predicate = _ => false`) chỉ kiểm tra tiến trình còn sống (Docker dùng cho `HEALTHCHECK`). `/health/ready` (`Tags.Contains("ready")`) kiểm tra thêm phụ thuộc `BackendWorker` qua `HttpClient` `BackendNoRetry` (timeout 2s, không retry để probe phản hồi nhanh).
5. **Công tắc lỗi, dịch vụ nền và dừng êm (`O6`, `O11`):** `FaultSwitch` mô phỏng 3 lỗi (`fail`, `slow`, `lose-reply`). `DemoWorkerService` xử lý task định kỳ mỗi 5 giây; khi nhận `SIGTERM` (`docker stop`), `StopAsync` chạy nốt task tồn đọng, ghi log `Tam biet!` và thoát với mã `0` (`ShutdownTimeout = 8s` < `stop_grace_period: 10s`), khác với `docker kill` (`SIGKILL`, mã thoát `137`, không kịp dọn dẹp).
6. **Dockerfile nhiều giai đoạn & Compose (`O7`, `O8`):** Giai đoạn 1 dùng `sdk:10.0` (~1,3 GB) để restore/publish (tách `COPY *.csproj` trước để tận dụng layer cache); giai đoạn 2 chỉ lấy kết quả sang `aspnet:10.0` (~342 MB) nên nhẹ hơn ~4 lần. Trong mạng nội bộ Compose, `localhost` là chính container đó nên phải gọi qua tên service (`http://backendworker:8080`, `rabbitmq`). Dùng `condition: service_healthy` để đảm bảo dịch vụ phụ thuộc đã sẵn sàng nhận kết nối.
7. **Timeout & Retry (`O9`):** `AddStandardResilienceHandler` đặt `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3` (tối đa 4 lần gọi) với Exponential Backoff (`1s, 2s, 4s`) + Jitter. Phải bỏ `client.Timeout = 5s` vì `HttpClient.Timeout` bao trùm toàn bộ chuỗi retry và sẽ cắt ngang ở giây thứ 5.
8. **Idempotency-Key (`O10`):** `WebApi` chuyển tiếp header `Idempotency-Key` qua các lần retry để `BackendWorker` tra cứu trong `TaskStore._byKey`, đảm bảo yêu cầu gửi lại không tạo task trùng.
9. **EduSubmit trong Compose (`E1–E7`):** Hai API dùng `aspnet:10.0` có `--health` và `/health`; `Grading.Worker` và `Submission.RealtimeClient` là console app dùng `runtime:10.0`. RabbitMQ dùng `rabbitmq-diagnostics -q check_port_connectivity` để chắc chắn cổng `5672` đã mở trước khi các dịch vụ .NET kết nối. Ca 6 (`GET /api/submissions/{id}`) vẫn trả `Processing` dù Ca 5 đã có `Graded` vì theo thiết kế hướng sự kiện từ Bài 7, kết quả chấm đi qua RabbitMQ tới `Notification.Api` chứ không cập nhật ngược lại `Submission.Api`.

---

## 6. Phần 4 – Phá thử PT1–PT4

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi”

| Mục | Nội dung |
| :--- | :--- |
| **PT1a (Ca 12 → 13 → 16, không có `Idempotency-Key`) — Dự đoán & lý do** | Khi bật `lose-reply` 1 lần rồi gửi `POST /api/jobs` **không có** `Idempotency-Key`, ở lần gọi đầu tiên `BackendWorker` vẫn tạo task mới trong `TaskStore` rồi mới trả HTTP `500` giả lập mất phản hồi. Do `WebApi` dùng `AddStandardResilienceHandler` (mặc định retry cả `POST` khi gặp HTTP `500`), `WebApi` sẽ tự động thử lại lần thứ 2; lúc này `fault` đã hết lượt nên `BackendWorker` nhận yêu cầu thứ 2 và tạo thêm một task nữa (vì không có `Idempotency-Key` để nhận diện trùng). Kết quả dự đoán: người dùng nhận HTTP `201 Created`, nhưng trong `GET /api/tasks` sẽ xuất hiện **2 task** cho cùng 1 `jobId` (trùng lặp dữ liệu). |
| **PT1a — Kết quả thật & giải thích** | **Kết quả thật:** `POST /api/jobs` (ca 13, không khóa) gán `jobId = 42802`. Lần gọi đầu gặp lỗi giả lập `lose-reply` (HTTP `500`), log `webapi` ghi `[dtc245200428] Thu lai lan 1 sau 1111 ms. Ly do: HTTP 500`, sau đó retry thành công trả `201 Created` sau `1142 ms` (`taskNo = 2`, `replay = false`). Gọi `GET /api/tasks` (ca 16) thấy `count = 2` với **2 task** cùng `jobId = 42802` (`taskNo = 1` và `taskNo = 2`, tiêu đề `"Nop bai khong co khoa"`).<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn với dự đoán. `lose-reply` là **lỗi bỏ sót khi gửi (send-omission)**: `BackendWorker` đã xử lý xong và lưu `taskNo = 1` nhưng cố tình trả `500` như thể phản hồi bị mất trên đường về. `WebApi` dùng `AddStandardResilienceHandler` nên mặc định retry cả `POST` khi nhận `500`; vì không có `Idempotency-Key`, `BackendWorker` không nhận ra yêu cầu gửi lại nên tạo thêm `taskNo = 2` trùng lặp. ![PT1a](anh/PT1a.png) |
| **PT1b (Ca 14 → 15 → 16, có `Idempotency-Key: dtc245200428-bai-01`) — Dự đoán & lý do** | Khi bật lại `lose-reply` 1 lần rồi gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200428-bai-01`, lần gọi đầu `BackendWorker` tạo task mới, lưu ánh xạ khóa vào `_byKey`, rồi trả HTTP `500`. `WebApi` retry lần 2 và chuyển tiếp nguyên header `Idempotency-Key`. `BackendWorker` tìm thấy khóa trong `_byKey` nên không tạo task mới mà trả lại kết quả cũ kèm `replay: true` và HTTP `200 OK`. Kết quả dự đoán: trong `GET /api/tasks` chỉ có **1 task** mới cho `jobId` của ca 15. |
| **PT1b — Kết quả thật & giải thích** | **Kết quả thật:** `POST /api/jobs` (ca 15, có `Idempotency-Key: dtc245200428-bai-01`) gán `jobId = 42803`. Lần gọi đầu gặp `lose-reply` (HTTP `500`), log `webapi` ghi `[dtc245200428] Thu lai lan 1 sau 1362 ms. Ly do: HTTP 500`, sau đó retry thành công trả `200 OK` sau `1370 ms` (`taskNo = 3`, `replay = true`). Gọi `GET /api/tasks` (ca 16) thấy `count = 3` (tăng thêm đúng **1 task** `taskNo = 3`, `jobId = 42803`, `"Nop bai co khoa"`).<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn với dự đoán. Nhờ `WebApi` chuyển tiếp header `Idempotency-Key` qua các lần retry và `BackendWorker` kiểm tra `_byKey` trong `TaskStore.Add`, lần thử lại nhận ra khóa trùng và trả lại kết quả đã lưu (`replay: true`, HTTP `200`) thay vì tạo task thứ 4. Đây chính là **tính lũy đẳng (idempotency)**: gửi lại cùng một thao tác nhiều lần vẫn chỉ tạo ra hiệu ứng như một lần duy nhất. ![PT1b](anh/PT1b.png) |

### PT2 – EduSubmit: dừng `Grading.Worker`

| Mục | Nội dung |
| :--- | :--- |
| **PT2a (Dừng `grading-worker`, chạy `--no-deps realtime-client`, gửi ca 4 thêm 2 lần) — Dự đoán & lý do** | Khi dừng `grading-worker`, `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy bình thường (lỗi một phần). Người dùng vẫn nộp bài được (`202 Processing`), nhưng `realtime-client` chờ tối đa 15 giây rồi hết giờ (không nhận được điểm). Hai lần gửi ca 4 tiếp theo cũng trả `202`. Tất cả **3 bài nộp** không bị mất mà nằm chờ trong hàng đợi bền (`durable: true`) `edusubmit.grading.jobs` với `Ready = 3` và `Consumers = 0`. |
| **PT2a — Kết quả thật & giải thích** | **Kết quả thật:** Sau khi chạy `docker compose stop grading-worker`, `realtime-client` (với `--no-deps`) vẫn kết nối được `notification-api` qua SignalR và nộp thành công `submission 42831` lúc `09:22:08` (`status=Processing`), rồi hết giờ chờ (`Qua thoi gian cho thong bao SubmissionGraded.`). Gửi thêm ca 4 hai lần đều trả `202 Processing`. Trên RabbitMQ Management (tab `Queues`), hàng đợi bền `edusubmit.grading.jobs` (Features `D` = durable) hiển thị `Ready = 3`, `Unacked = 0`, `Total = 3` (và `Consumers = 0`).<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn. Đây là **lỗi một phần**: `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn phục vụ bình thường; chỉ khâu chấm bài tạm dừng. Nhờ hàng đợi bền (`durable: true`), cả 3 bài nộp không bị mất mà được xếp hàng chờ worker. ![PT2a](anh/PT2a.png) |
| **PT2b (`docker compose start grading-worker`, chờ ~10 giây, xem log) — Dự đoán & lý do** | Khi bật lại `grading-worker`, worker kết nối tới `rabbitmq` và lấy lần lượt 3 bài đang nằm trong `edusubmit.grading.jobs` để chấm theo thứ tự FIFO (mỗi bài mất ~2 giây, tổng ~6 giây), phát sự kiện `submission.graded` lên exchange để `Notification.Api` lưu và đẩy thông báo. |
| **PT2b — Kết quả thật & giải thích** | **Kết quả thật:** Sau khi chạy `docker compose start grading-worker` và chờ ~10 giây, `docker compose logs grading-worker` ghi nhận worker tự kết nối lại RabbitMQ và chấm lần lượt đúng 3 bài tồn đọng theo thứ tự FIFO: `submission 42813` (`09:13:21`, `score=8`), `submission 42814` (`09:13:23`, `score=3`), `submission 42815` (`09:13:25`, `score=3`), mỗi bài cách nhau đúng 2 giây.<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn với dự đoán. Worker lấy job theo thứ tự vào trước ra trước (FIFO), chấm xong và phát sự kiện `submission.graded` lên exchange. ![PT2b](anh/PT2b.png) |

### PT3 – EduSubmit: dừng `RabbitMQ`

| Mục | Nội dung |
| :--- | :--- |
| **PT3a (`docker compose stop rabbitmq`, gửi ca 9 rồi ca 1, `docker compose ps`) — Dự đoán & lý do** | `RabbitMQ` là hạ tầng trung gian dùng chung. Khi dừng `rabbitmq`, cả `Submission.Api`, `Notification.Api` và `Grading.Worker` mất kết nối tới broker. Gửi ca 9 (`POST /api/submissions`) sẽ lỗi `500` (`BrokerUnreachableException`) vì `Submission.Api` không mở được kết nối tới `rabbitmq`. Tuy nhiên ca 1 (`GET /health`) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra tiến trình web còn sống chứ không kiểm tra RabbitMQ. Trong `docker compose ps`, `rabbitmq` không còn chạy (hoặc ẩn nếu không có `-a`), hai API vẫn `Up (healthy)`, còn `grading-worker` có thể đã thoát do mất kênh kết nối. |
| **PT3a — Kết quả thật & giải thích** | **Kết quả thật:** Sau `docker compose stop rabbitmq`, gửi ca 9 (`POST /api/submissions`) trả **HTTP `500`** (`BrokerUnreachableException`), nhưng gửi ca 1 (`GET /health`) vẫn trả **HTTP `200 Healthy`**. Lệnh `docker compose ps` chỉ còn 3 container (`grading-worker` Up, `notification-api` Up `(healthy)`, `submission-api` Up `(healthy)`), `rabbitmq` đã dừng.<br>**Đối chiếu dự đoán & giải thích:** Đúng hoàn toàn. `RabbitMQ` là **phụ thuộc chung** của cả hệ thống; `/health` chỉ kiểm tra tiến trình web còn sống chứ không kiểm tra kết nối broker nên vẫn báo `Healthy` dù API không thể đẩy job. ![PT3a](anh/PT3a.png) |
| **PT3b (`docker compose start rabbitmq`, chờ 25–30s, nộp bài mới & kiểm tra ca 6 bài cũ) — Dự đoán & lý do** | Khi `rabbitmq` bật lại, `Submission.Api` mở kết nối mới theo từng request nên sẽ nộp được bài mới bình thường; nếu `grading-worker` hoặc `Notification.Api` không tự kết nối lại sau khi mất kết nối ban đầu thì cần `docker compose restart` hoặc `up -d` để phục hồi hoàn toàn. Với bài nộp lúc `rabbitmq` tắt (nếu đã kịp ghi vào `SubmissionStore` trước khi `PublishJobAndReceivedAsync` ném lỗi), trạng thái ở `Submission.Api` vẫn kẹt ở `Processing` dù job chưa hề vào hàng đợi. |
| **PT3b — Kết quả thật & giải thích** | **Kết quả thật:** Sau `docker compose start rabbitmq` và chờ 28 giây, không cần restart `grading-worker` hay `notification-api` (thư viện `RabbitMQ.Client` tự khôi phục kết nối nền). Chạy `realtime-client` nộp bài mới `submission 42835` lúc `09:24:27` và nhận điểm `score=8` qua SignalR lúc `09:24:29`. Kiểm tra ca 6 cho các mã bài nộp lúc RabbitMQ tắt (`42834`) trả `{"submissionId":42834,"status":"Processing"}`.<br>**Đối chiếu dự đoán & giải thích:** Các dịch vụ tự kết nối lại thành công sau khi broker khỏe lại; tuy nhiên bài nộp lúc broker tắt đã được ghi `Processing` vào `SubmissionStore` trước khi `PublishJobAndReceivedAsync` ném `500`, nên trạng thái vẫn kẹt ở `Processing` (bài chưa vào hàng đợi). ![PT3b](anh/PT3b.png) |

### PT4 – EduSubmit: đặt `localhost` cho worker

| Mục | Nội dung |
| :--- | :--- |
| **PT4 (Sửa `RabbitMq__HostName: rabbitmq` → `localhost`, `up -d`, chờ 5s, `ps -a` và `logs`) — Dự đoán & lý do** | Trong container Docker, `localhost` trỏ về chính container `grading-worker`, không phải máy thật hay container `rabbitmq`. Do đó `Grading.Worker` không tìm thấy RabbitMQ ở `127.0.0.1:5672`, ném lỗi `BrokerUnreachableException` và thoát ngay (`Exited` với mã lỗi khác 0). Trong Bài 7 chạy tay trên máy thật, cả worker và RabbitMQ đều chia sẻ `localhost` của máy host nên `localhost` chạy được; trong Docker Compose phải dùng tên service `rabbitmq`. |
| **PT4 — Kết quả thật & giải thích** | **Kết quả thật:** Sửa `RabbitMq__HostName: localhost` trong `compose.yaml` rồi chạy `docker compose up -d`, sau ~5 giây `docker compose ps -a` cho thấy `edusubmit-dtc245200428-grading-worker-1` ở trạng thái **`Exited (139)`**, log in `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException` tại `Grading.Worker/Program.cs:line 20`. Sau đó đã sửa lại `rabbitmq`, chạy `docker compose up -d` và xác nhận worker trở lại `Up`.<br>**Đối chiếu dự đoán & giải thích:** Đúng với dự đoán. Trong Docker, mỗi container có network namespace riêng nên `localhost` là chính container `grading-worker` (không có RabbitMQ); ở Bài 7 chạy tay trên máy thật, các tiến trình dùng chung loopback máy host nên `localhost` mới chạy được. Trong Compose bắt buộc phải dùng tên service `rabbitmq`. ![PT4](anh/PT4.png) |

---

## 7. Phần cộng điểm (BT4 & BT3)

### 7.1. BT4 – Đưa `Analytics.Worker` vào Docker Compose
- Tạo `EduSubmitCompose/docker/Analytics.Worker.Dockerfile` (multi-stage build, `sdk:10.0` → `runtime:10.0`).
- Thêm service `analytics-worker` vào `EduSubmitCompose/compose.yaml` với `RabbitMq__HostName: rabbitmq`, `depends_on: rabbitmq: condition: service_healthy`, và `profiles: ["analytics"]` để mặc định `docker compose up -d` vẫn giữ nguyên **4 container**.
- **Lệnh chạy kèm Analytics:**
  ```powershell
  docker compose --profile analytics up -d --build
  ```
- **Kiểm chứng thực tế:** Nộp bài `42801` → `analytics-worker-1` nhận đủ cả hai sự kiện `submission.received` (`da nhan 1 bai, da cham 0 bai`) và `submission.graded` (`da nhan 1 bai, da cham 1 bai`). Trên RabbitMQ Management (`Exchanges → edusubmit.submission.events → Bindings`) xuất hiện hàng đợi `edusubmit.analytics.submission-events` bind với `submission.received` và `submission.graded` (không sửa `Grading.Worker`).

![B7](anh/B7.png)

### 7.2. BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
- **`Grading.Worker`:** Bọc `factory.CreateConnectionAsync()` trong vòng lặp retry theo cấp số nhân (`1s, 2s, 4s, 8s`) kèm jitter ngẫu nhiên (`0–400 ms`), in log `[dtc245200428] Ket noi RabbitMQ that bai (BrokerUnreachableException). Thu lai lan ...`.
- **`compose.yaml`:** Thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`.
- **`Submission.Api`:** Bắt lỗi khi gọi `PublishJobAndReceivedAsync`, cập nhật trạng thái bài nộp sang `Failed` (`SubmissionStore.MarkFailed`) và trả HTTP `503` kèm thông báo lỗi rõ ràng.
- **Khác biệt với bản gốc & cách tái hiện PT3 trước BT3:**
  - *Trước BT3 (PT3):* Khi tắt RabbitMQ, `POST /api/submissions` văng exception trả `500` và để bài kẹt ở `Processing`; khi worker khởi động trước RabbitMQ thì văng `BrokerUnreachableException` và thoát ngay (`Exited`).
  - *Sau BT3:* Khi tắt RabbitMQ, `POST /api/submissions` trả `503` (`"Bai 42802 da danh dau Failed. Loi: BrokerUnreachableException"`) và `GET /api/submissions/42802` trả `status: "Failed"`. Khi khởi động `grading-worker` trước RabbitMQ (`docker compose up -d --no-deps grading-worker`), worker tự retry (`1152 ms`, `2318 ms`, `4294 ms`, `8317 ms`) rồi kết nối thành công ngay khi RabbitMQ lên; các ca cơ bản (`realtime-client` `42801` → `score=8`) vẫn hoạt động bình thường.

---

## 8. Tổng hợp ảnh minh chứng (14 ảnh)

| Ảnh | Mốc / Thí nghiệm | Đường dẫn |
| :--- | :--- | :--- |
| `B1.png` | `O3` – 2 terminal `dotnet run` + Ca 4 HTTP 200 | [anh/B1.png](anh/B1.png) |
| `B2.png` | `O8` – `docker compose ps` (2 healthy) + Ca 3 `docker-compose` | [anh/B2.png](anh/B2.png) |
| `B3.png` | `O9` – Ca 6 HTTP 200 (`elapsedMs > 1000`) + log retry | [anh/B3.png](anh/B3.png) |
| `B4.png` | `E5` – `docker compose ps` EduSubmit (4 Up, 3 healthy) | [anh/B4.png](anh/B4.png) |
| `B5.png` | `E6` – `realtime-client` nhận điểm + RabbitMQ `Connections` | [anh/B5.png](anh/B5.png) |
| `B6.png` | `E7` – VS Code `requests.http` + Ca 5 `Graded` `score=8` | [anh/B6.png](anh/B6.png) |
| `PT1a.png` | `PT1` – Ca 13 không khóa + Ca 16 (2 task trùng `jobId`) | [anh/PT1a.png](anh/PT1a.png) |
| `PT1b.png` | `PT1` – Ca 15 có `Idempotency-Key` + Ca 16 (1 task, `replay: true`) | [anh/PT1b.png](anh/PT1b.png) |
| `PT2a.png` | `PT2` – Dừng worker, `realtime-client` timeout + Queues `Ready=3` | [anh/PT2a.png](anh/PT2a.png) |
| `PT2b.png` | `PT2` – Bật lại worker, log chấm 3 bài theo FIFO | [anh/PT2b.png](anh/PT2b.png) |
| `PT3a.png` | `PT3` – Dừng RabbitMQ, Ca 9 `500`, Ca 1 `200 Healthy`, `ps` | [anh/PT3a.png](anh/PT3a.png) |
| `PT3b.png` | `PT3` – Bật lại RabbitMQ, nộp mới thành công qua SignalR | [anh/PT3b.png](anh/PT3b.png) |
| `PT4.png` | `PT4` – Đặt `localhost` cho worker, `Exited (139)` + log lỗi | [anh/PT4.png](anh/PT4.png) |
| `B7.png` | `BT4` – Exchange `edusubmit.submission.events` Bindings + log Analytics | [anh/B7.png](anh/B7.png) |

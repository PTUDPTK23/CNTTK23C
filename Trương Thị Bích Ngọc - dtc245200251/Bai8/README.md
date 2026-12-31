# Bài 8 – Vận hành hệ thống phân tán: Nhiều tiến trình, Docker Compose, Quan sát và Xử lý lỗi (PI 8.2 – 8.3)

- **Sinh viên thực hiện:** Trương Thị Bích Ngọc
- **MSSV:** `dtc245200251` (4 số cuối `0251` → `IdBase = 25100`, mã job / mã bài nộp bắt đầu từ `25101`)
- **Lớp:** CNTT K23C
- **Học phần:** Phát triển ứng dụng phân tán – Giảng viên: TS. Dương Thu Mây
- **Môi trường thực hiện:** .NET `10.0.403`, Docker Engine `29.10.2` (Docker Desktop), Windows PowerShell

---

## 1. Cấu trúc thư mục dự án

```text
Bai8/
├── OpsDemo/                              # Phần 2 – 2 dịch vụ nhỏ học 8 kỹ thuật vận hành
│   ├── OpsDemo.slnx
│   ├── compose.yaml                      # Khởi động webapi + backendworker
│   ├── .env                              # MSSV=dtc245200251
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 18 ca kiểm thử HTTP (REST Client)
│   └── src/
│       ├── Shared/StudentInfo.cs         # MSSV dùng chung cho WebApi & BackendWorker
│       ├── WebApi/                       # Program.cs (O10), Dockerfile, appsettings.json, launchSettings.json
│       └── BackendWorker/                # Program.cs (O6), Dockerfile, appsettings.json, launchSettings.json
├── EduSubmitCompose/                     # Phần 3 + Phần 5 (BT3, BT4) – EduSubmit trong Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                      # rabbitmq + submission-api + notification-api + grading-worker + analytics-worker + realtime-client (profile client)
│   ├── .env                              # MSSV=dtc245200251
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 9 ca kiểm thử HTTP
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Analytics.Worker.Dockerfile   # BT4
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/               # + /health (E2) + bắt lỗi RabbitMQ -> Failed & 503 (BT3)
│       ├── Notification.Api/             # + /health (E2) + machine name
│       ├── Grading.Worker/               # + retry kết nối RabbitMQ backoff + jitter (BT3)
│       ├── Analytics.Worker/             # BT4 – dịch vụ thống kê sự kiện mới
│       └── Submission.RealtimeClient/
├── anh/                                  # 14 ảnh minh chứng: B1–B7, PT1a–PT4
└── README.md
```

### Hướng dẫn chạy nhanh

- **Chạy OpsDemo (Phần 2):**
  ```powershell
  cd OpsDemo
  docker compose up -d --build
  docker compose ps
  # Kết thúc:
  docker compose down
  ```
- **Chạy EduSubmitCompose (Phần 3 & Phần 5):**
  ```powershell
  cd EduSubmitCompose
  docker compose --profile client build
  docker compose up -d
  docker compose ps
  # Chạy máy khách trong container:
  docker compose run --rm realtime-client
  # Kết thúc:
  docker compose down
  ```

---

## 2. Phần 2 – OpsDemo: Tám kỹ thuật vận hành trên hai dịch vụ nhỏ (O1–O11)

### 2.1. Bảng kết quả kiểm thử thực tế (O1–O11)

| Bước | Mã test | Thao tác kiểm tra | Kết quả thực tế quan sát được | Trạng thái |
|---|---|---|---|---|
| **O1** | O1-1, O1-2 | `dotnet build` & kiểm tra `OpsDemo.slnx` | `0 Warning(s), 0 Error(s)`; `OpsDemo.slnx` gồm 2 project `WebApi`, `BackendWorker` dùng chung `src/Shared/StudentInfo.cs` (`dtc245200251`). | Đạt |
| **O2** | O2-1..O2-3 | `GET :5100/` và `GET :5100/api/work` | `BackendWorker (Bai 8) [dtc245200251] dang chay tren may DESKTOP-75L6TFU.`; JSON `{"student":"dtc245200251","backend":"DESKTOP-75L6TFU","processId":45348,"calls":1}`; log `[dtc245200251] Nhan GET /api/work lan 1`. | Đạt |
| **O3** | O3-1..O3-3 | Ca 4 khi Backend chạy -> tắt Backend -> bật lại | Khi chạy: `200`, `webapi` và `backend.backend` cùng là `DESKTOP-75L6TFU` (`elapsedMs: 79` / `110`). Khi tắt Backend: `503 Backend khong tra loi` (`HttpRequestException`) — WebApi vẫn sống (**lỗi một phần**). | Đạt (**B1**) |
| **O4** | O4-1..O4-4 | Chạy WebApi 3 lần: mặc định → `$env:DEMO_RunMode` → `-- --RunMode=dong-lenh` | Lần 1: `"runMode":"appsettings.json"`; Lần 2: `"runMode":"bien-moi-truong"`; Lần 3: `"runMode":"dong-lenh"`; log khởi động: `[dtc245200251] WebApi khoi dong. RunMode=dong-lenh, BackendUrl=http://localhost:5100, May=DESKTOP-75L6TFU`. | Đạt |
| **O5** | O5-1..O5-3 | Gọi `/health`, `/health/ready` lúc Backend chạy và khi tắt Backend | Backend chạy: cả 2 đều `200 Healthy`. Backend tắt: `/health` vẫn `200 Healthy` (liveness), `/health/ready` trả `503 Unhealthy` (readiness). | Đạt |
| **O6** | O6-1..O6-3 | Ca 5 (`fail x 2`) rồi gửi Ca 4 ba lần (chưa có retry) | Log `[dtc245200251] Worker bat dau. PID=28312`; `BAT loi gia lap: fail x 2 lan`; lần 1 & 2 trả `503`, lần 3 trả `200` (`calls: 3`). | Đạt |
| **O7–O8** | O8-1..O8-6 | `docker compose up -d --build`, `docker compose ps`, Ca 3, Ca 4, stop/start backend | `backendworker-1` Healthy trước rồi `webapi-1` mới Started. Cả 2 container `opsdemo-dtc245200251-backendworker-1` & `opsdemo-dtc245200251-webapi-1` đều `(healthy)`. Ca 3: `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`, `"machine":"557f7e86fba8"`. Ca 4: `webapi` (`557f7e86fba8`) ≠ `backend` (`832c4f363005`), `processId: 1`. Stop backend: `/health` 200, `/health/ready` 503, `ps` vẫn báo webapi `(healthy)`. | Đạt (**B2**) |
| **O9** | O9-1..O9-5 | Ca 5→6 (`fail x 2`), Ca 7→8 (`slow 3000ms x 1`), Ca 9→10 (`fail x 10`), Ca 11 | **Ca 6:** `200` (`elapsedMs: 1587`), log `Thu lai lan 1 sau 1141 ms (HTTP 503)`, `Thu lai lan 2 sau 330 ms (HTTP 503)`. **Ca 8:** `200` (`elapsedMs: 2980`), log `Thu lai lan 1 sau 956 ms (TimeoutRejectedException)`. **Ca 10:** `503` sau đủ 4 lần thử (`4557 ms`, retry 1/2/3 sau `1171 ms`, `651 ms`, `2729 ms`). **Ca 11:** `204 No Content`. | Đạt (**B3**) |
| **O10** | O10-1..O10-3 | Ca 18 (`POST /api/jobs`), Ca 16 (`GET /api/tasks`), Ca 17 (JSON hỏng) | **Ca 18:** `201 Created`, `jobId: 25101`, `taskNo: 1`. **Ca 16:** ban đầu `"done": false`, sau ~5 giây dịch vụ nền xử lý chuyển `"done": true`. **Ca 17:** `400 Bad Request`. | Đạt |
| **O11** | O11-1..O11-4 | `stop`, `logs`, `kill`, `ps -a`, `docker stats`, `docker images` | **stop (`SIGTERM`):** log `[dtc245200251] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 1 task. Tam biet!` (mã thoát `0`). **kill (`SIGKILL`):** `Exited (137)` ngay lập tức, không kịp chạy `StopAsync`. **stats:** WebApi `30.06 MiB`, Backend `23.48 MiB`. **images:** `opsdemo-dtc245200251-webapi` `343 MB`, `backendworker` `342 MB` (nhỏ hơn ~4 lần so với `sdk:10.0` `1.3 GB`). | Đạt |

### 2.2. Giải thích các điểm kỹ thuật cốt lõi trong OpsDemo

- **Cấu hình phân lớp (O4):** .NET nạp cấu hình theo thứ tự ưu tiên tăng dần (`appsettings.json` → `appsettings.{Env}.json` → biến môi trường → đối số dòng lệnh). Khi thêm `AddEnvironmentVariables("DEMO_")`, vì nguyên tắc **nguồn nạp sau thắng nguồn nạp trước**, ta phải gọi lại `AddCommandLine(args)` ở cuối để đảm bảo đối số dòng lệnh vẫn giữ mức ưu tiên cao nhất.
- **Health check Liveness vs Readiness & tự khám `--health` (O5, O7):** `/health` (`Predicate = _ => false`) chỉ kiểm tra tiến trình còn sống (Docker dùng cho `HEALTHCHECK`), còn `/health/ready` kiểm tra thêm khả năng kết nối tới `Backend` bằng `HttpClient` riêng `BackendNoRetry` (không retry). Vì image `mcr.microsoft.com/dotnet/aspnet:10.0` không cài `curl`, chương trình bổ sung nhánh `if (args.Contains("--health"))` để tự gọi `http://localhost:8080/health` và trả mã thoát `0`/`1` (và thêm `return 0;` sau `app.Run();` để tránh lỗi biên dịch `CS0161`).
- **Dockerfile 2 giai đoạn & tận dụng cache (O7):** Giai đoạn 1 dùng `sdk:10.0` (~1,3 GB) chép `Shared/` và `.csproj` rồi `dotnet restore` trước khi chép mã nguồn `.cs` để tận dụng Docker layer cache; giai đoạn 2 dùng `aspnet:10.0` (~340 MB) chỉ sao chép thành phẩm `/app`, loại bỏ mã nguồn và SDK.
- **Timeout & Retry đúng cách (O9):** Bỏ `client.Timeout = TimeSpan.FromSeconds(5)` vì `HttpClient.Timeout` bao trùm cả chuỗi retry (sẽ cắt ngang khi tổng thời gian vượt 5 giây). Thay vào đó dùng `AddStandardResilienceHandler` với hai đồng hồ tách biệt: `AttemptTimeout = 2s` (từng lần thử) và `TotalRequestTimeout = 15s` (cả chuỗi), `MaxRetryAttempts = 3` (tối đa 4 lần gọi), `Exponential` backoff (`1s, 2s, 4s`) kết hợp `UseJitter = true` để tránh bão retry đồng thời (thundering herd).
- **Dừng êm (O11):** `docker stop` gửi `SIGTERM` và chờ `stop_grace_period: 10s`; .NET kích hoạt `StopAsync` (với `ShutdownTimeout = 8s` nhỏ hơn 10s của Docker) giúp hoàn tất công việc tồn đọng và ghi log trước khi thoát mã `0`. Ngược lại, `docker kill` gửi `SIGKILL`, tiến trình bị chấm dứt tức thì với mã thoát `137` (`128 + 9`).

### 2.3. Ảnh minh chứng Phần 2 (B1, B2, B3)

**B1 – Bước O3 (2 terminal `dotnet run` + phản hồi Ca 4 `200 OK` mang MSSV `dtc245200251`):**
![B1 - OpsDemo chay tay](anh/B1.png)

**B2 – Bước O8 (`docker compose ps` 2 container `(healthy)` tên `opsdemo-dtc245200251-...` + Ca 3 `runMode: docker-compose`):**
![B2 - OpsDemo Docker Compose](anh/B2.png)

**B3 – Bước O9 (Ca 6 `200 OK`, `elapsedMs: 1587` + log `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200251]`):**
![B3 - OpsDemo Timeout va Retry](anh/B3.png)

---

## 3. Phần 3 – EduSubmit trong Docker Compose (E1–E7)

### 3.1. Bảng kết quả kiểm thử thực tế (E1–E7)

| Bước | Mã test | Thao tác kiểm tra | Kết quả thực tế quan sát được | Trạng thái |
|---|---|---|---|---|
| **E1** | E1-1 | Chép code Bài 7, sửa phân biệt hoa/thường `RabbitMq__HostName` cho container Linux, `dotnet build` | `0 Warning(s), 0 Error(s)`. Khắc phục lỗi hoa thường `RabbitMQ__HostName` → `RabbitMq__HostName` trong `Grading.Worker` & `Analytics.Worker`. | Đạt |
| **E2** | E2-1 | Thêm `--health`, `/health`, `return 0;`, `Environment.MachineName` cho `Submission.Api` & `Notification.Api` | `dotnet build`: `0 Warning(s), 0 Error(s)`. | Đạt |
| **E3–E4** | — | Viết 4 Dockerfile (`aspnet:10.0` cho 2 API, `runtime:10.0` cho worker/client) + `.env` + `compose.yaml` | Image nhẹ, đúng phân tách runtime; `rabbitmq` dùng `check_port_connectivity`; `realtime-client` thuộc `profiles: ["client"]`. | Đạt |
| **E5** | E5-1, E5-2 | `docker compose --profile client build`, `docker compose up -d`, `docker compose ps` | Build thành công 4 image `edusubmit/*:bai8`; `ps` hiện đủ 4 container `edusubmit-dtc245200251-*` (`Up`), 3 container `(healthy)` (`rabbitmq`, `submission-api`, `notification-api`), `grading-worker` `Up` (không mở `PORTS`). | Đạt (**B4**) |
| **E6** | E6-1..E6-3 | `docker compose run --rm realtime-client` & mở RabbitMQ `http://localhost:15672` | Client kết nối SignalR qua tên service `http://notification-api:8080/hubs/submissions`, nộp `submission 25101`, nhận điểm `score=8` sau 2 giây. RabbitMQ góc phải hiện `rabbit@rmq-dtc245200251`, tab `Connections` có `Notification.Api-dtc245200251` & `Grading.Worker-dtc245200251`. | Đạt (**B5**) |
| **E7** | E7-1..E7-7 | Chạy Ca 1 → Ca 8 trong `EduSubmitCompose/requests.http` | Ca 1 & 2: `200 Healthy`; Ca 3: `"student":"dtc245200251","machine":"8e843731498e"` (mã container 12 ký tự); Ca 4: `202 Processing` (`submissionId: 25102`); Ca 5: `200 Graded`, `score: 8`; Ca 6: `200 Processing` (đúng thiết kế Bài 7); Ca 7: `404`; Ca 8: `400`. | Đạt (**B6**) |

### 3.2. Ảnh minh chứng Phần 3 (B4, B5, B6)

**B4 – Bước E5 (`docker compose ps` thấy 4 container `edusubmit-dtc245200251-...`, 3 `(healthy)` và cột `PORTS`):**
![B4 - EduSubmit docker compose ps](anh/B4.png)

**B5 – Bước E6 (`docker compose run --rm realtime-client` nhận điểm `25101` + RabbitMQ tab `Connections` & `rabbit@rmq-dtc245200251`):**
![B5 - EduSubmit realtime-client va RabbitMQ Connections](anh/B5.png)

**B6 – Bước E7 (VS Code: `requests.http` bên trái, phản hồi Ca 5 `200 Graded` cho `25102` của `dtc245200251` bên phải):**
![B6 - EduSubmit requests.http Ca 5](anh/B6.png)

---

## 4. Phần 4 – Phá thử PT1–PT4 (Dự đoán, Kết quả thực tế và Giải thích)

| Mã | Dự đoán (ghi TRƯỚC khi chạy) | Thao tác thực hiện | Kết quả thực tế (kèm số liệu, mã job/bài nộp, container) | Giải thích & Liên hệ khái niệm |
|---|---|---|---|---|
| **PT1** *(OpsDemo: mất phản hồi `lose-reply`)* | **PT1a (không có `Idempotency-Key`):** Backend sẽ tạo task ở lần gọi đầu, nhưng trả `500` giả lập mất phản hồi; WebApi thấy lỗi `500` sẽ tự động retry thêm 1 lần nữa nên Backend tạo trùng 2 task cho cùng 1 `jobId`.<br>**PT1b (có `Idempotency-Key`):** WebApi vẫn retry khi nhận `500`, nhưng nhờ chuyển tiếp header `Idempotency-Key`, Backend nhận ra khóa đã tồn tại và trả lại kết quả cũ thay vì tạo task mới. | 1. Ca 12 (`lose-reply` x 1) → Ca 13 (`POST /api/jobs` không khóa) → Ca 16 (`GET /api/tasks`) → chụp **PT1a**.<br>2. Ca 14 (`lose-reply` x 1) → Ca 15 (`POST /api/jobs` kèm `Idempotency-Key: dtc245200251-bai-01`) → Ca 16 → chụp **PT1b**. | **PT1a:** Ca 13 trả `201 Created` (`jobId: 25102`, `elapsedMs: 529`, `taskNo: 2`, `replay: false`). Log `webapi-1` (`bea57c4a77d4`): `Thu lai lan 1 sau 504 ms. Ly do: HTTP 500`. Log `backendworker-1` (`832c4f363005`): tạo `task #1` rồi giả lập trả `500`, lần retry tạo thêm `task #2`. Ca 16: `count: 2` — **job `25102` bị nhân đôi thành 2 task (`#1`, `#2`)**.<br>**PT1b:** Ca 15 trả `200 OK` (`jobId: 25103`, `elapsedMs: 508`, `taskNo: 3`, `replay: true`). Log `webapi-1`: `Thu lai lan 1 sau 498 ms. Ly do: HTTP 500`. Log `backendworker-1`: lần đầu tạo `task #3` rồi trả `500`; lần retry nhận ra `(TRUNG KHOA - tra lai ket qua cu)`. Ca 16: `count: 3` — **job `25103` chỉ có đúng 1 task (`#3`)**. | - Đây là dạng lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán: máy chủ đã thực thi xong nghiệp vụ nhưng phản hồi bị mất trên đường về.<br>- `AddStandardResilienceHandler` mặc định retry **mọi phương thức kể cả `POST`**, nên khi `POST` không an toàn retry mà thiếu cơ chế chống trùng sẽ gây tạo dữ liệu lặp (như job `25102` bị 2 task).<br>- **`Idempotency-Key`** cho phép phía máy chủ lưu ánh xạ `(key → kết quả)` để đạt **tính lũy đẳng (idempotency)**: gửi lại cùng một yêu cầu nhiều lần chỉ tạo hiệu ứng như thực hiện đúng 1 lần (job `25103` trả `replay: true`, không tạo task thứ 4). |
| **PT2** *(EduSubmit: dừng `Grading.Worker`)* | Khi dừng `grading-worker`, `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn hoạt động bình thường. Người dùng vẫn nộp bài nhận `202 Processing` nhưng `realtime-client` sẽ hết thời gian chờ 15s (không nhận được điểm). Cả 3 bài nộp không bị mất mà nằm chờ trong hàng đợi bền `edusubmit.grading.jobs` (`Ready=3, Consumers=0`). Khi bật lại worker, các bài sẽ được chấm lần lượt theo đúng thứ tự nộp. | 1. `docker compose stop grading-worker`.<br>2. `docker compose run --rm --no-deps realtime-client` (nộp bài 1).<br>3. Gửi Ca 4 thêm 2 lần.<br>4. Mở RabbitMQ → `Queues` → chụp **PT2a**.<br>5. `docker compose start grading-worker`, chờ 10s, xem `docker compose logs grading-worker` → chụp **PT2b**. | **PT2a:** `realtime-client` kết nối SignalR thành công, nộp `submission 25103` (`status=Processing`), chờ 15s rồi báo `Qua thoi gian cho thong bao SubmissionGraded.`. Hai lần gửi Ca 4 tiếp theo đều trả `202 Accepted` với `submissionId: 25104` và `25105`. Trên RabbitMQ (`rabbit@rmq-dtc245200251`), hàng `edusubmit.grading.jobs` (cờ `D` durable) có **`Ready = 3`, `Consumers = 0`**.<br>**PT2b:** Ngay sau khi bật lại `edusubmit-dtc245200251-grading-worker-1`, worker tự động lấy và chấm đủ cả 3 bài cách nhau đúng 2s: `25103` (`09:30:52`, `score=8`), `25104` (`09:30:54`, `score=8`), `25105` (`09:30:56`, `score=8`). | - Minh họa rõ **lỗi một phần (partial failure)**: dịch vụ chấm bài dừng nhưng `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy, hệ thống vẫn tiếp nhận bài nộp (`202`).<br>- Bắt buộc dùng `--no-deps` ở bước 2 vì `realtime-client` khai báo `depends_on: grading-worker`; thiếu cờ này Compose sẽ tự bật lại worker làm hỏng thí nghiệm.<br>- Bài nộp **không bị mất** nhờ **hàng đợi bền (`durable: true`)** và tin nhắn bền (`Persistent = true`) lưu trên RabbitMQ, đồng thời được xử lý đúng **thứ tự FIFO** (`25103 → 25104 → 25105`) khi worker phục hồi. |
| **PT3** *(EduSubmit: dừng `RabbitMQ`)* | Khi dừng `rabbitmq`, Ca 9 (`POST /api/submissions`) sẽ lỗi `500` vì `Submission.Api` không kết nối được broker, nhưng Ca 1 (`GET /health`) vẫn trả `200 Healthy` và `docker compose ps` vẫn ghi 2 API `(healthy)`. Sau khi bật lại `rabbitmq`, `Grading.Worker` và `Notification.Api` tự kết nối lại nên nộp bài mới sẽ thành công; còn bài nộp gửi lúc RabbitMQ tắt vẫn kẹt trạng thái `Processing` ở `Submission.Api`. | 1. `docker compose stop rabbitmq`.<br>2. Gửi Ca 9 rồi Ca 1.<br>3. `docker compose ps` → chụp **PT3a**.<br>4. `docker compose start rabbitmq`, chờ ~25–30s.<br>5. Chạy `docker compose run --rm realtime-client` → chụp **PT3b**.<br>6. Kiểm tra Ca 6 với mã bài nộp bước 2. | **PT3a:** Ca 9 trả **`500 Internal Server Error`** (bài nộp `25106` đã được cấp mã trong bộ nhớ nhưng ném `BrokerUnreachableException` khi publish). Ca 1 vẫn trả **`200 Healthy`**. `docker compose ps` cho thấy `edusubmit-dtc245200251-submission-api-1` và `notification-api-1` vẫn `Up (healthy)` dù `rabbitmq` đã tắt.<br>**PT3b:** Sau khi bật lại `edusubmit-dtc245200251-rabbitmq-1` (trở lại `healthy`), chạy `realtime-client` nộp bài mới `25107` thành công và nhận điểm `score=8` qua SignalR sau 2s (`09:31:33 → 09:31:35`). Kiểm tra Ca 6 cho bài nộp bước 2 (`25106`): `GET /api/submissions/25106` trả `200 {"submissionId":25106,"status":"Processing"}` còn `Notification.Api` trả `404 Not Found`. | - `RabbitMQ` là **phụ thuộc chung (shared dependency)** của cả 3 dịch vụ: khi nó ngừng hoạt động, luồng nộp bài và luồng sự kiện đều gián đoạn.<br>- `/health` của 2 API chỉ là **liveness check** (hỏi tiến trình còn sống hay không), **không kiểm tra kết nối tới RabbitMQ** nên vẫn báo `200 Healthy`.<br>- Các dịch vụ sử dụng `RabbitMQ.Client` có cơ chế **tự phục hồi kết nối (`AutomaticRecoveryEnabled`)** nên tự nối lại sau khi RabbitMQ lên.<br>- Bài `25106` gửi lúc RabbitMQ tắt bị kẹt ở `Processing` mãi mãi (không vào được hàng đợi) — đây là lỗi nghiệp vụ cần khắc phục ở **BT3(3)**. |
| **PT4** *(EduSubmit: đặt `localhost` cho `Grading.Worker`)* | Đổi `RabbitMq__HostName: rabbitmq` thành `localhost` sẽ khiến container `grading-worker` cố kết nối cổng `5672` của chính bản thân container đó, bị từ chối kết nối (`Connection refused`), ném ngoại lệ và container thoát ngay (hiện `Exited` trong `docker compose ps -a`). | 1. Sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker` trong `compose.yaml`.<br>2. `docker compose up -d`, chờ 5s.<br>3. Chạy `docker compose ps -a` và `docker compose logs grading-worker` → chụp **PT4**.<br>4. Khôi phục lại `RabbitMq__HostName: rabbitmq`, `docker compose up -d` và xác nhận worker `Up`. | `docker compose ps -a`: container `edusubmit-dtc245200251-grading-worker-1` chuyển sang **`Exited (139)`** chỉ sau 1 giây khởi động. Log `grading-worker-1` báo lỗi: `RabbitMQ.Client.Exceptions.BrokerUnreachableException` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi khôi phục lại `rabbitmq` và `docker compose up -d`, `grading-worker-1` chạy lại `Up` bình thường. | - Bên trong một container Docker, **`localhost` (`127.0.0.1`) là chính container đó** (mỗi container có network namespace riêng), không phải máy thật hay container khác; trong `grading-worker` không có tiến trình nào nghe cổng `5672`.<br>- Ở **Bài 7** dùng `localhost` vẫn chạy được vì các ứng dụng chạy trực tiếp trên cùng máy thật (`dotnet run`), còn RabbitMQ ánh xạ cổng `5672:5672` ra máy thật.<br>- Trong Docker Compose, các container giao tiếp qua mạng nội bộ bằng **tên service** (`rabbitmq`), được DNS nội bộ của Docker phân giải thành IP thực của container RabbitMQ. |

### Ảnh minh chứng Phần 4 (PT1a, PT1b, PT2a, PT2b, PT3a, PT3b, PT4)

**PT1a – OpsDemo `lose-reply` KHÔNG có `Idempotency-Key` (job `25102` bị tạo trùng 2 task `#1` và `#2`):**
![PT1a](anh/PT1a.png)

**PT1b – OpsDemo `lose-reply` CÓ `Idempotency-Key: dtc245200251-bai-01` (job `25103` chỉ có 1 task `#3`, `replay: true`):**
![PT1b](anh/PT1b.png)

**PT2a – EduSubmit dừng `Grading.Worker` (`realtime-client --no-deps` quá giờ + RabbitMQ `edusubmit.grading.jobs` có `Ready=3`, `Consumers=0`):**
![PT2a](anh/PT2a.png)

**PT2b – EduSubmit bật lại `Grading.Worker` (chấm đủ `25103`, `25104`, `25105` đúng thứ tự lúc `09:30:52`, `09:30:54`, `09:30:56`):**
![PT2b](anh/PT2b.png)

**PT3a – EduSubmit dừng `RabbitMQ` (Ca 9 `500`, Ca 1 vẫn `200 Healthy`, `docker compose ps` vẫn `(healthy)`):**
![PT3a](anh/PT3a.png)

**PT3b – EduSubmit bật lại `RabbitMQ` (nộp mới `25107` nhận `score=8`, còn `25106` lúc tắt vẫn kẹt `Processing` / `404`):**
![PT3b](anh/PT3b.png)

**PT4 – EduSubmit đặt `RabbitMq__HostName: localhost` cho `grading-worker` (`Exited (139)`, `Connection failed, host 127.0.0.1:5672`):**
![PT4](anh/PT4.png)

---

## 5. Phần 5 – Bài tập mở rộng (BT3 & BT4 – Cộng điểm)

### 5.1. BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt

1. **Retry kết nối RabbitMQ với Exponential Backoff + Jitter trong `Grading.Worker` (`EduSubmitCompose/src/Grading.Worker/Program.cs`):**
   - Cài đặt hàm `ConnectWithRetryAsync` thử lại tối đa 4 lần (tổng 5 lần thử) với độ trễ cơ sở `1s, 2s, 4s, 8s` cộng jitter ngẫu nhiên `100–500 ms`.
   - **Kiểm chứng (khởi động `grading-worker` trước khi bật `rabbitmq`):**
     - Lần 1 (`09:34:44`): thất bại (`BrokerUnreachableException`) → chờ `1101 ms`
     - Lần 2 (`09:34:45`): thất bại → chờ `2148 ms`
     - Lần 3 (`09:34:47`): thất bại → chờ `4317 ms`
     - Lần 4 (`09:34:51`): thất bại → chờ `8361 ms`
     - Lần 5 (`09:35:00`): kết nối RabbitMQ thành công và tiếp tục lắng nghe job bình thường!
2. **Tự khởi động lại khi thoát do lỗi (`EduSubmitCompose/compose.yaml`):**
   - Bổ sung `restart: on-failure` cho toàn bộ các dịch vụ .NET (`submission-api`, `notification-api`, `grading-worker`, `analytics-worker`).
3. **Xử lý lỗi publish rõ ràng trong `Submission.Api` (`EduSubmitCompose/src/Submission.Api/Program.cs`):**
   - Bổ sung `SubmissionStore.MarkFailed(submissionId)` và bọc lời gọi `PublishAsync`/`PublishReceivedEventAsync` trong `try/catch`.
   - **Kiểm chứng khi dừng RabbitMQ:**
     - `POST /api/submissions` trả **`503 Service Unavailable`** kèm ProblemDetails rõ ràng: `"Submission 25102 da duoc danh dau Failed do RabbitMQ khong san sang. Loi: BrokerUnreachableException"`.
     - `GET /api/submissions/25102` trả **`{"submissionId":25102,"status":"Failed"}`** thay vì kẹt mãi ở `Processing` như trước khi làm BT3.

### 5.2. BT4 – Thêm dịch vụ mới `Analytics.Worker` vào Docker Compose

- Tạo `EduSubmitCompose/docker/Analytics.Worker.Dockerfile` (dựa theo `Grading.Worker.Dockerfile`, đổi sang `Analytics.Worker`, chạy trên `mcr.microsoft.com/dotnet/runtime:10.0`).
- Thêm khối dịch vụ `analytics-worker` (`image: edusubmit/analytics-worker:bai8`, `restart: on-failure`, `RabbitMq__HostName: rabbitmq`, `depends_on: rabbitmq: service_healthy`) vào `EduSubmitCompose/compose.yaml` mà **không cần sửa logic phát sự kiện của `Grading.Worker`** (tính khớp nối lỏng của mô hình Pub/Sub).
- **Kiểm chứng:**
  - `docker compose ps` hiện đủ **5 container** đang chạy (`rabbitmq`, `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`).
  - Log `analytics-worker-1` khi chạy `realtime-client` (`25101`): nhận cả 2 sự kiện `submission.received` và `submission.graded` (`Thong ke: da nhan 1 bai, da cham 1 bai`).
  - Trên RabbitMQ Management → **Exchanges** → `edusubmit.submission.events` → **Bindings** hiển thị thêm hàng đợi **`edusubmit.analytics.submission-events`** (gắn với 2 routing key `submission.received` và `submission.graded`) song song với `edusubmit.notifications.submission-graded`.

**B7 – Minh chứng Phần 5 (BT3: log retry backoff + jitter, `503 Failed` & BT4: log `Analytics.Worker` + RabbitMQ `Exchanges → edusubmit.submission.events → Bindings`):**
![B7 - BT3 va BT4](anh/B7.png)

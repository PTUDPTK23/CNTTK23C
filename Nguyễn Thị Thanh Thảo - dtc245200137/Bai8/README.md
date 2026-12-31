# Báo cáo Bài 8 – Vận hành hệ thống phân tán

- **Họ tên:** Nguyễn Thị Thanh Thảo
- **MSSV:** `dtc245200137`
- **Môn học:** Phát triển ứng dụng phân tán (PI 8.2 – 8.3)
- **Môi trường:** Windows, .NET `10.0.102`, Docker Desktop `4.95.0` (`linux/amd64`), Docker Compose
- **Mã job / mã bài nộp:** bắt đầu từ `13701` (`137 × 100 + 1`)

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                       # Phần 2 – 2 dịch vụ nhỏ (WebApi -> BackendWorker)
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                       # MSSV=dtc245200137
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http              # 18 ca kiểm thử HTTP
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/                # Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json
│       └── BackendWorker/         # Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json
├── EduSubmitCompose/              # Phần 3 & 5 – EduSubmit chạy bằng Docker Compose (+ BT3, BT4)
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env                       # MSSV=dtc245200137
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http              # 9 ca kiểm thử HTTP
│   ├── docker/                    # 5 Dockerfile (4 bắt buộc + Analytics.Worker BT4)
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Submission.RealtimeClient.Dockerfile
│   │   └── Analytics.Worker.Dockerfile
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/        # + /health, BT3 bắt lỗi trả 503 + Failed
│       ├── Notification.Api/      # + /health, bỏ hardcode localhost:5300 -> app.Run()
│       ├── Grading.Worker/        # + BT3 retry kết nối RabbitMQ (backoff + jitter)
│       ├── Submission.RealtimeClient/
│       └── Analytics.Worker/      # BT4 dịch vụ thống kê độc lập
├── anh/                           # Nơi lưu ảnh chụp màn hình B1–B7, PT1a–PT4
└── README.md
```

---

## 2. Kết quả kiểm thử Phần 2 – OpsDemo

Build local: `dotnet build` → **`0 Warning(s), 0 Error(s)`**.
Chạy Docker: `docker compose up -d --build` → `opsdemo-dtc245200137-backendworker-1 (healthy)` rồi `opsdemo-dtc245200137-webapi-1 (healthy)`.

| Ca | Yêu cầu | Kết quả thực tế |
|---|---|---|
| Ca 1 | `GET /health` | `HTTP 200 : Healthy` |
| Ca 2 | `GET /health/ready` | `HTTP 200 : Healthy` |
| Ca 3 | `GET /api/config` | `HTTP 200 : {"student":"dtc245200137","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"c094e5852a1a"}` |
| Ca 4 | `GET /api/status` | `HTTP 200 : {"student":"dtc245200137","webapi":"c094e5852a1a","elapsedMs":64,"backend":{"student":"dtc245200137","backend":"79d3e47b3a71","processId":1,"calls":1,...}}` (hai container có 2 mã `machine` khác nhau) |
| Ca 5 → Ca 6 | Bật `fail x 2`, gọi `/api/status` | `HTTP 200`, `elapsedMs: 1468`, `calls: 4`. Log WebApi: `Thu lai lan 1 sau 1084 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 365 ms. Ly do: HTTP 503` |
| Ca 7 → Ca 8 | Bật `slow 3000ms x 1`, gọi `/api/status` | `HTTP 200`, `elapsedMs: 3270`. Log WebApi: `Thu lai lan 1 sau 1227 ms. Ly do: TimeoutRejectedException` |
| Ca 9 → Ca 10 | Bật `fail x 10`, gọi `/api/status` | `HTTP 503`, `detail: "Da thu toi da 4 lan trong 2947 ms. Loi cuoi: HttpRequestException"` (3 lần retry: `592 ms`, `875 ms`, `1471 ms`) |
| Ca 11 | `DELETE /admin/fault` | `HTTP 204` |
| Ca 18 | `POST /api/jobs` bình thường | `HTTP 201`, `jobId: 13701`, `taskNo: 1` |
| Ca 17 | `POST /api/jobs` JSON hỏng | `HTTP 400` |
| O11-1 | `docker compose stop backendworker` | Log dừng êm: `[dtc245200137] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 4 task. Tam biet!` |
| O11-2 | `docker compose kill backendworker` | `docker compose ps -a`: `Exited (137)` (bị `SIGKILL` nên không kịp chạy `StopAsync`) |

### So sánh dung lượng image (Dockerfile nhiều giai đoạn)

| Image | Dung lượng | Ghi chú |
|---|---:|---|
| `mcr.microsoft.com/dotnet/sdk:10.0` | `1.3GB` | Chỉ dùng ở giai đoạn `build` |
| `opsdemo-dtc245200137-webapi:latest` | `343MB` | `aspnet:10.0`, nhỏ hơn ~4 lần SDK |
| `opsdemo-dtc245200137-backendworker:latest` | `342MB` | `aspnet:10.0` |
| `edusubmit/submission-api:bai8` | `342MB` | `aspnet:10.0` |
| `edusubmit/notification-api:bai8` | `342MB` | `aspnet:10.0` |
| `edusubmit/grading-worker:bai8` | `302MB` | `runtime:10.0` (console) |
| `edusubmit/realtime-client:bai8` | `303MB` | `runtime:10.0` (console) |

---

## 3. Kết quả kiểm thử Phần 3 – EduSubmit trong Docker Compose

Build local: `dotnet build` → **`0 Warning(s), 0 Error(s)`**.
Chạy Docker: `docker compose --profile client build` → `docker compose up -d`:

```text
NAME                                        STATUS                    PORTS
edusubmit-dtc245200137-grading-worker-1     Up 25 seconds             
edusubmit-dtc245200137-notification-api-1   Up 25 seconds (healthy)   0.0.0.0:5300->8080/tcp
edusubmit-dtc245200137-rabbitmq-1           Up 40 seconds (healthy)   0.0.0.0:5672->5672/tcp, 0.0.0.0:15672->15672/tcp
edusubmit-dtc245200137-submission-api-1     Up 26 seconds (healthy)   0.0.0.0:5200->8080/tcp
```

- **E6-1 (`docker compose run --rm realtime-client`):**
  ```text
  [dtc245200137] Da ket noi SignalR: http://notification-api:8080/hubs/submissions
  [dtc245200137] [08:43:12] Da nop submission 13701, status=Processing
  [dtc245200137] Dang theo doi submission:13701, cho toi da 15 giay...
  [dtc245200137] [08:43:14] SignalR: submission 13701 da cham xong, score=8
  ```
- **E6-2 & E6-3 (RabbitMQ Management API):**
  - Node: `rabbit@rmq-dtc245200137`
  - Connections: `Notification.Api-dtc245200137`, `Grading.Worker-dtc245200137`
- **E7 (`requests.http`):**
  - Ca 1 & Ca 2 (`GET /health`): `200 Healthy`, `200 Healthy`
  - Ca 3 (`GET http://localhost:5300/`): `{"service":"Notification.Api","student":"dtc245200137","machine":"00fb61e8c8c6","status":"running","hub":"/hubs/submissions"}`
  - Ca 4 (`POST /api/submissions`): `202 {"submissionId":13702,"status":"Processing","statusUrl":"/api/submissions/13702"}`
  - Ca 5 (`GET /api/submissions/13702/notifications`): `200 {"submissionId":13702,"studentId":"dtc245200137","score":8,"status":"Graded",...}`
  - Ca 6 (`GET /api/submissions/13702` trên Submission.Api): `200 {"submissionId":13702,"status":"Processing"}` (đúng thiết kế event-driven Bài 7)
  - Ca 7 (`GET /api/submissions/99999`): `404`
  - Ca 8 (JSON hỏng): `400`

> **Lưu ý kỹ thuật đã sửa từ Bài 7:** Trong `Notification.Api/Program.cs`, dòng `app.Run("http://localhost:5300");` ghi cứng cổng nên sẽ bỏ qua `ENV ASPNETCORE_HTTP_PORTS=8080` trong Docker; đã sửa thành `app.Run();` để dịch vụ nghe đúng cổng `8080` bên trong container.

---

## 4. Phá thử PT1 – PT4

| Ca | Dự đoán trước khi chạy | Kết quả thật (số liệu / log) | Giải thích |
|---|---|---|---|
| **PT1a** (`lose-reply`, **không** `Idempotency-Key`) | Backend tạo task rồi trả 500 giả mất phản hồi; WebApi tưởng lỗi nên retry `POST`, có thể tạo trùng 2 task cho cùng 1 job. | `jobId: 13702` nhận `HTTP 201` sau `599 ms` với `taskNo: 3`. `GET /api/tasks` cho thấy **`count: 3`** (tăng từ 1 lên 3): cả `task #2` và `task #3` đều thuộc **`jobId: 13702`** (`Nop bai khong co khoa`). Log WebApi: `Thu lai lan 1 sau 592 ms. Ly do: HTTP 500`. | Đây là lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi: server đã xử lý xong nhưng phản hồi bị mất. `StandardResilienceHandler` mặc định retry cả `POST`. Vì không có khóa định danh nên server không biết đây là yêu cầu gửi lại, dẫn đến **trùng lặp dữ liệu**. |
| **PT1b** (`lose-reply`, **có** `Idempotency-Key: dtc245200137-bai-01`) | WebApi vẫn retry khi gặp 500, nhưng Backend nhận ra cùng `Idempotency-Key` nên chỉ trả lại task cũ, không tạo task mới. | `jobId: 13703` nhận `HTTP 200` sau `1139 ms` với `taskNo: 4`, **`replay: true`**. `GET /api/tasks` có **`count: 4`** (chỉ tăng 1 task mới cho `jobId: 13703`). Log Backend: `task #4` → giả mất phản hồi 500 → `task #4 (TRUNG KHOA - tra lai ket qua cu)`. | Header **`Idempotency-Key`** giúp thao tác `POST` đạt tính **lũy đẳng (idempotent)**: dù mạng mất phản hồi và client/WebApi gửi lại nhiều lần, hiệu ứng ở Backend vẫn chỉ xảy ra **đúng 1 lần**. |
| **PT2** (Dừng `grading-worker`) | Người dùng vẫn nộp bài được (vì `submission-api` và `rabbitmq` còn sống) nhưng không nhận được điểm ngay; job nằm chờ trong hàng đợi bền và được chấm bù khi bật worker lại. | Khi `grading-worker` dừng: `realtime-client --no-deps` nộp bài **`13703`** (`202 Processing`) rồi timeout sau 15s (`Qua thoi gian cho thong bao SubmissionGraded.`). 2 bài nộp **`13704`**, **`13705`** cũng trả `202 Processing`. Queue **`edusubmit.grading.jobs`**: `Durable: True \| Messages Ready: 3 \| Consumers: 0`. Khi `start grading-worker`, worker chấm đúng thứ tự FIFO: `13703` (`08:44:21`, score=8), `13704` (`08:44:23`, score=6), `13705` (`08:44:25`, score=6). | Minh họa rõ **lỗi một phần (partial failure)**: hệ thống không sập toàn bộ. Nhờ **hàng đợi bền (`durable: true`)**, 3 bài nộp không hề mất và tự động được chấm bù theo đúng thứ tự ngay khi worker sống lại. |
| **PT3** (Dừng `rabbitmq`) | `POST /api/submissions` sẽ lỗi vì không kết nối được phụ thuộc chung RabbitMQ; `/health` vẫn báo `Healthy` vì chỉ kiểm tra tiến trình còn sống. | Khi `rabbitmq` dừng: Ca 9 (`POST /api/submissions`) trả **`HTTP 500`**, nhưng Ca 1 (`GET /health`) vẫn **`HTTP 200 : Healthy`** và `docker compose ps` vẫn báo `submission-api (healthy)`, `notification-api (healthy)`, `grading-worker Up`. Sau khi `start rabbitmq` và chờ 25s, `realtime-client` nộp bài **`13707`** nhận **`score=8`** sau 2s. Riêng bài **`13706`** gửi lúc RabbitMQ tắt vẫn kẹt mãi ở **`status: "Processing"`**. | RabbitMQ là **phụ thuộc chung**. `/health` là **liveness** (tiến trình còn sống), **không** kiểm tra kết nối RabbitMQ (khác `/health/ready`). Sau khi broker bật lại, các dịch vụ tự kết nối lại và xử lý bài mới bình thường; nhưng bài nộp lỗi giữa chừng bị kẹt `Processing` (đã khắc phục ở BT3). |
| **PT4** (Đặt `RabbitMq__HostName: localhost` cho `grading-worker`) | Trong container, `localhost` là chính container `grading-worker` chứ không phải RabbitMQ, nên worker sẽ không kết nối được và thoát lỗi. | `docker compose ps -a` cho thấy `edusubmit-dtc245200137-grading-worker-1` **`Exited (139)`** sau 5s. Log chỉ ra lỗi kết nối tại `Program.cs:line 16` (`ConnectionFactory.CreateConnectionAsync`). Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, worker chạy lại **`Up`**. | Trong Bài 7 (chạy trên máy thật), mọi tiến trình dùng chung mạng host nên `localhost` là máy thật. Trong Docker, mỗi container có **mạng loopback riêng**, nên phải dùng **tên service (`rabbitmq`)** để DNS nội bộ của Compose phân giải đúng IP container. Đã **khôi phục `rabbitmq`** trong `compose.yaml`. |

---

## 5. Phần 5 – Bài tập cộng điểm (BT3 & BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. `src/Grading.Worker/Program.cs`: thêm retry kết nối RabbitMQ tối đa 5 lần với **exponential backoff** (`1s, 2s, 4s, 8s`) + **jitter** (`0..500 ms`).
2. `EduSubmitCompose/compose.yaml`: thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`.
3. `src/Submission.Api/Program.cs`: bắt lỗi `PublishAsync`, đánh dấu bài `Failed` (`store.MarkFailed(submissionId)`) và trả **`HTTP 503`** kèm `ProblemDetails` rõ ràng.

**Kết quả kiểm thử thực tế khi dừng RabbitMQ:**
- `POST /api/submissions` → **`HTTP 503`**: `{"title":"RabbitMQ khong san sang","status":503,"detail":"Khong the day bai nop 13702 vao hang doi. Loi: BrokerUnreachableException"}`
- `GET /api/submissions/13702` → **`HTTP 200`**: `{"submissionId":13702,"status":"Failed"}` (không còn kẹt `Processing` như PT3!).

### BT4 – Thêm dịch vụ mới `Analytics.Worker`
- Tạo `src/Analytics.Worker/` (`Analytics.Worker.csproj`, `Program.cs`) và `docker/Analytics.Worker.Dockerfile` (không sửa `Grading.Worker`).
- Thêm service `analytics-worker` vào `EduSubmitCompose/compose.yaml` và solution.
- **Kết quả kiểm thử thực tế:**
  - Exchange bindings trên `edusubmit.submission.events`:
    - `edusubmit.submission.events -> edusubmit.analytics.submission-graded (key: submission.graded)`
    - `edusubmit.submission.events -> edusubmit.notifications.submission-graded (key: submission.graded)`
  - Log `analytics-worker-1`:
    ```text
    [dtc245200137] Analytics.Worker dang nghe edusubmit.submission.events -> edusubmit.analytics.submission-graded
    [dtc245200137] [Analytics] Nhan submission 13701 score=8 | Tong bai=1, Diem TB=8.00
    ```

---

## 6. Danh sách ảnh cần chụp bổ sung (bằng `Win+Shift+S` có đồng hồ thanh tác vụ)

Thư mục `anh/` đã được tạo sẵn. Do quá trình thực thi chạy qua terminal tự động không chụp màn hình GUI Windows, sinh viên mở các cửa sổ tương ứng và lưu đúng tên sau:

- [ ] `anh/B1.png`: 2 terminal `dotnet run` (BackendWorker, WebApi) + phản hồi ca 4 (`200`, `"student":"dtc245200137"`)
- [ ] `anh/B2.png`: `OpsDemo` — `docker compose ps` (2 container healthy tên `opsdemo-dtc245200137-...`) + phản hồi ca 3 (`"runMode":"docker-compose"`)
- [ ] `anh/B3.png`: `OpsDemo` — phản hồi ca 6 (`200`, `elapsedMs > 1000`) + log `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200137]`
- [ ] `anh/B4.png`: `EduSubmitCompose` — `docker compose ps` thấy 4 container `edusubmit-dtc245200137-...`, 3 `(healthy)`
- [ ] `anh/B5.png`: `docker compose run --rm realtime-client` nhận điểm + RabbitMQ tab Connections (`Grading.Worker-dtc245200137`, `Notification.Api-dtc245200137`, góc phải `rabbit@rmq-dtc245200137`)
- [ ] `anh/B6.png`: VS Code `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200137"`) bên phải
- [ ] `anh/PT1a.png`, `anh/PT1b.png`: kết quả PT1a (trùng task) và PT1b (có `Idempotency-Key`, `replay: true`)
- [ ] `anh/PT2a.png`, `anh/PT2b.png`: kết quả PT2 (tab Queues `edusubmit.grading.jobs` + log chấm bù sau khi start)
- [ ] `anh/PT3a.png`, `anh/PT3b.png`: kết quả PT3 (dừng RabbitMQ + nộp bài mới sau khi bật lại)
- [ ] `anh/PT4.png`: `compose.yaml` đổi tạm `localhost` + `docker compose ps -a` + log `grading-worker`
- [ ] `anh/B7.png`: BT3/BT4 (`503` + `Failed` khi dừng RabbitMQ, và RabbitMQ Exchange bindings có thêm `edusubmit.analytics.submission-graded`)

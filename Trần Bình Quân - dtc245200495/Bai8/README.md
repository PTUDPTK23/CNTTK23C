# Bài 8 – Vận hành hệ thống phân tán (Docker Compose, quan sát và xử lý lỗi)

- **Họ tên:** Trần Bình Quân
- **MSSV:** `dtc245200495`
- **Mã job / bài nộp bắt đầu từ:** `49501` (`int.Parse("0495") * 100 + 1`)
- **Môi trường chạy thực tế:** .NET 10 SDK / Docker Desktop 4.103.0 (Engine 29.10.2) / `rabbitmq:3-management`

> **Lưu ý về ảnh chụp màn hình (`anh/`):** Thư mục `anh/` đã được tạo sẵn nhưng chưa có ảnh vì cần chụp trực tiếp từ màn hình Windows (`Win+Shift+S`, thấy đồng hồ trên thanh tác vụ). Danh sách ảnh cần chụp và lệnh tương ứng nằm ở cuối tài liệu này.

---

## 1. Cấu trúc thư mục

```text
bai8/
├── OpsDemo/
│   ├── OpsDemo.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/ (Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
│       └── BackendWorker/ (Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   ├── docker/ (Submission.Api.Dockerfile, Notification.Api.Dockerfile, Grading.Worker.Dockerfile, Submission.RealtimeClient.Dockerfile)
│   └── src/ (EduSubmit.Contracts, Submission.Api, Notification.Api, Grading.Worker, Submission.RealtimeClient)
├── anh/
└── README.md
```

### Ghi chú điều chỉnh so với mã nguồn Bài 7 trên máy
1. Trong thư mục Bài 7 (`Trần Bình Quân - dtc245200495\Bai7\EventDrivenNotificationSystem`), các project đang đặt `<TargetFramework>net11.0</TargetFramework>`, trong khi Docker image của đề là `10.0`. Đã đổi sang `net10.0` trong bản sao `EduSubmitCompose` để tương thích hoàn toàn với `mcr.microsoft.com/dotnet/sdk:10.0`, `aspnet:10.0`, `runtime:10.0`.
2. `Grading.Worker/Program.cs` cũ dùng `RabbitMq_HostName` (1 dấu gạch dưới) và chưa phát sự kiện `SubmissionGradedEvent`; `Notification.Api/Program.cs` và `Submission.RealtimeClient/Program.cs` còn là template mặc định. Đã hoàn thiện đầy đủ theo hợp đồng `Messages.cs` và sửa đúng biến môi trường `RabbitMq__HostName` (2 dấu gạch dưới).

---

## 2. Kết quả kiểm thử Phần 2 – `OpsDemo`

### O4 – Cấu hình phân lớp (chạy cục bộ trên máy `DESKTOP-CGA006A`)
| Mã | Cấu hình | Phản hồi `/api/config` | Log khởi động |
|----|----------|------------------------|---------------|
| O4-1 | Chỉ `appsettings.json` | `"runMode":"appsettings.json"` | `[dtc245200495] WebApi khoi dong. RunMode=appsettings.json, BackendUrl=http://localhost:5100, May=DESKTOP-CGA006A` |
| O4-2 | Thêm `$env:DEMO_RunMode="bien-moi-truong"` | `"runMode":"bien-moi-truong"` | `[dtc245200495] WebApi khoi dong. RunMode=bien-moi-truong, BackendUrl=http://localhost:5100, May=DESKTOP-CGA006A` |
| O4-3 | Thêm `-- --RunMode=dong-lenh` (khi biến môi trường vẫn còn) | `"runMode":"dong-lenh"` | `[dtc245200495] WebApi khoi dong. RunMode=dong-lenh, BackendUrl=http://localhost:5100, May=DESKTOP-CGA006A` |

**Giải thích:** Trong .NET, nguồn cấu hình nạp sau ghi đè nguồn nạp trước. Vì gọi `AddEnvironmentVariables("DEMO_")` rồi nạp lại `AddCommandLine(args)`, thứ tự ưu tiên giữ đúng: `appsettings.json` < biến môi trường `DEMO_*` < đối số dòng lệnh.

### O8 – Docker Compose (2 container)
- Thứ tự khởi động: `opsdemo-dtc245200495-backendworker-1` (`Waiting` → `Healthy`) rồi `opsdemo-dtc245200495-webapi-1` (`Started`).
- `docker compose ps`: cả 2 container `healthy`:
  - `opsdemo-dtc245200495-backendworker-1`: `0.0.0.0:5100->8080/tcp` (mã máy `ebe135572d5e`, `processId: 1`)
  - `opsdemo-dtc245200495-webapi-1`: `0.0.0.0:5000->8080/tcp` (mã máy `bb5693d3827e`)
- Ca 3 (`GET /api/config`): `{"student":"dtc245200495","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"bb5693d3827e"}`
- Ca 4 (`GET /api/status`): `200`, `elapsedMs: 89`, hai trường `webapi` (`bb5693d3827e`) và `backend.backend` (`ebe135572d5e`) khác nhau vì mỗi container là một máy riêng.
- O8-5 (khi `docker compose stop backendworker`):
  - Ca 1 (`GET /health`): `[200] Healthy` (`webapi` vẫn `healthy` trong `docker compose ps`)
  - Ca 2 (`GET /health/ready`): `[503] Unhealthy` (`Khong goi duoc Backend: TaskCanceledException`)

### O9 – Timeout và Retry (`AddStandardResilienceHandler`)
| Mã | Thao tác | Kết quả thực tế | Log `webapi-1` |
|----|----------|-----------------|----------------|
| O9-1 | Ca 5 (`fail` × 2) → Ca 6 | `[200]`, `elapsedMs: 2240`, `calls: 3` | `Thu lai lan 1 sau 793 ms. Ly do: HTTP 503`; `Thu lai lan 2 sau 1418 ms. Ly do: HTTP 503`; `/api/status OK sau 2240 ms` |
| O9-3 | Ca 7 (`slow` 3000 ms × 1) → Ca 8 | `[200]`, `elapsedMs: 2413`, `calls: 5` | `Thu lai lan 1 sau 391 ms. Ly do: TimeoutRejectedException`; `/api/status OK sau 2413 ms` |
| O9-4 | Ca 9 (`fail` × 10) → Ca 10 | `[503]` `"Da thu toi da 4 lan trong 4706 ms. Loi cuoi: HttpRequestException"` | `Thu lai lan 1 sau 953 ms`, `lan 2 sau 1733 ms`, `lan 3 sau 2009 ms`, `THAT BAI sau 4706 ms` |
| O9-5 | Ca 11 (`DELETE /admin/fault`) | `[204]` | Đã tắt lỗi giả lập |

**Giải thích:** `AttemptTimeout = 2 s` cắt các lần gọi chậm (Ca 7/8 phát sinh `TimeoutRejectedException`), `TotalRequestTimeout = 15 s` bao trùm toàn chuỗi thử. Không dùng `client.Timeout = 5 s` vì sẽ cắt ngang chuỗi retry (backoff mũ + jitter).

### O10 – Tạo job qua `POST /api/jobs`
- O10-1 (Ca 18): `[201]`, `jobId: 49501`, `taskNo: 1`, `replay: false`, `elapsedMs: 16`.
- O10-2 (Ca 16): `[200]`, `count: 1`, chứa `taskNo: 1` (`jobId: 49501`).
- O10-3 (Ca 17 – JSON hỏng): `[400]`.

### O11 – Dừng êm (`stop`), giết ngay (`kill`) và quan sát
- `docker compose stop backendworker`: gửi `SIGTERM`, ứng dụng chạy `StopAsync`, ghi log:
  `[dtc245200495] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 4 task. Tam biet!`
- `docker compose kill backendworker`: gửi `SIGKILL`, `docker compose ps -a` hiện `Exited (137)`, không kịp chạy `StopAsync`.
- `docker stats --no-stream`: `opsdemo-dtc245200495-webapi-1` dùng `38.12MiB` RAM.
- `docker images`:
  - `opsdemo-dtc245200495-webapi:latest`: `343MB`
  - `opsdemo-dtc245200495-backendworker:latest`: `342MB`
  - `mcr.microsoft.com/dotnet/sdk:10.0`: `1.3GB` (image chạy nhỏ hơn ~3.8 lần nhờ Dockerfile hai giai đoạn).

---

## 3. Kết quả kiểm thử Phần 3 – `EduSubmitCompose`

- **E5 – Build & Up:** Build cả 4 image (`--profile client build`) thành công; `docker compose up -d` chờ `rabbitmq-1` đạt `healthy` (qua `rabbitmq-diagnostics -q check_port_connectivity`) rồi mới bật 3 dịch vụ .NET.
- `docker compose ps`: 4 container `Up`, 3 container `(healthy)` (`rabbitmq`, `submission-api`, `notification-api`), `grading-worker` chỉ `Up` và không mở cổng (`ports`) ra máy thật.
- **E6 – Máy khách trong container (`docker compose run --rm realtime-client`):**
  ```text
  [dtc245200495] Da ket noi SignalR: http://notification-api:8080/hubs/submissions
  [09:34:24] Da nop submission 49501, status=Processing
  Dang theo doi submission:49501, cho toi da 15 giay...
  [09:34:26] SignalR: submission 49501 da cham xong, score=8
  ```
- **RabbitMQ Management (`http://localhost:15672`):**
  - Node: `rabbit@rmq-dtc245200495`
  - Connections: `Grading.Worker-dtc245200495`, `Notification.Api-dtc245200495`
- **E7 – `requests.http` (ca 1–8):**
  - Ca 1 (`GET :5200/health`): `[200] Healthy`
  - Ca 2 (`GET :5300/health`): `[200] Healthy`
  - Ca 3 (`GET :5300/`): `[200] {"service":"Notification.Api (Bai 8)","student":"dtc245200495","machine":"eeaef07e1d4e"}`
  - Ca 4 (`POST :5200/api/submissions`): `[202] {"submissionId":49502,"status":"Processing","statusUrl":"/api/submissions/49502"}`
  - Ca 5 (`GET :5300/api/submissions/49502/notifications`): `[200] {"submissionId":49502,"studentId":"dtc245200495","score":8,"status":"Graded","gradedAt":"2026-12-31T09:34:29.3165418+00:00"}`
  - Ca 6 (`GET :5200/api/submissions/49502`): `[200] {"submissionId":49502,"status":"Processing"}` (giữ đúng thiết kế hướng sự kiện Bài 7)
  - Ca 7 (`GET :5200/api/submissions/99999`): `[404]`
  - Ca 8 (`POST` JSON hỏng): `[400]`

---

## 4. Phần 4 – Phá thử PT1–PT4

| Ca | Dự đoán (trước khi chạy) | Kết quả thực tế | Giải thích |
|----|--------------------------|-----------------|------------|
| **PT1a** (`OpsDemo`, `lose-reply` × 1, `POST` **không** có `Idempotency-Key`) | `WebApi` thấy lỗi 500 nên tự thử lại `POST`; Backend đã tạo task lần đầu nên sẽ bị **trùng 2 task** cho cùng 1 job. | Ca 13 trả `[201]`, `jobId: 49502`, `elapsedMs: 1312`, `backend.taskNo: 3`, `replay: false`. Log `webapi`: `Thu lai lan 1 sau 1306 ms. Ly do: HTTP 500`. Ca 16 có **2 task trùng nhau** (`taskNo: 2` và `taskNo: 3` đều có `jobId: 49502`). | Đây là lỗi **bỏ sót khi gửi (send-omission)**: Backend đã xử lý xong task `#2` nhưng phản hồi bị giả lập thành HTTP 500. `StandardResilienceHandler` mặc định thử lại mọi phương thức HTTP, kể cả `POST` không lũy đẳng, dẫn đến ghi trùng dữ liệu. |
| **PT1b** (`OpsDemo`, `lose-reply` × 1, `POST` **có** `Idempotency-Key: dtc245200495-bai-01`) | `WebApi` vẫn thử lại sau lỗi 500, nhưng Backend nhận ra khóa đã tồn tại nên trả kết quả cũ và **không tạo task thứ 2**. | Ca 15 trả `[200]`, `jobId: 49503`, `elapsedMs: 979`, `backend.taskNo: 4`, `replay: true`. Log `webapi`: `Thu lai lan 1 sau 969 ms. Ly do: HTTP 500`. Log `backendworker`: `task #4 (TRUNG KHOA - tra lai ket qua cu)`. Ca 16 chỉ có **1 task duy nhất** (`taskNo: 4`) cho `jobId: 49503`. | Nhờ header `Idempotency-Key` được `WebApi` chuyển tiếp và `TaskStore` lưu bảng `_byKey`, thao tác `POST` trở thành **lũy đẳng (idempotent)**: retry vẫn an toàn, không tạo bản ghi trùng. |
| **PT2** (`EduSubmit`, dừng `grading-worker`, chạy `realtime-client --no-deps`, gửi thêm 2 lần Ca 4, rồi `start` lại worker) | `Submission.Api` vẫn nhận bài 202 và đẩy job vào hàng đợi bền `edusubmit.grading.jobs`; `realtime-client` sẽ hết giờ sau 15 s vì không có worker chấm; khi bật lại worker, cả 3 bài được chấm lần lượt và không mất bài nào. | `realtime-client` nộp `49503` rồi báo `HET GIO: chua nhan duoc ket qua cham cho submission 49503 sau 15 giay`. Hai lần Ca 4 trả `[202]` (`49504`, `49505`). Hàng đợi `edusubmit.grading.jobs`: `durable=True`, `messages_ready=3`, `consumers=0`. Sau khi `start grading-worker`, worker chấm đúng thứ tự: `49503` (`09:35:22`), `49504` (`09:35:24`), `49505` (`09:35:26`), tất cả `score=8`. | Đây là **lỗi một phần (partial failure)**: chỉ `grading-worker` dừng, còn `submission-api`, `notification-api` và `rabbitmq` vẫn hoạt động bình thường. Nhờ hàng đợi bền (`durable=True`) và tin nhắn bền (`Persistent=true`), bài nộp không bị mất và được xử lý tuần tự ngay khi worker sống lại. |
| **PT3** (`EduSubmit`, dừng `rabbitmq`, gửi Ca 9 & Ca 1, sau đó bật lại RabbitMQ 25 s và nộp bài mới) | `POST /api/submissions` (Ca 9) sẽ lỗi 500 vì không kết nối được RabbitMQ, nhưng `/health` (Ca 1, Ca 2) vẫn trả 200 vì chỉ kiểm tra tiến trình còn sống. Bài mới sau khi bật lại RabbitMQ cần kiểm tra xem các dịch vụ có tự kết nối lại không. | Ca 9 trả `[500]`; Ca 1 (`/health` của `submission-api`) và Ca 2 (`/health` của `notification-api`) vẫn `[200] Healthy`; `docker compose ps` vẫn ghi cả 2 API `healthy`. Sau khi bật lại RabbitMQ 25 s, `realtime-client` nộp `49507` và nhận `score=8` sau 2 s (`09:36:02` → `09:36:04`). Với bài `49506` (lúc RabbitMQ tắt): `GET :5200/api/submissions/49506` trả `[200] Processing` nhưng `GET :5300/api/submissions/49506/notifications` trả `[404]`. | RabbitMQ là **phụ thuộc chung**. `/health` chỉ kiểm tra tiến trình web còn trả lời (liveness), không kiểm tra kết nối RabbitMQ (readiness), nên container vẫn `healthy` dù nghiệp vụ gửi bài đang lỗi. `Submission.Api` tạo `submissionId=49506` trong bộ nhớ trước khi gọi `PublishAsync` nên bài đó bị kẹt ở `Processing` mà không có job trong hàng đợi. Sau khi RabbitMQ bật lại, kết nối của worker và `Notification.Api` tự hồi phục nên bài `49507` được chấm và đẩy SignalR bình thường. |
| **PT4** (`EduSubmit`, sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`) | Bên trong container `grading-worker`, `localhost` là chính nó (không có RabbitMQ) nên worker sẽ báo lỗi không kết nối được `127.0.0.1:5672` và thoát. | `docker compose ps -a` cho thấy `edusubmit-dtc245200495-grading-worker-1` ở trạng thái `Exited (139)`. Log báo `BrokerUnreachableException: None of the specified endpoints were reachable` → `SocketException (111): Connection refused` tới `127.0.0.1:5672`. Sau khi sửa lại `rabbitmq` và `docker compose up -d`, worker chạy lại `Up`. | Ở Bài 7 (chạy trực tiếp trên máy thật), mọi tiến trình dùng chung mạng host nên `localhost` trỏ tới RabbitMQ. Trong Docker Compose, mỗi container có mạng riêng, nên `localhost` chỉ trỏ về chính container đó. Các dịch vụ phải gọi nhau qua **tên service** (`rabbitmq`). Đã khôi phục `RabbitMq__HostName: rabbitmq` trong `EduSubmitCompose/compose.yaml`. |

---

## 5. Danh sách ảnh cần tự chụp để nộp (`anh/`)

Dùng `Win+Shift+S` chụp cửa sổ terminal / VS Code / trình duyệt (thấy đồng hồ Windows):
- `B1.png` (O3): 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) + phản hồi Ca 4 (`200`, `dtc245200495`).
- `B2.png` (O8): `OpsDemo` – `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200495-...` + phản hồi Ca 3 (`"runMode":"docker-compose"`).
- `B3.png` (O9): Phản hồi Ca 6 (`200`, `elapsedMs > 1000`) + log `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200495]`.
- `B4.png` (E5): `EduSubmitCompose` – `docker compose ps` thấy 4 container `edusubmit-dtc245200495-...`, 3 `(healthy)`, cột `PORTS`.
- `B5.png` (E6): `docker compose run --rm realtime-client` nhận `score=8` + trình duyệt `http://localhost:15672` tab **Connections** (node `rabbit@rmq-dtc245200495`).
- `B6.png` (E7): VS Code mở `requests.http` bên trái, phản hồi Ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200495"`) bên phải.
- `PT1a.png`, `PT1b.png`: `OpsDemo` Ca 12–16 (trước và sau khi có `Idempotency-Key`).
- `PT2a.png`, `PT2b.png`: Dừng `grading-worker`, tab **Queues** (`edusubmit.grading.jobs`), log worker sau khi `start` lại.
- `PT3a.png`, `PT3b.png`: Dừng `rabbitmq` (Ca 9, Ca 1, `docker compose ps`) và nộp bài mới sau khi `start` lại.
- `PT4.png`: Dòng `RabbitMq__HostName: localhost` trong `compose.yaml` + `ps -a` + log lỗi `grading-worker` (nhớ sửa lại `rabbitmq` sau khi chụp!).

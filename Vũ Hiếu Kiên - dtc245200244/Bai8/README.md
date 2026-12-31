# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Vũ Hiếu Kiên – `dtc245200244` (lớp CNTT K23C)
- **Nội dung:** OpsDemo (8 kỹ thuật vận hành: cấu hình phân lớp, health check, Dockerfile 2 giai đoạn, Docker Compose, timeout + retry, Idempotency-Key, dừng êm, quan sát) và EduSubmit chạy bằng Docker Compose.
- **Công nghệ:** .NET 10, ASP.NET Core Minimal API, `Microsoft.Extensions.Http.Resilience` 10.11.1 (Polly), RabbitMQ.Client 7.2.2, SignalR Client 10.0.15, Docker Desktop 29.10.2, Docker Compose, RabbitMQ 3-management.
- **Định danh:** MSSV `dtc245200244`; mã job OpsDemo bắt đầu `24401`; mã bài nộp EduSubmit bắt đầu `24401`; tag log `[dtc245200244]`.

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/
│   ├── OpsDemo.slnx
│   ├── compose.yaml          # 2 service: webapi + backendworker
│   ├── .env                  # MSSV=dtc245200244
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http         # 18 ca kiểm thử
│   ├── NuGet.Config          # tránh nguồn NuGet lỗi cấu hình trên máy
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/           # Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/
│       └── BackendWorker/    # Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml          # rabbitmq + submission-api + notification-api + grading-worker + analytics-worker
│   ├── .env                  # MSSV=dtc245200244
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http         # 9 ca kiểm thử
│   ├── NuGet.Config
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Submission.RealtimeClient.Dockerfile
│   │   └── Analytics.Worker.Dockerfile      # BT4
│   └── src/                  # Contracts, Submission.Api, Notification.Api, Grading.Worker, RealtimeClient, Analytics.Worker
├── anh/                      # ảnh minh chứng B1..B6, PT1a..PT4, B7 (nếu làm nâng cao)
└── README.md
```

## 2. Cách chạy

### 2.1. Build kiểm tra

```powershell
cd E:\UDPT\Bai8\OpsDemo
dotnet build OpsDemo.slnx

cd E:\UDPT\Bai8\EduSubmitCompose
dotnet build EventDrivenNotificationSystem.slnx
```

Kết quả thật: cả hai solution **0 Warning(s), 0 Error(s)**.

### 2.2. OpsDemo chạy bằng Docker Compose

```powershell
cd E:\UDPT\Bai8\OpsDemo
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
```

- WebApi: `http://localhost:5000`; BackendWorker: `http://localhost:5100`.
- Trong container, WebApi gọi Backend bằng tên service `http://backendworker:8080`, không dùng `localhost`.
- Chạy tay 2 tiến trình (trước khi học Docker): `dotnet run --project src/BackendWorker` (cổng 5100) và `dotnet run --project src/WebApi` (cổng 5000); khi đó `BackendUrl` lấy từ `appsettings.json` là `http://localhost:5100`.
- Tắt: `docker compose down`.

### 2.3. EduSubmit chạy bằng Docker Compose

```powershell
cd E:\UDPT\Bai8\EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps                     # chờ RabbitMQ healthy (~15-25 giây)
docker compose run --rm realtime-client
```

- Cửa ra máy thật: Submission.Api `http://localhost:5200`, Notification.Api `http://localhost:5300`, RabbitMQ `http://localhost:15672` (guest/guest).
- Trong mạng compose, các dịch vụ gọi nhau bằng tên service: `rabbitmq`, `submission-api`, `notification-api`; cổng bên trong container là `8080`.
- `grading-worker` và `analytics-worker` không mở `ports` vì chỉ chủ động kết nối ra RabbitMQ.
- Bật BT4 nên `docker compose ps` có thêm `analytics-worker` (tổng 5 container: rabbitmq, submission-api, notification-api, grading-worker, analytics-worker; 3 container có healthcheck healthy).
- Tắt: `docker compose down`.

## 3. Giải thích các kỹ thuật

### 3.1. Cấu hình phân lớp (Bước O4)

Thứ tự nạp của .NET: `appsettings.json` → `appsettings.{Environment}.json` → biến môi trường → đối số dòng lệnh. Nguồn nạp **sau** thắng nguồn nạp trước. WebApi thêm nguồn biến môi trường tiền tố `DEMO_` (`DEMO_RunMode=...` → khóa `RunMode`) rồi nạp lại `AddCommandLine(args)` để dòng lệnh vẫn là nguồn ưu tiên cao nhất.

Kết quả thí nghiệm thực tế:

| Lần chạy | Nguồn có hiệu lực | `runMode` nhận được |
|---|---|---|
| Chỉ `appsettings.json` | appsettings | `appsettings.json` |
| Thêm `$env:DEMO_RunMode="bien-moi-truong"` | biến môi trường DEMO_ | `bien-moi-truong` |
| Thêm `-- --RunMode=dong-lenh` | dòng lệnh | `dong-lenh` |
| Docker Compose (`DEMO_RunMode=docker-compose`) | biến môi trường trong compose | `docker-compose` |

Nhờ vậy cùng một code dùng được khi chạy tay (`BackendUrl=http://localhost:5100`) và trong Docker (`BackendUrl=http://backendworker:8080`) chỉ bằng cấu hình.

### 3.2. Health check (Bước O5)

- `GET /health` trả `Healthy` khi **tiến trình còn sống**, không phụ thuộc Backend (WebApi dùng `Predicate = _ => false`).
- `GET /health/ready` kiểm tra thêm `BackendReachableCheck` (gọi `GET /health` của Backend bằng `HttpClient BackendNoRetry`, timeout 2s): Backend tắt → `503 Unhealthy`.
- Image `aspnet:10.0` không có `curl`, nên Dockerfile dùng `CMD ["dotnet","WebApi.dll","--health"]`: chương trình tự gọi `http://localhost:8080/health` rồi thoát mã `0` (khỏe) hoặc `1` (ốm).
- Trong compose, `depends_on: backendworker: condition: service_healthy` làm WebApi chờ Backend **healthy** rồi mới chạy.

### 3.3. Dockerfile nhiều giai đoạn (Bước O7, E3)

- Giai đoạn `build` dùng `mcr.microsoft.com/dotnet/sdk:10.0`: copy `Shared/` + `.csproj` trước rồi `dotnet restore` để cache lớp restore; sau đó copy toàn bộ code và `dotnet publish`.
- Giai đoạn chạy dùng `aspnet:10.0` (API) hoặc `runtime:10.0` (worker/client) nhỏ hơn nhiều so với SDK; chỉ copy kết quả `/app` từ giai đoạn build, không mang mã nguồn/trình biên dịch.
- Image WebApi/BackendWorker thực tế ~342–343 MB so với image SDK 1.3 GB.
- `.dockerignore` loại `bin/`, `obj/`, `.vs/`, `*.user`.

### 3.4. Docker Compose (Bước O8, E4)

- `name: opsdemo-${MSSV}` / `edusubmit-${MSSV}` lấy MSSV từ `.env` → tên container có MSSV, dễ nhận biết.
- `localhost` trong container là **chính container**; muốn gọi container khác dùng **tên service** (`backendworker`, `rabbitmq`, `submission-api`, `notification-api`).
- `ports: "5000:8080"` nối cổng máy thật vào cổng ứng dụng trong container.
- `depends_on` + `condition: service_healthy` chờ healthcheck; RabbitMQ dùng `rabbitmq-diagnostics -q check_port_connectivity` để chỉ healthy khi cổng 5672 nhận kết nối.
- `stop_grace_period: 10s` cho BackendWorker thời gian dừng êm trước khi bị SIGKILL; trong .NET đặt `HostOptions.ShutdownTimeout = 8s`.

### 3.5. Timeout + retry (Bước O9)

`AddStandardResilienceHandler` gắn bộ chịu lỗi cho `HttpClient("Backend")`:

- `AttemptTimeout = 2s` mỗi lần thử; `TotalRequestTimeout = 15s` cho cả chuỗi.
- `MaxRetryAttempts = 3` → tối đa 4 lần thử (1 lần đầu + 3 lần lại).
- Backoff exponential, delay 1s → khoảng 1s, 2s, 4s, cộng jitter ngẫu nhiên nên thời gian thực tế không tròn.
- Không đặt `client.Timeout = 5s` vì timeout của HttpClient bao trùm cả các lần thử lại, sẽ cắt ngang retry.
- `OnRetry` ghi log `Thu lai lan ... sau ... ms. Ly do: ...` để quan sát.
- Lỗi tạm thời (503, timeout) được che; lỗi kéo dài quá số lần thử vẫn trả `503 Backend khong tra loi`.
- `BackendNoRetry` dùng riêng cho health check: hỏi 1 lần, không retry.

Kết quả thật:

- Bật `fail` 2 lần rồi gọi `/api/status`: **200**, `elapsedMs=1497`, Backend `calls=4`; log WebApi: `Thu lai lan 1 sau 847 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 633 ms. Ly do: HTTP 503`.
- Bật `slow` 3s (lớn hơn AttemptTimeout 2s) 1 lần: lần đầu bị timeout, retry lần sau thành công; log có `TimeoutRejectedException`.
- Bật `fail` 10 lần: sau 4 lần thử trả `503`, `detail: Da thu toi da 4 lan trong ... ms. Loi cuoi: HttpRequestException`.

### 3.6. Idempotency-Key (Bước O10)

- `POST /api/jobs` cấp `jobId` mới bắt đầu từ `24401` (`StudentInfo.IdBase + Interlocked.Increment`).
- Nếu client gửi header `Idempotency-Key`, WebApi chuyển tiếp sang Backend trong `POST /api/tasks`.
- `TaskStore.Add` lưu task theo key: gặp lại cùng key thì trả kết quả cũ với `replay: true`, **không tạo task mới**.
- Vì `StandardResilienceHandler` mặc định retry cả POST, khi Backend xử lý xong nhưng giả lập mất phản hồi (lose-reply trả 500), WebApi sẽ thử lại POST:
  - **Không có key**: task bị tạo 2 lần (trùng).
  - **Có key**: lần retry nhận lại kết quả cũ (`replay=true`), chỉ có 1 task.

Kết quả PT1 thực tế:

- PT1a (không key): `jobId=24401`; Backend có **2 task** cùng job `24401` (taskNo 1 và 2), `/api/tasks` `count=2`.
- PT1b (key `dtc245200244-bai-01`): `jobId=24402`; Backend trả `taskNo=3`, `replay=true`, tổng `count=3` (job 24402 chỉ có **1 task**).

### 3.7. Dừng êm và giết ngay (Bước O11)

- `docker compose stop` gửi SIGTERM → .NET gọi `StopAsync` của `BackgroundService`, `DemoWorkerService` xử lý nốt task, ghi log `Worker dang dung (SIGTERM)... Tam biet!`, thoát mã 0.
- `docker compose kill` gửi SIGKILL → không kịp dọn dẹp, container `Exited (137)`.
- `docker stats` cho thấy mỗi container chỉ vài chục MiB RAM; `docker images` cho thấy image ứng dụng ~340 MB.

## 4. Kết quả kiểm thử EduSubmit

- Build 4 Dockerfile (và Analytics.Worker cho BT4): thành công.
- `docker compose up -d`: RabbitMQ healthy (~15–25s), hai API healthy; `grading-worker`, `analytics-worker` Up.
- `realtime-client` trong container: kết nối SignalR bằng `http://notification-api:8080`, nộp bài **24401**, nhận thông báo chấm xong `score=8` sau ~2s.
- `POST /api/submissions` (ca 4): `202` `{"submissionId":24402,"status":"Processing","statusUrl":"/api/submissions/24402"}`.
- Sau ~2s `GET :5300/api/submissions/24402/notifications`: `200` `{"submissionId":24402,"studentId":"dtc245200244","score":8,"status":"Graded",...}`.
- `GET :5200/api/submissions/24402`: vẫn `Processing` (đúng thiết kế Bài 7 – kết quả đi theo sự kiện sang Notification.Api, không quay về Submission.Api).
- `GET :5200/api/submissions/99999`: `404`; JSON hỏng: `400`.
- `GET :5300/`: có `student: dtc245200244` và `machine` là mã container (12 ký tự) khác tên máy thật.
- Analytics.Worker (BT4) nhận cả `submission.received` và `submission.graded`, in thống kê `da nhan 1 bai, da cham 1 bai`; hàng đợi `edusubmit.analytics.submission-events` có consumer.

## 5. Phá thử PT1–PT4

### PT1 – OpsDemo: Backend làm xong nhưng "mất phản hồi"

- **Dự đoán trước khi làm:** Do WebApi retry cả POST khi gặp HTTP 500, nếu không có `Idempotency-Key` job sẽ bị tạo trùng 2 lần; nếu có key, lần retry trả lại kết quả cũ nên chỉ tạo 1 task.
- **Kết quả thật:**
  - PT1a: ca 12 bật `lose-reply` 1 lần; ca 13 POST không key → WebApi thử lại sau HTTP 500, kết quả cuối `201`, `jobId=24401`; ca 16 `/api/tasks` có `count=2` gồm taskNo 1 và 2 cùng job `24401` (trùng).
  - PT1b: ca 14 bật lại `lose-reply`; ca 15 POST có `Idempotency-Key: dtc245200244-bai-01` → WebApi retry, kết quả cuối `200`, `jobId=24402`, Backend `taskNo=3`, `replay=true`; `/api/tasks` `count=3` (job 24402 chỉ 1 task).
- **Giải thích:** `lose-reply` là lỗi dạng send-omission: Backend đã xử lý xong nhưng trả 500 giả lập mất phản hồi. WebApi thấy 500 nên thử lại POST. Không có khóa, mỗi lần thử lại tạo thêm task mới (không lũy đẳng). Có `Idempotency-Key`, Backend nhận ra yêu cầu gửi lại qua khóa trong `_byKey`, trả lại kết quả cũ và không tạo task mới → lũy đẳng.

### PT2 – EduSubmit: dừng Grading.Worker

- **Dự đoán:** Máy khách nộp bài vẫn nhận `202 Processing` nhưng chờ SignalR quá 15s không có thông báo; job nằm trong hàng đợi bền `edusubmit.grading.jobs` (Ready tăng, Consumers=0). Bật lại worker thì các job được chấm lần lượt, không mất bài.
- **Kết quả thật:** Dừng worker, chạy `realtime-client --rm --no-deps`: nộp `24403`, hết 15s báo `Qua thoi gian cho thong bao SubmissionGraded.`; gửi thêm 2 bài `24404`, `24405` đều `202`. RabbitMQ tab Queues thấy hàng đợi còn message chờ, `Consumers=0`; `docker compose ps` vẫn có RabbitMQ, Submission.Api, Notification.Api healthy, worker không còn trong danh sách. Bật lại worker, log lần lượt chấm `24403`, `24404`, `24405` (score=8), Notification.Api nhận và lưu thông báo `Graded` cho `24403`.
- **Giải thích:** Worker không phải thành phần bắt buộc để API nhận bài; hàng đợi durable giữ job trên broker. Đây là lỗi một phần: API và Notification vẫn sống, người dùng chỉ thấy trạng thái chờ quá hạn. Không mất bài vì message persistent + hàng đợi durable; khi worker trở lại, các job được chấm theo thứ tự trong hàng đợi.

### PT3 – EduSubmit: dừng RabbitMQ

- **Dự đoán:** `GET /health` của hai API vẫn `200 Healthy` (health chỉ kiểm tra tiến trình, không kiểm tra RabbitMQ); `POST /api/submissions` thất bại khi publisher không kết nối được RabbitMQ. Với BT3, API đánh dấu bài `Failed` và trả `503` kèm lý do. Bật lại RabbitMQ thì hệ thống hoạt động lại, bài nộp mới chấm được; bài đã đánh Failed không tự gửi lại.
- **Kết quả thật:** Dừng `rabbitmq`: `/health` cả hai API vẫn `200 Healthy`; `docker compose ps -a` cho thấy rabbitmq `Exited`, các container .NET vẫn Up/healthy. Gửi ca 9 lúc RabbitMQ tắt: `HTTP 503` sau ~4s, body `title: Khong gui duoc job toi RabbitMQ`, `detail: Bai 24402 da duoc danh dau Failed. Loi: BrokerUnreachableException...`; `GET /api/submissions/24402` trả `{"submissionId":24402,"status":"Failed"}`. Bật lại RabbitMQ, chờ ~30s, chạy `realtime-client`: nộp bài `24407` và nhận `score=8` bình thường.
- **Giải thích:** Hai API có phụ thuộc chung là RabbitMQ nhưng `/health` chỉ là liveness (tiến trình còn sống), không phải readiness theo dependency. Khi broker tắt, `Submission.Api` không publish được job; nếu không bắt lỗi thì trả 500, với BT3 trả 503 rõ ràng và đánh dấu `Failed`. Các dịch vụ .NET tự kết nối lại khi RabbitMQ trở lại (RabbitMQ.Client auto-recovery đối với Notification/Worker; Submission.Api tạo connection mới mỗi lần publish).

### PT4 – EduSubmit: đặt `localhost` cho worker

- **Dự đoán:** Trong container, `localhost` trỏ về chính container worker, không có RabbitMQ ở đó nên worker không kết nối được; với BT3 worker thử lại vài lần theo backoff rồi thoát lỗi, Docker `restart: on-failure` tự khởi động lại; các container khác vẫn chạy bình thường.
- **Kết quả thật:** Sửa tạm `grading-worker` thành `RabbitMq__HostName: localhost`, `docker compose up -d` tạo lại worker; sau ~5s log có lỗi kết nối `localhost:5672` (`None of the specified endpoints were reachable` / `Connection refused`) kèm stack trace `RabbitMQ.Client...CreateConnectionAsync` và các dòng thử lại của BT3 (`Ket noi RabbitMQ that bai lan ...; thu lai sau ... ms.`); hết lượt thử worker thoát lỗi và được Docker khởi động lại theo `restart: on-failure` (khi chưa có retry, worker thoát ngay với mã lỗi). Sửa lại `rabbitmq` rồi `up -d`, worker Up và log `Grading.Worker dang nghe job...`. Đã kiểm tra `compose.yaml` cuối cùng dùng `RabbitMq__HostName: rabbitmq`.
- **Giải thích:** Mỗi container có network namespace riêng, `localhost` của worker là chính worker. Bài 7 chạy `dotnet run` trên máy thật nên `localhost` là máy thật có RabbitMQ; trong compose phải dùng tên service `rabbitmq` do DNS nội bộ của Docker Compose phân giải.

## 6. Bài tập nâng cao (BT3, BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt

- `Grading.Worker`: hàm `ConnectWithRetryAsync` thử kết nối RabbitMQ tối đa 5 lần; khi lỗi chờ backoff 1s, 2s, 4s, 8s cộng jitter ngẫu nhiên (0–500ms), ghi log `Ket noi RabbitMQ that bai lan ...; thu lai sau ... ms.`
- `compose.yaml`: thêm `restart: on-failure` cho `rabbitmq`, `submission-api`, `notification-api`, `grading-worker`, `analytics-worker`.
- `Submission.Api`: bọc `publisher.PublishAsync` trong try/catch; lỗi thì `store.MarkFailed(submissionId)` và trả `503` kèm `title`/`detail` rõ ràng. Kiểm chứng bằng cách dừng RabbitMQ: POST trả `503`, GET trạng thái bài trả `"status":"Failed"`.

### BT4 – Thêm Analytics.Worker vào compose

- Thêm `docker/Analytics.Worker.Dockerfile` theo khuôn `Grading.Worker.Dockerfile` (đổi project).
- Thêm service `analytics-worker` vào `compose.yaml`, `environment: RabbitMq__HostName: rabbitmq`, `depends_on: rabbitmq: condition: service_healthy`, `restart: on-failure`; không sửa `Grading.Worker`.
- Kiểm chứng: chạy `realtime-client` nộp bài `24401` → Analytics.Worker nhận `submission.received` và `submission.graded`, in `da nhan 1 bai, da cham 1 bai`; RabbitMQ có hàng đợi `edusubmit.analytics.submission-events` với 1 consumer; tab Exchanges → `edusubmit.submission.events` có binding của hàng đợi Analytics.

## 7. Ảnh minh chứng cần chụp (thư mục `anh/`)

Theo hướng dẫn, cần chụp ảnh thật có MSSV `dtc245200244` và đặt tên:

| Ảnh | Nội dung |
|---|---|
| `B1.png` | O3: 2 terminal `dotnet run` BackendWorker + WebApi và phản hồi ca 4 (200, `student: dtc245200244`) |
| `B2.png` | O8: `docker compose ps` 2 container `opsdemo-dtc245200244-...` healthy + phản hồi ca 3 `runMode: docker-compose` |
| `B3.png` | O9: phản hồi ca 6 (200, elapsedMs > 1000) + log `Thu lai lan 1`, `Thu lai lan 2` có `[dtc245200244]` |
| `B4.png` | E5: `docker compose ps` các container `edusubmit-dtc245200244-...`, cột PORTS, healthy |
| `B5.png` | E6: terminal `docker compose run --rm realtime-client` nhận điểm + tab Connections có tên kết nối mang MSSV, góc phải `rabbit@rmq-dtc245200244` |
| `B6.png` | E7: VS Code mở `requests.http` + phản hồi ca 5 `200 Graded`, `studentId: dtc245200244` |
| `PT1a.png`, `PT1b.png` | PT1: phản hồi ca 13/ca 15 và danh sách task ca 16 |
| `PT2a.png`, `PT2b.png` | PT2: terminal máy khách + tab Queues khi dừng worker; log worker sau khi bật lại |
| `PT3a.png`, `PT3b.png` | PT3: ca 9, ca 1 và bảng `docker compose ps`; bài nộp mới sau khi bật lại RabbitMQ |
| `PT4.png` | PT4: dòng sửa `localhost` trong compose + `ps -a` + log lỗi worker |
| `B7.png` | (nâng cao) minh chứng BT3/BT4: log retry/503/Failed và Analytics.Worker/binding |

> Ghi chú: mã nguồn, cấu hình, README và kết quả kiểm thử trong tài liệu này đã được chạy xác minh bằng Docker Compose.

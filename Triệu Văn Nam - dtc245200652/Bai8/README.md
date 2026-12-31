# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Triệu Văn Nam
- **MSSV:** `dtc245200652`
- **Thư mục bài làm:** `Bai8/` (có repo git riêng, mỗi bước một commit – xem mục 8)
- **Đề bài:** `Bai8_Huong-dan-lam-bai_SV.pdf` – Phần 2 (OpsDemo O1–O11), Phần 3 (EduSubmitCompose E1–E7), Phần 4 (phá thử PT1–PT4)

> **Quy ước MSSV (bắt buộc):** 4 số cuối MSSV là `0652` → `int.Parse("0652") = 652` → `IdBase = 652 × 100 = 65200`;
> mã job / bài nộp đầu tiên là **65201**, tiếp theo 65202, 65203…
> Mọi tên project Docker, hostname RabbitMQ, Idempotency-Key, `studentId` đều chứa `dtc245200652`:
> `opsdemo-dtc245200652`, `edusubmit-dtc245200652`, `rmq-dtc245200652`, `dtc245200652-bai-01`.
> Trong PDF ví dụ dùng MSSV `dtc245200123` (job 12301) – bài làm này **không** dùng số đó.
>
> **Ghi chú môi trường:** máy cài sẵn .NET SDK 11.0.101; `Bai8/global.json` ghim SDK **10.0.403** để mọi project dùng đúng .NET 10
> (`dotnet --version` trong thư mục `Bai8` trả `10.0.403`).

---

## 1. Cấu trúc thư mục

```
Bai8\
├── global.json                       ghim .NET SDK 10.0.403
├── .gitignore                        bỏ qua bin/, obj/, .vs/, *.user (KHÔNG bỏ qua .env)
├── README.md                         tệp này
├── anh\                              ảnh minh chứng thật (14 ảnh): B1.png … B6.png, PT1a/PT1b, PT2a/PT2b, PT3a/PT3b, PT4.png, PT4b.png
├── OpsDemo\                          PHẦN 2
│   ├── OpsDemo.slnx                  WebApi + BackendWorker
│   ├── .env                          MSSV=dtc245200652
│   ├── .dockerignore  .gitignore
│   ├── compose.yaml                  name: opsdemo-${MSSV}
│   ├── requests.http                 18 ca test
│   └── src\
│       ├── Shared\StudentInfo.cs     MSSV dùng chung cho 2 project
│       ├── WebApi\                   Program.cs (bản cuối O10), WebApi.csproj, appsettings.json,
│       │                             Dockerfile, Properties\launchSettings.json (cổng 5000)
│       └── BackendWorker\            Program.cs (bản cuối O6), BackendWorker.csproj, appsettings.json,
│                                     Dockerfile, Properties\launchSettings.json (cổng 5100)
└── EduSubmitCompose\                 PHẦN 3
    ├── EventDrivenNotificationSystem.slnx   5 project
    ├── .env                          MSSV=dtc245200652
    ├── .dockerignore  .gitignore
    ├── compose.yaml                  name: edusubmit-${MSSV}, rabbitmq hostname rmq-${MSSV}
    ├── requests.http                 9 ca test (@id = 65201, studentId = dtc245200652)
    ├── docker\
    │   ├── Submission.Api.Dockerfile
    │   ├── Notification.Api.Dockerfile
    │   ├── Grading.Worker.Dockerfile
    │   └── Submission.RealtimeClient.Dockerfile
    └── src\
        ├── EduSubmit.Contracts\      StudentInfo.cs (Mssv = dtc245200652), Messages.cs
        ├── Submission.Api\           Program.cs (Bài 7 + E2: /health, --health, tên máy), appsettings.json, launchSettings (5200)
        ├── Notification.Api\         Program.cs (Bài 7 + E2: /health, --health, machine), appsettings.json, launchSettings (5300)
        ├── Grading.Worker\           Program.cs (Bài 7 – Phụ lục 4: đọc RabbitMq__HostName, phát submission.graded)
        └── Submission.RealtimeClient\ Program.cs (Bài 7 – Mã nguồn 7.13)
```

Lưu ý: `EduSubmitCompose` được dựng lại từ **mã nguồn đầy đủ trong PDF Bài 7 (7.3)** theo đúng tên 5 project mà Bài 8 yêu cầu
(`EduSubmit.Contracts`, `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient`), rồi áp dụng 4 chỗ sửa của bước E2
(– cờ `--health`, `AddHealthChecks`, `MapHealthChecks("/health")`, `return 0;`, thêm `Environment.MachineName` vào trang chào).

---

## 2. Kiến trúc và luồng dữ liệu

### 2.1 OpsDemo – hai tiến trình, hai cách chạy

```
requests.http ──► WebApi :5000 ──HTTP──► BackendWorker :5100
                  /health  /health/ready        /health
                  /api/config  /api/status      /api/work  /api/tasks
                  /api/jobs                     /admin/fault (công tắc lỗi: fail | slow | lose-reply)
```

| Chạy tay (dotnet run) | Chạy bằng Docker Compose (bản cuối) |
|---|---|
| BackendWorker `http://localhost:5100`, WebApi `http://localhost:5000` | WebApi gọi Backend bằng `http://backendworker:8080` (tên service = tên máy trong mạng compose) |
| Tên máy = tên máy thật (`Environment.MachineName`) | Tên máy = mã container (12 ký tự hex) – thấy ở `/api/config`, `/api/status` |
| `RunMode = appsettings.json` | `RunMode = docker-compose` (ghi đè bằng biến môi trường, không sửa code) |

- **WebApi**: cấu hình phân lớp (`appsettings.json → appsettings.{Env}.json → env → CLI`, thêm tiền tố `DEMO_`), health check `/health` (tiến trình) và `/health/ready` (gọi được Backend), `HttpClient` tên `Backend` dùng `StandardResilienceHandler` (**AttemptTimeout 2 s, TotalRequestTimeout 15 s, Retry 3 lần, backoff lũy thừa ~1/2/4 s có jitter**), `BackendNoRetry` (2 s) cho health, `POST /api/jobs` chuyển tiếp `Idempotency-Key` nếu có. JobId bắt đầu từ `65201`.
- **BackendWorker**: `TaskStore` (lũy đẳng theo `Idempotency-Key`), `FaultSwitch` (`fail` → 503 không xử lý; `slow` → chờ `delayMs`; `lose-reply` → xử lý xong mới trả 500), `DemoWorkerService` xử lý task mỗi 5 s, dừng êm bằng `StopAsync` (ghi log `Worker dang dung (SIGTERM)...`), `ShutdownTimeout 8 s`.

### 2.2 EduSubmitCompose – 4 container thường + 1 máy khách theo profile

```
máy thật :5200 ─► submission-api ──job──► rabbitmq ◄──event── grading-worker
máy thật :5300 ─► notification-api ◄──event── rabbitmq
máy thật :15672 ─► rabbitmq (trang quản trị guest/guest, node rabbit@rmq-dtc245200652)
                 realtime-client (profile "client", chạy bằng docker compose run --rm)
```

| Thành phần | Image | Cổng ra máy thật | Vai trò |
|---|---|---|---|
| `rabbitmq` | `rabbitmq:3-management` | 5672, 15672 | Hàng đợi `edusubmit.grading.jobs` (durable), topic exchange `edusubmit.submission.events` (durable), hàng đợi `edusubmit.notifications.submission-graded` (durable). Healthcheck `rabbitmq-diagnostics -q check_port_connectivity` |
| `submission-api` | `edusubmit/submission-api:bai8` | 5200→8080 | `POST /api/submissions` → tạo mã `652xx` (Processing) → publish job (persistent) → **202 Accepted**; `GET /api/submissions/{id}` luôn Processing; `/health`; `--health` cho HEALTHCHECK |
| `notification-api` | `edusubmit/notification-api:bai8` | 5300→8080 | BackgroundService bind hàng đợi riêng vào exchange, nhận `submission.graded`, lưu `NotificationStore`, đẩy SignalR tới nhóm `submission:{id}`; hub `/hubs/submissions`; `GET /api/submissions/{id}/notifications`; `/health`; `--health` |
| `grading-worker` | `edusubmit/grading-worker:bai8` | **không có** | Nhận job, chấm (2 s giả lập: ≥80→10, ≥40→8, ≥12→6, còn lại 3), **phát sự kiện trước – ack sau**; đọc `RabbitMq__HostName` |
| `realtime-client` | `edusubmit/realtime-client:bai8` | không có | `profiles: ["client"]`; compose truyền 2 đối số `http://submission-api:8080` `http://notification-api:8080`; nộp bài qua REST, theo dõi kết quả qua SignalR (chờ tối đa 15 s) |

---

## 3. Hướng dẫn chạy nhanh (PowerShell 5.1 – không dùng `&&`)

### 3.1 OpsDemo

```powershell
cd "C:\Users\ADMIN\OneDrive\Desktop\Bai8-dtc245200652-Trieu Van Nam\Bai8\OpsDemo"

# Cách A – chạy tay 2 cửa sổ (dùng cho ảnh B1):
dotnet run --project src/BackendWorker     # cửa sổ 1 – cổng 5100
dotnet run --project src/WebApi            # cửa sổ 2 – cổng 5000

# Cách B – Docker Compose (dùng cho ảnh B2, B3, PT1, O11):
docker compose up -d --build
docker compose ps
docker compose logs -f webapi              # cửa sổ khác
# ... gửi các ca trong requests.http bằng VS Code REST Client ...
docker compose down
```

### 3.2 EduSubmitCompose

> **Quan trọng:** các image `edusubmit/...:bai8` dùng **tên chung** và cổng 5200/5300/5672/15672 cũng cố định.
> Nếu máy đang có bản EduSubmit của MSSV khác từng build, hãy chạy `docker compose --profile client build` lại **trước khi** `up -d`
> để chắc chắn image mang mã `dtc245200652` (kiểm tra nhanh: `GET http://localhost:5300/` phải thấy `"student":"dtc245200652"`).

```powershell
cd "C:\Users\ADMIN\OneDrive\Desktop\Bai8-dtc245200652-Trieu Van Nam\Bai8\EduSubmitCompose"

docker compose down                        # dọn dự án cũ nếu có
docker compose --profile client build      # build đủ 4 image (kể cả realtime-client thuộc profile client)
docker compose up -d                       # chạy rabbitmq + 3 dịch vụ (KHÔNG chạy realtime-client)
Start-Sleep -Seconds 25                    # chờ RabbitMQ healthy (~15–20 s) rồi 2 API khởi động
docker compose ps                          # 4 container Up, 3 cái (healthy); worker chỉ Up, không có PORTS

# E6 – máy khách cũng là container (chạy xong tự thoát sau ~2 s):
docker compose run --rm realtime-client

# E7 – gửi lần lượt ca 1 → 8 trong requests.http; ca 4 trả submissionId mới -> cập nhật @id rồi gửi ca 5 → 8
# (ca 9 để dành cho PT3)

# PT2, PT3, PT4: xem mục 5
docker compose down
```

Trang quản trị RabbitMQ: <http://localhost:15672> – tài khoản `guest` / mật khẩu `guest`; góc phải trên hiện `rabbit@rmq-dtc245200652`.

---

## 4. Ảnh minh chứng cần chụp (`anh\`)

Thư mục `anh\` đã có **14 ảnh chụp thật** (13 ảnh bắt buộc + ảnh thêm `PT4b.png`), chụp toàn màn hình desktop 1920×1200 (DPI-aware) trên chính máy sinh viên trong lần chạy lại kiểm chứng ngày **31/12/2026** (đồng hồ thanh tác vụ 6:09–7:00 PM, ngày 12/31/2026). Mọi ảnh đều thấy **đồng hồ thanh tác vụ + MSSV `dtc245200652`** (trong đường dẫn prompt, tiêu đề/log, JSON phản hồi hoặc tên container). Không tạo ảnh giả, không ghép ảnh. Giá trị đo trong ảnh (lần chạy lại) được đối chiếu với bảng 5.1–5.4 / 6.1–6.4 ở mục **5.5**.

| Ảnh (đặt trong `anh\`) | Bước | Nội dung bắt buộc phải thấy | Trạng thái |
|---|---|---|---|
| `B1.png` | O3 | Hai terminal `dotnet run` (BackendWorker cổng 5100, WebApi cổng 5000) + phản hồi ca 4 (`GET /api/status` → 200, `student: dtc245200652`, hai `processId`/tên máy khác nhau; ảnh: `elapsedMs: 289`, `processId: 30816`; bảng `Get-Process`: BackendWorker 30816, WebApi 33172) | ☑ đã chụp |
| `B2.png` | O8 | `docker compose ps` thấy 2 container `opsdemo-dtc245200652-webapi-1`, `opsdemo-dtc245200652-backendworker-1` (healthy) + phản hồi ca 3 (`/api/config`: `runMode: docker-compose`, `backendUrl: http://backendworker:8080`, `machine` là mã container) | ☑ đã chụp |
| `B3.png` | O9 | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` có các dòng `Thu lai lan 1`, `Thu lai lan 2` … `Ly do: HTTP 503` (ảnh: `elapsedMs: 2253`; log `Thu lai lan 1 sau 1033 ms`, `Thu lai lan 2 sau 1174 ms`, `/api/status OK sau 2253 ms`) | ☑ đã chụp |
| `B4.png` | E5 | `docker compose ps` thấy 4 container `edusubmit-dtc245200652-…`, 3 cái `(healthy)`, cột PORTS: 5200, 5300, 5672+15672, worker **không có PORTS** | ☑ đã chụp |
| `B5.png` | E6 | Terminal `docker compose run --rm realtime-client` nhận điểm (`Da nop submission 65201…`, `SignalR: submission 65201 da cham xong, score=8`) **và** trình duyệt tab **Connections** có `Grading.Worker-dtc245200652`, `Notification.Api-dtc245200652`, góc phải `rabbit@rmq-dtc245200652` | ☑ đã chụp |
| `B6.png` | E7 | VS Code: `requests.http` bên trái (đang là ca 5) + response ca 5 bên phải: `200`, `"status":"Graded"`, `"studentId":"dtc245200652"`, `"score":8` | ☑ đã chụp |
| `PT1a.png` | PT1 bước 1–3 | Phản hồi ca 13 (`201`, `jobId: 65201`, `taskNo: 2`, `replay:false`) + ca 16 (danh sách **2 task** cùng `jobId: 65201`), kèm log WebApi (`Thu lai lan 1 … HTTP 500`) nếu được | ☑ đã chụp |
| `PT1b.png` | PT1 bước 4–6 | Phản hồi ca 15 (`200`, `jobId: 65202`, `idempotencyKey: dtc245200652-bai-01`, `backend.replay: true`, `taskNo: 3`) + ca 16 (3 task: job 65201 có 2, job 65202 chỉ có 1) | ☑ đã chụp |
| `PT2a.png` | PT2 bước 1–4 | Terminal máy khách (`realtime-client --no-deps`: đã nộp 65204, hết 15 s báo `Qua thoi gian cho thong bao SubmissionGraded.`) + tab **Queues** hàng `edusubmit.grading.jobs`: **Ready 3, Consumers 0** (Unacked 0) | ☑ đã chụp |
| `PT2b.png` | PT2 bước 5 | Log `grading-worker` sau khi `start` lại: chấm lần lượt 65204 (`[11:51:29]`, `score=8`), 65205 (`[11:51:31]`, `score=6`), 65206 (`[11:51:33]`, `score=6`), đều `Da phat event submission.graded.` + tab **Queues** `edusubmit.grading.jobs`: Ready 0, Unacked 0, Consumers 1 (65205/65206 `score=6` vì `answerText` gửi thêm trong lần chạy lại ngắn < 40 ký tự – xem 5.5) | ☑ đã chụp |
| `PT3a.png` | PT3 bước 1–3 | Phản hồi ca 9 (`500`) + ca 1 (`200 Healthy`) + bảng `docker compose ps` (`rabbitmq` Exited (0), 3 dịch vụ kia vẫn Up, 2 API vẫn (healthy)); ảnh: 500 sau **4 146 ms**, `/health` **8 ms**, `rabbitmq` Exited (0) 7 seconds ago | ☑ đã chụp |
| `PT3b.png` | PT3 bước 4–5 | Bài nộp mới sau khi bật lại RabbitMQ và chờ ~30 s: `docker compose run --rm realtime-client` → `Da nop submission 65203…`, `SignalR: submission 65203 da cham xong, score=8` | ☑ đã chụp |
| `PT4.png` | PT4 bước 1–3 | VS Code: dòng `RabbitMq__HostName: localhost` trong `compose.yaml` (dòng 52) + terminal `docker compose ps -a` (`edusubmit-dtc245200652-grading-worker-1  Exited (139)`, 3 container kia vẫn Up/healthy) + log worker lọc các dòng chính (`BrokerUnreachableException…`, `host 127.0.0.1:5672`, `Connection refused`, `Program.cs:line 20`). Ảnh thêm `PT4b.png` chụp lúc đã sửa lại `rabbitmq` và worker `Up` | ☑ đã chụp |
| `PT4b.png` | PT4 bước 4 (ảnh thêm) | Sau khi sửa lại `RabbitMq__HostName: rabbitmq` + `docker compose up -d`: VS Code hiện `rabbitmq`, `docker compose ps -a` thấy `grading-worker` **Up 24 seconds**, log khởi động `[dtc245200652] Grading.Worker dang nghe job va se phat event submission.graded.` / `Nhan Ctrl+C de dung worker.`; 3 dịch vụ kia vẫn healthy | ☑ đã chụp |

> Mẹo chụp: dùng `Win + Shift + S` chọn cả màn hình để thấy đồng hồ thanh tác vụ; tên thư mục `Bai8-dtc245200652-Trieu Van Nam` hiện trong dấu nhắc PowerShell cũng là một dấu hiệu chính chủ.

---

## 5. Kết quả kiểm thử (số liệu thật đo trên máy)

### 5.1 OpsDemo – 18 ca trong `OpsDemo/requests.http` (bản cuối, chạy Docker Compose)

| Ca | Yêu cầu | Kỳ vọng | Kết quả thật |
|---|---|---|---|
| 1 | `GET :5000/health` | 200 `Healthy` | 200 `Healthy` |
| 2 | `GET :5000/health/ready` | 200 `Healthy` | 200 `Healthy` |
| 3 | `GET :5000/api/config` | 200, `runMode: docker-compose` | 200 `{"student":"dtc245200652","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"66e6b2f6a95f"}` |
| 4 | `GET :5000/api/status` | 200, `elapsedMs` nhỏ, 2 mã container khác nhau | 200, `elapsedMs: 45`, webapi `66e6b2f6a95f`, backend `0b5b2f603921` |
| 5 | `POST :5100/admin/fault` `{"mode":"fail","count":2}` | 200 | 200 `{"student":"dtc245200652","fault":{"mode":"fail","count":2,…}}` |
| 6 | `GET :5000/api/status` | 200, `elapsedMs` ~1–3 s; log có 2 dòng `Thu lai` | 200, `elapsedMs: 1584`; log: `Thu lai lan 1 sau 755 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 724 ms. Ly do: HTTP 503` |
| 7 | `POST :5100/admin/fault` `{"mode":"slow","count":1,"delayMs":3000}` | 200 | 200 |
| 8 | `GET :5000/api/status` | 200 sau ~3 s; log `TimeoutRejectedException` | 200, `elapsedMs: 3155`; log: `Thu lai lan 1 sau 1094 ms. Ly do: TimeoutRejectedException` (lần đầu bị AttemptTimeout 2 s cắt, lần 2 chờ 3 s xong) |
| 9 | `POST :5100/admin/fault` `{"mode":"fail","count":10}` | 200 | 200 |
| 10 | `GET :5000/api/status` | 503 sau ~4–8 s (đã thử 4 lần) | **503** sau `5639 ms`: `title: "Backend khong tra loi"`, `detail: "Da thu toi da 4 lan trong 5639 ms. Loi cuoi: HttpRequestException"`; log: `Thu lai lan 1 sau 840 ms…HTTP 503`, `Thu lai lan 2 sau 786 ms…HTTP 503`, `Thu lai lan 3 sau 3987 ms…HTTP 503`, `/api/status THAT BAI sau 5639 ms` |
| 11 | `DELETE :5100/admin/fault` | 204 | 204 |
| 12–16 | (PT1) `lose-reply` + `POST /api/jobs` + `/api/tasks` | – | Xem mục 6.1 |
| 17 | `POST :5000/api/jobs` JSON hỏng | 400 | 400 |
| 18 | `POST :5000/api/jobs` `{"title":"Nop bai binh thuong"}` (trên stack mới khởi động) | 201, `jobId: 65201` | 201, `jobId: 65201`, `taskNo: 1`, `replay: false`; khoảng 6 s sau `GET :5100/api/tasks` thấy `done: true` |

Ghi chú: `curl.exe` trong PowerShell 5.1 dễ làm mất dấu ngoặc kép của JSON (ca 18 từng trả 400 vì lý do này) – nên gửi bằng VS Code REST Client (`requests.http`) hoặc `Invoke-WebRequest -Body`.

### 5.2 OpsDemo – O11: dừng êm, giết ngay và quan sát

| Mã | Thao tác | Kết quả thật |
|---|---|---|
| O11-1 | `docker compose stop backendworker` → `docker compose logs backendworker` | Log có `Application is shutting down...` và `[dtc245200652] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 3 task. Tam biet!` (đã xử lý xong 3 task trước đó nên `not 0`) |
| O11-2 | `docker compose kill backendworker` → `docker compose ps -a` | `opsdemo-dtc245200652-backendworker-1` → **`Exited (137) Less than a second ago`**; webapi vẫn `Up (healthy)` |
| O11-3 | `docker compose start backendworker` rồi `docker stats --no-stream` | `webapi` **32.66 MiB**, `backendworker` **24.59 MiB** RAM (vài chục MiB) |
| O11-4 | `docker images` | `opsdemo-dtc245200652-webapi` **343 MB**, `opsdemo-dtc245200652-backendworker` **342 MB** (so với `mcr.microsoft.com/dotnet/sdk:10.0` 1.3 GB; `aspnet:10.0` 342 MB; `runtime:10.0` 301 MB) |

### 5.3 EduSubmitCompose – build, E5, E6

- Build: `docker compose --profile client build` → 4 image: `edusubmit/submission-api:bai8` (342 MB), `edusubmit/notification-api:bai8` (342 MB), `edusubmit/grading-worker:bai8` (302 MB), `edusubmit/realtime-client:bai8` (303 MB).
- `docker compose up -d` → sau ~25 s `docker compose ps`:

```
edusubmit-dtc245200652-grading-worker-1     Up 25 seconds                                   (không có PORTS)
edusubmit-dtc245200652-notification-api-1   Up 26 seconds (healthy)   0.0.0.0:5300->8080/tcp
edusubmit-dtc245200652-rabbitmq-1           Up 44 seconds (healthy)   0.0.0.0:5672->5672/tcp, 0.0.0.0:15672->15672/tcp
edusubmit-dtc245200652-submission-api-1     Up 25 seconds (healthy)   0.0.0.0:5200->8080/tcp
```

- Trang quản trị RabbitMQ (kiểm tra bằng API `http://localhost:15672/api/...`, tài khoản guest):
  - node: **`rabbit@rmq-dtc245200652`**
  - connections: **`Notification.Api-dtc245200652`**, **`Grading.Worker-dtc245200652`** (state `running`)
  - queues: `edusubmit.grading.jobs` (consumers 1), `edusubmit.notifications.submission-graded` (consumers 1)
- E6 – `docker compose run --rm realtime-client`:

```
[dtc245200652] Da ket noi SignalR: http://notification-api:8080/hubs/submissions
[dtc245200652] [09:47:05] Da nop submission 65201, status=Processing
[dtc245200652] Dang theo doi submission:65201, cho toi da 15 giay...
[dtc245200652] [09:47:07] SignalR: submission 65201 da cham xong, score=8
```

(`answerText` dài 71 ký tự ≥ 40 → `score = 8`; nhận điểm sau ~2 s, đúng 2 giây giả lập chấm của worker.)

### 5.4 EduSubmitCompose – 9 ca trong `EduSubmitCompose/requests.http`

| Ca | Yêu cầu | Kỳ vọng | Kết quả thật |
|---|---|---|---|
| 1 | `GET :5200/health` | 200 `Healthy` | 200 `Healthy` |
| 2 | `GET :5300/health` | 200 `Healthy` | 200 `Healthy` |
| 3 | `GET :5300/` | 200, MSSV + `machine` là mã container | 200 `{"service":"Notification.Api","student":"dtc245200652","machine":"288592ed5305","status":"running"}` (mã container đổi sau mỗi lần build lại: lần khác `4dd4ceddbdda`) |
| 4 | `POST :5200/api/submissions` `studentId: dtc245200652` | 202 `Processing` | 202 `{"submissionId":65203,"status":"Processing","statusUrl":"/api/submissions/65203"}` (số thực tế tuỳ lần chạy; trên stack mới là 65201) |
| 5 | `GET :5300/api/submissions/65203/notifications` (sau ~2 s) | 200, `Graded` + score | 200 `{"submissionId":65203,"studentId":"dtc245200652","score":8,"status":"Graded","gradedAt":"2026-12-31T09:40:30.0035871+00:00"}` |
| 6 | `GET :5200/api/submissions/65203` | 200 `Processing` | 200 `{"submissionId":65203,"status":"Processing"}` – kết quả chấm không quay về Submission.Api (đúng thiết kế Bài 7) |
| 7 | `GET :5200/api/submissions/99999` | 404 | 404 |
| 8 | `POST :5200/api/submissions` JSON hỏng | 400 | 400 |
| 9 | `POST :5200/api/submissions` sau `docker compose stop rabbitmq` (PT3) | tự dự đoán trước | **500** sau 4142 ms – xem 6.3 |

### 5.5 Ghi chú lần chạy lại kiểm chứng (nguồn của 14 ảnh trong `anh\`)

Toàn bộ ảnh trong `anh\` được chụp thật trong một lần chạy lại kiểm chứng từ đầu đến cuối trên máy sinh viên (chiều 31/12/2026, đồng hồ thanh tác vụ 6:09–7:00 PM): dựng lại OpsDemo (B1–B3, PT1), build lại 4 image EduSubmit rồi chạy lại B4, B5, B6, PT2, PT3, PT4 và PT4b. Các bảng 5.1–5.4 và 6.1–6.4 ghi số liệu **lần chạy đầu**; do lần chạy lại có PID / mã container / thời điểm khác nên một vài con số trong ảnh chênh lệch nhỏ (không đổi kết luận):

| Ảnh | Giá trị trong ảnh (lần chạy lại) | Ghi chú so với bảng |
|---|---|---|
| B1 | `/api/status`: `elapsedMs: 289`, `processId: 30816`; `Get-Process`: BackendWorker 30816, WebApi 33172 | PID và elapsed khác lần đầu |
| B2 | `/api/config`: `machine: 98501214ad7d`, `runMode: docker-compose`, `backendUrl: http://backendworker:8080`; `/api/status`: `machine` webapi `98501214ad7d`, container backend khác | đúng kiểu dữ liệu |
| B3 | ca 6: `elapsedMs: 2253`; log `Thu lai lan 1 sau 1033 ms` / `Thu lai lan 2 sau 1174 ms` (HTTP 503); `/api/status OK sau 2253 ms` | lần đầu 1584 ms |
| B4 | `/` của Notification.Api: `machine: d88ea91afc75`; 4 container Up, 3 healthy | mã container mới sau khi build lại |
| B5 | realtime-client nộp **65201**, `SignalR: submission 65201 da cham xong, score=8`; RabbitMQ Connections có `Notification.Api-dtc245200652`, `Grading.Worker-dtc245200652`, node `rabbit@rmq-dtc245200652` | đúng |
| B6 | VS Code REST Client: response ca 5 cho `submissionId: 65202`, `studentId: dtc245200652`, `score: 8`, `status: Graded` | `@id` tạm đổi 65202 khi gửi rồi trả lại 65201 |
| PT1a | job **65201** (`taskNo: 2`, `replay: false`, ~1332 ms); log `Thu lai lan 1 sau 1062 ms`, `Backend 201 sau 1276 ms`; tổng 2 task cùng `jobId: 65201` | thời gian khác nhẹ |
| PT1b | job **65202** (`taskNo: 3`, `replay: true`, ~1073 ms); log `Backend 200 sau 1053 ms`; tổng 3 task (65201 ×2, 65202 ×1) | thời gian khác nhẹ |
| PT2a | realtime-client nộp **65204**, báo `Qua thoi gian cho thong bao SubmissionGraded.`; Queues: `edusubmit.grading.jobs` **Ready 3, Unacked 0, Consumers 0** | đúng |
| PT2b | log: `[11:51:29]` 65204 **score=8**, `[11:51:31]` 65205 **score=6**, `[11:51:33]` 65206 **score=6** (đều `Da phat event submission.graded.`, giờ UTC trong log); Queues Ready 0, Unacked 0, Consumers 1 | 65205/65206 chỉ đạt score 6 vì `answerText` gửi thêm trong lần chạy lại ngắn (< 40 ký tự; bộ chấm: ≥ 12 → 6). Vẫn đủ 3 tin được chấm, không mất tin |
| PT3a | ca 9: **500** sau **4 146 ms**; ca 1: **200 `Healthy`** (8 ms); `ps -a`: `grading-worker` Up, `notification-api` Up (healthy), `rabbitmq` Exited (0), `submission-api` Up (healthy) | đúng |
| PT3b | sau khi `start rabbitmq` (Up 32 s, healthy): realtime-client nộp **65203**, `[11:56:24] SignalR: submission 65203 da cham xong, score=8` | đúng |
| PT4 | VS Code `compose.yaml` dòng 52 `RabbitMq__HostName: localhost`; `ps -a`: `grading-worker` **Exited (139)**; log lọc: `BrokerUnreachableException…`, `host 127.0.0.1:5672`, `Connection refused`, `Program.cs:line 20` | đúng |
| PT4b | sau khi sửa lại `rabbitmq` + `up -d`: `grading-worker` **Up 24 seconds**, log `[dtc245200652] Grading.Worker dang nghe job va se phat event submission.graded.` / `Nhan Ctrl+C de dung worker.`; 3 dịch vụ kia healthy | ảnh thêm (không bắt buộc) |

Ghi chú kỹ thuật khi chụp: ảnh chụp toàn màn hình bằng `CopyFromScreen` (DPI-aware, 1920×1200) sau khi bật thanh tác vụ; terminal là Windows Terminal thật chạy lệnh thật (`docker compose ...`, `Invoke-WebRequest ...`); trang RabbitMQ là Chrome thật trỏ `http://localhost:15672` (đăng nhập `guest`); VS Code (B6, PT4, PT4b) là cửa sổ VS Code thật, B6 dùng extension REST Client để gửi ca 5. Sau khi chụp PT4 đã sửa lại `compose.yaml` thành `RabbitMq__HostName: rabbitmq`, chạy lại `docker compose up -d` và xác nhận worker `Up` (ảnh PT4b), sau đó `docker compose down`; `requests.http` trở lại `@id = 65201`; repo giữ đúng trạng thái đã commit.

---

## 6. Phần 4 – Phá thử PT1–PT4

Quy trình mỗi ca: (1) ghi **Dự đoán** vào README trước khi chạy → (2) thao tác → (3) chụp ảnh → (4) ghi **Kết quả thật** và **Giải thích**.
Các đoạn “Dự đoán” dưới đây được ghi vào README **trước** khi chạy PT1–PT4 (file README này được tạo trước khi bấm ca 12).

### 6.1 PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi” (lose-reply)

**Dự đoán (ghi trước khi chạy):**

- **PT1a – ca 13, POST không có `Idempotency-Key`:** Backend xử lý xong task (tạo task, đánh dấu chưa hoàn thành) rồi cố tình trả HTTP 500. `StandardResilienceHandler` mặc định thử lại **mọi** phương thức, kể cả POST → WebApi gửi lại POST lần 2; Backend hết lượt lỗi nên tạo **task thứ 2** cùng `jobId` và trả 201. Client nhận **201** (tưởng thành công) nhưng Backend có **2 task** cho cùng một job → trùng lặp.
- **PT1b – ca 15, POST có `Idempotency-Key: dtc245200652-bai-01`:** Lần đầu Backend xử lý, lưu task theo khóa, rồi trả 500 → WebApi thử lại. Lần 2 Backend thấy khóa đã có → trả lại kết quả cũ với `replay: true`, HTTP 200, **không tạo task mới**. Kết quả: chỉ **1 task** cho job; client nhận 200 `replay: true`.

**Kết quả thật:**

| Bước | Thao tác | Kết quả đo được |
|---|---|---|
| 1 | Ca 12 – `POST :5100/admin/fault` `{"mode":"lose-reply","count":1}` | 200 |
| 2 | Ca 13 – `POST :5000/api/jobs` `{"title":"Nop bai khong co khoa"}` (không key) | **201** sau `elapsedMs: 841`: `{"student":"dtc245200652","jobId":65201,"idempotencyKey":"","elapsedMs":841,"backend":{"taskNo":2,"jobId":65201,"title":"Nop bai khong co khoa","backend":"33620d0e70dd","replay":false}}` |
| 3 | Ca 16 – `GET :5100/api/tasks` | `count: 2`: task #1 và #2 **đều `jobId: 65201`**, cùng title (lúc mới tạo `done:false`, ~5 s sau `done:true` do worker xử lý) |
| 4 | Ca 14 – bật lại `lose-reply` 1 lần | 200 |
| 5 | Ca 15 – `POST :5000/api/jobs` có `Idempotency-Key: dtc245200652-bai-01` | **200** sau `elapsedMs: 711`: `{"student":"dtc245200652","jobId":65202,"idempotencyKey":"dtc245200652-bai-01","elapsedMs":711,"backend":{"taskNo":3,"jobId":65202,"title":"Nop bai co khoa","backend":"33620d0e70dd","replay":true}}` |
| 6 | Ca 16 – `GET :5100/api/tasks` | `count: 3`: job 65201 có **2 task** (#1, #2), job 65202 chỉ có **1 task** (#3, `done:false` → sau đó `done:true`) |

Log tương ứng:

```
# WebApi
[dtc245200652] Thu lai lan 1 sau 726 ms. Ly do: HTTP 500
[dtc245200652] POST /api/jobs job=65201 key=(khong co) -> Backend 201 sau 840 ms
[dtc245200652] Thu lai lan 1 sau 703 ms. Ly do: HTTP 500
[dtc245200652] POST /api/jobs job=65202 key=dtc245200652-bai-01 -> Backend 200 sau 711 ms

# BackendWorker
[dtc245200652] BAT loi gia lap: lose-reply x 1 lan (delay 3000 ms)
[dtc245200652] Nhan POST /api/tasks job=65201 key=(khong co) -> task #1
[dtc245200652] Da xu ly task #1 nhung GIA LAP MAT PHAN HOI (tra 500)
[dtc245200652] Nhan POST /api/tasks job=65201 key=(khong co) -> task #2
[dtc245200652] BAT loi gia lap: lose-reply x 1 lan (delay 3000 ms)
[dtc245200652] Nhan POST /api/tasks job=65202 key=dtc245200652-bai-01 -> task #3
[dtc245200652] Da xu ly task #3 nhung GIA LAP MAT PHAN HOI (tra 500)
[dtc245200652] Nhan POST /api/tasks job=65202 key=dtc245200652-bai-01 -> task #3 (TRUNG KHOA - tra lai ket qua cu)
```

**Giải thích:**

- **Dạng lỗi:** *send-omission* (bỏ sót khi gửi) – việc đã làm xong nhưng phản hồi bị mất; nhìn từ WebApi giống hệt một lỗi 500 bình thường nên không thể phân biệt nếu không có khóa.
- **WebApi đã làm gì khi nhận lỗi:** `StandardResilienceHandler` thấy HTTP 500 là lỗi tạm thời → thử lại (retry) sau ~0,7 s. Mặc định nó retry **cả POST** (không phân biệt phương thức), nên một request “không an toàn khi lặp lại” bị gửi 2 lần.
- **Số task mỗi job:** PT1a – job `65201` có **2 task** (#1, #2) → trùng 1 job thành 2 việc. PT1b – job `65202` chỉ có **1 task** (#3) dù cũng bị retry.
- **Vai trò `Idempotency-Key`:** là mã do client sinh, đại diện cho *một ý định* (một lần nộp). Backend lưu `TaskStore._byKey[key]`; khi gặp lại cùng khóa thì trả lại đúng kết quả cũ kèm `replay: true` (HTTP 200) và **không tạo task mới**.
- **Lũy đẳng (idempotent):** phép toán mà làm 1 lần hay nhiều lần đều cho cùng kết quả. Retry POST chỉ an toàn khi thao tác phía sau lũy đẳng – ở đây có được nhờ `Idempotency-Key`. (Cách khác: chỉ retry GET/DELETE/HEAD… hoặc dùng `idempotency key` tự sinh ở WebApi.)
- **So với dự đoán:** đúng hoàn toàn (201 + 2 task khi không khóa; 200 `replay:true` + 1 task khi có khóa).

### 6.2 PT2 – EduSubmit: dừng Grading.Worker

**Dự đoán (ghi trước khi chạy):** Khi `grading-worker` dừng, `Submission.Api` vẫn nhận bài và publish tin nhắn vào RabbitMQ; hàng đợi `edusubmit.grading.jobs` tăng (1 tin của máy khách + 2 tin gửi thêm = **3 tin chờ**). `realtime-client` chạy riêng vẫn kết nối SignalR và nộp bài được nhưng không nhận được điểm (chờ 15 s rồi báo quá thời gian). Khi bật lại worker, worker tiêu thụ 3 tin còn tồn và chấm lần lượt; không mất tin nào.

**Kết quả thật:**

| Bước | Thao tác | Kết quả đo được |
|---|---|---|
| 1 | `docker compose stop grading-worker` | Container `…-grading-worker-1` Stopping → Stopped |
| 2 | `docker compose run --rm --no-deps realtime-client` | `Da ket noi SignalR: http://notification-api:8080/hubs/submissions`; `[09:40:56] Da nop submission 65204, status=Processing`; `Dang theo doi submission:65204, cho toi da 15 giay...`; sau 15 s: **`Qua thoi gian cho thong bao SubmissionGraded.`** và thoát (không nhận điểm) |
| 3 | Gửi ca 4 thêm 2 lần | 202 `{"submissionId":65205,"status":"Processing",…}` và 202 `{"submissionId":65206,"status":"Processing",…}` |
| 4 | RabbitMQ → tab Queues (sau ~5–10 s) | `edusubmit.grading.jobs`: **Ready 3, Unacked 0, Consumers 0**; `edusubmit.notifications.submission-graded`: Ready 0, **Consumers 1** (`Notification.Api` vẫn sống, chỉ worker chết) |
| 5 | `docker compose start grading-worker`, chờ ~10 s, xem log | Worker chạy lại, chấm lần lượt: `[09:41:41] Da cham submission 65204: score=8. Da phat event submission.graded.` → `[09:41:43] … 65205: score=8` → `[09:41:45] … 65206: score=8` (cách nhau 2 s). Hàng đợi về **Ready 0, Consumers 1**; `GET :5300/api/submissions/65204|65205|65206/notifications` đều trả 200 `Graded, score: 8` |

**Giải thích:**

- **Thành phần còn chạy:** `rabbitmq`, `submission-api`, `notification-api` (và máy khách trong lúc chờ). Chỉ `grading-worker` dừng.
- **Người dùng thấy gì:** `POST /api/submissions` vẫn trả **202 Processing** ngay (Submission.Api không biết worker chết – nó chỉ biết hàng đợi). `realtime-client` nộp bài thành công, chờ đủ 15 s rồi báo hết giờ; sau đó 2 bài gửi thêm cũng chỉ nhận 202.
- **Bài nộp có mất không?** Không. Hàng đợi `edusubmit.grading.jobs` khai báo `durable: true`, tin nhắn đặt `Persistent = true`, nên 3 job nằm an toàn trong RabbitMQ (Ready 3) chờ consumer.
- **Thứ tự chấm:** đúng thứ tự vào hàng đợi (FIFO): 65204 (09:41:41) → 65205 (09:41:43) → 65206 (09:41:45); consumer đặt `prefetch`/`ConsumerDispatchConcurrency` mặc định = 1 nên xử lý tuần tự, mỗi bài 2 s.
- **“Lỗi một phần” (partial failure):** một thành phần chết nhưng toàn hệ thống không sập; phần còn lại vẫn phục vụ (API nhận bài, Notification.Api nhận sự kiện và lưu `NotificationStore` – nhờ vậy `GET …/notifications` vẫn có kết quả dù lúc chấm không có máy khách SignalR nào đang theo dõi). Khi worker trở lại, tồn đọng được xử lý nốt.
- **So với dự đoán:** đúng (3 tin chờ, máy khách hết giờ, worker chấm nốt 65204–65206, không mất tin).

### 6.3 PT3 – EduSubmit: dừng RabbitMQ

**Dự đoán (ghi trước khi chạy):** `POST /api/submissions` lỗi (không kết nối được RabbitMQ) → trả 5xx; `GET /health` của API vẫn 200 vì health check chỉ kiểm tra tiến trình, không kiểm tra RabbitMQ (điểm mù quan sát). Container API vẫn `Up`, RabbitMQ `Exited`. Khi bật lại RabbitMQ và chờ healthy, nộp bài mới lại hoạt động bình thường; các bài gửi trong lúc RabbitMQ chết không được xếp hàng (mất).

**Kết quả thật:**

| Bước | Thao tác | Kết quả đo được |
|---|---|---|
| 1 | `docker compose stop rabbitmq` | `…-rabbitmq-1` Stopping → Stopped |
| 2a | Ca 9 – `POST :5200/api/submissions` `{"assignmentId":1,"studentId":"dtc245200652","answerText":"Nop luc RabbitMQ tat"}` | **500** sau **4142 ms**, body rỗng. Log `submission-api`: `fail: Microsoft.AspNetCore.Server.Kestrel[13] … An unhandled exception was thrown by the application.` → `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` (inner: `SocketException … Name or service not known` / không kết nối được) |
| 2b | Ca 1 – `GET :5200/health` | **200 `Healthy`** (53 ms) |
| 3 | `docker compose ps -a` | `…-rabbitmq-1` **Exited (0) 7 seconds ago**; `…-submission-api-1` Up (healthy); `…-notification-api-1` Up (healthy); `…-grading-worker-1` Up (không healthcheck) |
| (Thêm) | Ca 6 với mã bài ở bước 2: `GET :5200/api/submissions/65202` | **200 `{"submissionId":65202,"status":"Processing"}`** – `SubmissionStore` đã tăng bộ đếm và lưu “Processing” *trước* khi publish lỗi, nên bài này “mồ côi”: không có job trong hàng đợi, mãi mãi Processing |
| 4 | `docker compose start rabbitmq`, chờ 30 s | `…-rabbitmq-1` **Up 30 seconds (healthy)**; 3 dịch vụ kia vẫn Up. Kết nối của worker & Notification.Api tự phục hồi (RabbitMQ.Client bật automatic recovery mặc định) → `Grading.Worker-dtc245200652`, `Notification.Api-dtc245200652` trở lại `running` |
| 5 | `docker compose run --rm realtime-client` | `[09:48:08] Da nop submission 65203, status=Processing`; theo dõi `submission:65203`; `[09:48:10] SignalR: submission 65203 da cham xong, score=8` → hệ thống hoạt động bình thường trở lại |

**Giải thích:**

- **Phụ thuộc chung:** cả `Submission.Api`, `Notification.Api`, `Grading.Worker` đều cần RabbitMQ; RabbitMQ chết là “nút cổ chai” chung. Submission.Api mở connection mới mỗi lần publish nên lỗi ngay lập tức khi RabbitMQ tắt.
- **`/health` hỏi gì và không hỏi gì:** `app.MapHealthChecks("/health")` mặc định chỉ trả `Healthy` nếu **tiến trình web còn sống** (không kiểm tra RabbitMQ). Vì vậy ca 1 vẫn 200 `Healthy`, `docker compose ps` vẫn báo submission-api/notification-api `(healthy)` dù RabbitMQ đã `Exited` → **điểm mù quan sát**. Muốn thấy sự thật phải có readiness check gọi thử kết nối RabbitMQ (như `/health/ready` của OpsDemo) hoặc theo dõi trạng thái container/hàng đợi.
- **Các dịch vụ có tự kết nối lại không?** Có – một cách “ngầm”: `RabbitMQ.Client` 7.x mặc định `AutomaticRecoveryEnabled = true`, `TopologyRecoveryEnabled = true`; sau khi RabbitMQ healthy trở lại, connection + channel + consumer của `Grading.Worker` và `Notification.Api` tự khôi phục (đã kiểm chứng qua `/api/connections`: cả 2 connection `running` trở lại và bài 65203 được chấm bình thường). Submission.Api không giữ connection nên không cần cơ chế này.
- **Bài nộp lúc RabbitMQ tắt ra sao:** nhận **500** ngay (sau ~4,1 s), không được xếp hàng → **mất** (nếu không có retry/outbox ở client). Tệ hơn, Submission.Api đã kịp tạo bản ghi `Processing` (mã 65202) trước khi publish lỗi → trạng thái “Processing” ảo, không bao giờ có kết quả.
- **So với dự đoán:** đúng về 500, /health 200, ps, bài gửi lúc tắt bị mất. Bổ sung ngoài dự đoán: (1) worker/Notification.Api **tự kết nối lại** nhờ automatic recovery của thư viện; (2) bản ghi 65202 vẫn được tạo trong `SubmissionStore` nên ca 6 trả 200 Processing dù job không hề vào hàng đợi; (3) log lỗi là `BrokerUnreachableException` (do DNS `rabbitmq` không phân giải được khi container RabbitMQ dừng).

### 6.4 PT4 – EduSubmit: đặt `localhost` cho worker

**Dự đoán (ghi trước khi chạy):** Trong container, `localhost` là chính container worker nên `grading-worker` không kết nối được RabbitMQ → kết nối bị từ chối, worker thoát (container `Exited`; không tự chạy lại vì service không có `restart`). API và RabbitMQ vẫn chạy; các bài mới được xếp hàng chờ nhưng không ai chấm. Sửa lại `RabbitMq__HostName: rabbitmq` và `up -d` thì worker chạy lại, chấm nốt các bài đang chờ.

**Kết quả thật:**

| Bước | Thao tác | Kết quả đo được |
|---|---|---|
| 1 | Sửa `compose.yaml`, khối `grading-worker`: `RabbitMq__HostName: rabbitmq` → `RabbitMq__HostName: localhost`, lưu | – |
| 2 | `docker compose up -d` | `submission-api-1 Running`, `notification-api-1 Running`, `rabbitmq-1 Waiting → Healthy`, **`grading-worker-1 Recreate → Recreated → Starting → Started`** (chỉ worker bị tạo lại) |
| 3 | Chờ ~6 s → `docker compose ps -a` + `docker compose logs grading-worker` | `…-grading-worker-1` **`Exited (139) 5 seconds ago`**; `rabbitmq`, `submission-api`, `notification-api` vẫn `Up (healthy)`. Log: `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` → inner `Connection failed, host 127.0.0.1:5672` → `RabbitMQ.Client.Exceptions.ConnectFailureException` → `System.Net.Sockets.SocketException (111): Connection refused`, ném tại `Program.<Main>$(String[] args) in /src/Grading.Worker/Program.cs:line 20` |
| 4 | Sửa lại `RabbitMq__HostName: rabbitmq`, lưu, `docker compose up -d`, chờ 8 s | `grading-worker-1` được tạo lại: **`Up 8 seconds`**; log: `[dtc245200652] Grading.Worker dang nghe job va se phat event submission.graded.`; 3 cái còn lại `Up (healthy)`; RabbitMQ API connections: `Grading.Worker-dtc245200652`, `Notification.Api-dtc245200652` đều `running`. Sau đó `docker compose down` |

**Giải thích:**

- **`localhost` trong container là gì:** là địa chỉ loopback **của chính container** (127.0.0.1), hoàn toàn tách biệt với máy thật và với các container khác. Container `grading-worker` không chạy RabbitMQ nên không có gì lắng nghe ở `127.0.0.1:5672` → `Connection refused` → ngoại lệ không được bắt trong `Program.cs` (top-level) → tiến trình thoát với mã `139` (nhận SIGSEGV/abort khi runtime xử lý unhandled exception). Compose không có `restart:` nên Docker không tự bật lại.
- **Vì sao Bài 7 dùng `localhost` vẫn chạy:** Bài 7 chạy `dotnet run` trực tiếp trên máy thật, RabbitMQ chạy bằng `docker run -p 5672:5672 …` nên `localhost:5672` trỏ đúng vào cổng đã publish ra máy thật.
- **Tên service:** trong mạng nội bộ của compose, Docker DNS phân giải tên service **`rabbitmq`** thành IP container RabbitMQ. Vì vậy biến môi trường phải là `RabbitMq__HostName: rabbitmq` (dấu `__` = dấu `:` của khóa cấu hình `RabbitMq:HostName`; đúng hoa/thường vì Linux phân biệt chữ hoa – chữ thường).
- **Hậu quả nếu để nguyên `localhost`:** API vẫn 202, hàng đợi `edusubmit.grading.jobs` đầy dần (Ready tăng), không ai chấm, không có điểm – “lỗi một phần” nhưng âm thầm vì worker đã chết hẳn.
- **So với dự đoán:** đúng. Đã **sửa lại `rabbitmq`** ngay sau khi chụp PT4 (đã kiểm tra lại: khối `grading-worker` trong `compose.yaml` hiện là `RabbitMq__HostName: rabbitmq`) và xác nhận worker `Up`, nhận kết nối trở lại.

---

## 7. Bảng kiểm từng bước (O1–O11, E1–E7)

| Bước | Nội dung | Kiểm tra | Kết quả |
|---|---|---|---|
| O1 | Tạo solution, 2 project, `Shared/StudentInfo.cs` | `dotnet build` | 0 Warning, 0 Error |
| O3 | WebApi gọi Backend | ca 4 | 200 (B1) |
| O4 | Cấu hình phân lớp | `GET /api/config` | `runMode` đổi đúng theo nguồn ghi đè |
| O5 | Health check | ca 1, ca 2 | 200 `Healthy` |
| O6 | Backend đầy đủ (task store, fault switch, worker nền, dừng êm) | ca 4, ca 18, O11 | OK |
| O7 | Dockerfile 2 giai đoạn | `docker compose build` | image ~342–343 MB |
| O8 | `compose.yaml` | ca 3, B2 | `runMode: docker-compose`, `http://backendworker:8080` |
| O9 | Timeout + retry | ca 5–11, B3 | 1584 ms / 3155 ms / 503 sau 5639 ms |
| O10 | `POST /api/jobs`, `Idempotency-Key`, 18 ca | ca 13, 15, 17, 18 | 201 / 200 replay / 400 / 201 jobId 65201 |
| O11 | Stop / kill / stats / images | `Exited (137)`, 32.66 MiB & 24.59 MiB, 343 MB & 342 MB | OK |
| E1 | Chép code Bài 7 (5 project, MSSV 652) | `dotnet build` | 0 Warning, 0 Error |
| E2 | `/health`, `--health`, tên máy | ca 1–3 (EduSubmit) | 200 `Healthy`; `student` 652, `machine` mã container |
| E3 | 4 Dockerfile (aspnet cho API, runtime cho worker/client) | `docker compose --profile client build` | 4 image Built |
| E4 | `compose.yaml` EduSubmit | `docker compose config` / `ps` | 4 container, 3 healthy, worker không ports, node `rabbit@rmq-dtc245200652` |
| E5 | Build & chạy (B4) | `docker compose ps` | 4 Up, 3 (healthy), cổng 5200/5300/5672/15672 |
| E6 | `docker compose run --rm realtime-client` (B5) | terminal | nộp 65201 → nhận điểm 8 sau 2 s |
| E7 | `requests.http` 9 ca (B6) | ca 1–8 (+9 ở PT3) | 200/200/200/202/200/200/404/400 |
| Ảnh | 14 ảnh thật trong `anh\` (B1–B6, PT1a/PT1b, PT2a/PT2b, PT3a/PT3b, PT4, PT4b) | checklist mục 4 | ☑ đủ, chụp thật ngày 31/12/2026 |

---

## 8. Commit Git (≥ 8 commit)

| # | Commit | Nội dung |
|---|---|---|
| 1 | `567762b` Bai8 - O1 | tạo solution OpsDemo, MSSV dùng chung |
| 2 | `6aff4dc` Bai8 - O3 | WebApi gọi Backend (B1) |
| 3 | `6127dad` Bai8 - O4 | cấu hình phân lớp |
| 4 | `eff2c90` Bai8 - O5 | health check |
| 5 | `ef96869` Bai8 - O6 | Backend đầy đủ, công tắc lỗi |
| 6 | `a86a0ad` Bai8 - O7 | Dockerfile hai giai đoạn |
| 7 | `98656db` Bai8 - O8 | compose.yaml, chạy 2 container (B2) |
| 8 | `c877c78` Bai8 - O9 | timeout + retry (B3) |
| 9 | `ef2dc72` Bai8 - O10 | POST /api/jobs, Idempotency-Key, requests.http 18 ca |
| 10 | `f043e44` Bai8 - O11 | dừng êm, giết ngay, quan sát (sửa chú thích ca 18 = 65201) |
| 11 | `18daed6` Bai8 - E1+E2 | chép code Bài 7, thêm /health cho 2 API |
| 12 | `39e7239` Bai8 - E3+E4 | 4 Dockerfile + compose.yaml EduSubmit |
| 13 | `d7c365b` Bai8 - E5+E6+E7 | chạy EduSubmit bằng compose (B4), máy khách container (B5), requests.http 9 ca (B6) |
| 14 | `901b946` Bai8 - E4 | đưa `.env` EduSubmit (MSSV=dtc245200652) vào git |
| 15 | `8c9153d` Bai8 - O8 | đưa `.env` OpsDemo (MSSV=dtc245200652) vào git |
| 16 | `d891441` Bai8 - PT + README | kết quả phá thử PT1–PT4, bảng kiểm, checklist ảnh |
| 17 | (commit này) Bai8 - Ảnh minh chứng + hoàn thiện README | thêm 14 ảnh thật trong `anh\`, đánh dấu ☑ checklist mục 4, ghi chú lần chạy lại kiểm chứng (5.5) |

File `.env` (chứa MSSV) **được đưa lên git** theo đúng Phụ lục 2; `bin/`, `obj/` không đưa lên (đã có `.gitignore`).

---

## 9. Ghi chú & xử lý sự cố

- **MSSV:** mọi phản hồi JSON đều có `"student":"dtc245200652"`, mọi log có tiền tố `[dtc245200652]`, tên container có `dtc245200652`, RabbitMQ node `rabbit@rmq-dtc245200652`, Idempotency-Key mẫu `dtc245200652-bai-01`.
- **`curl.exe` + PowerShell 5.1:** JSON truyền qua dòng lệnh dễ bị mất dấu ngoặc kép → dùng file body (`--data-binary "@body.json"`), `Invoke-WebRequest -Body` hoặc REST Client trong VS Code.
- **`docker compose up --build` trong PowerShell 5.1:** không đặt `$ErrorActionPreference = 'Stop'` vì Docker ghi tiến trình build ra stderr; không dùng `&&`.
- **Nhiều bản EduSubmit khác MSSV trên cùng máy:** image `edusubmit/...:bai8` và các cổng 5200/5300/5672/15672 là dùng chung. Nếu một bản khác vừa build/chiếm cổng, container của mình có thể bị tạo lại với image sai MSSV hoặc không lên được. Cách xử lý: `docker compose down`, kiểm tra `docker ps` không còn container lạ giữ cổng, rồi `docker compose --profile client build` + `docker compose up -d`; kiểm tra `GET http://localhost:5300/` phải trả `dtc245200652`.
- **Cổng 5672/15672 bị chiếm** (`Bind for 0.0.0.0:5672 failed`): còn container RabbitMQ khác đang chạy – tìm bằng `docker ps` và `docker stop <container>` (hoặc `docker rm -f edusubmit-rabbitmq` của Bài 7).
- **Sau PT4:** `compose.yaml` đã được sửa lại `RabbitMq__HostName: rabbitmq`. Kiểm tra nhanh: `Select-String -Path EduSubmitCompose\compose.yaml -Pattern "RabbitMq__HostName"` cho kết quả worker dùng `rabbitmq`.
- **Ảnh:** `anh\` đã có đủ **14 ảnh** (13 ảnh bắt buộc + `PT4b.png`), chụp thật ngày 31/12/2026 – xem bảng mục 4 và ghi chú 5.5.

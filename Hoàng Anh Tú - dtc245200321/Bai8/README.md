# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

- **Họ và tên:** Hoàng Anh Tú
- **MSSV:** `dtc245200321` (4 số cuối: `0321`)
- **Mã job / bài nộp bắt đầu:** `0321 × 100 + 1 = 32101`
- **Node RabbitMQ:** `rabbit@rmq-dtc245200321` (`http://localhost:15672`, `guest` / `guest`)
- **Tiền tố log:** `[dtc245200321]`
- **Dự án Docker Compose:** `opsdemo-dtc245200321` (Phần 2), `edusubmit-dtc245200321` (Phần 3–5)

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                              (Phần 2 – O1–O11)
│   ├── OpsDemo.slnx  compose.yaml  .env  .dockerignore  .gitignore  requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/         (Program.cs O10, WebApi.csproj, appsettings.json, Dockerfile, launchSettings.json)
│       └── BackendWorker/  (Program.cs O6, BackendWorker.csproj, appsettings.json, Dockerfile, launchSettings.json)
├── EduSubmitCompose/                     (Phần 3 & Phần 5 – E1–E7, BT3, BT4)
│   ├── EventDrivenNotificationSystem.slnx  compose.yaml  .env  .dockerignore  .gitignore  requests.http
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Submission.RealtimeClient.Dockerfile
│   │   └── Analytics.Worker.Dockerfile   (BT4)
│   └── src/
│       ├── EduSubmit.Contracts/          (net10.0, MSSV dtc245200321)
│       ├── Submission.Api/               (/health, --health, BT3: bắt lỗi -> Failed + 503)
│       ├── Notification.Api/             (/health, --health, machine name)
│       ├── Grading.Worker/               (BT3: retry RabbitMQ backoff 1,2,4,8s + jitter)
│       ├── Submission.RealtimeClient/    (chạy qua profile "client")
│       └── Analytics.Worker/             (BT4: nghe submission.received + submission.graded)
├── anh/                                  (thư mục lưu ảnh chụp màn hình Win+Shift+S có đồng hồ taskbar)
└── README.md
```

> Lưu ý: Tệp `.env` ở cả `OpsDemo/` và `EduSubmitCompose/` đều đã được un-ignore (`!.env` trong `.gitignore`) và commit theo Phụ lục 2. Code nguồn `EduSubmitCompose` được chép từ `Bai7.1` và hạ `TargetFramework` từ `net11.0` về `net10.0` để tương thích với các image `mcr.microsoft.com/dotnet/*:10.0`.

---

## 2. Kết quả chạy thực tế Phần 2 – OpsDemo (O1–O11)

| Bước | Kiểm tra | Kết quả thực tế |
| --- | --- | --- |
| O1 | `dotnet build` & `OpsDemo.slnx` | `0 Warning(s), 0 Error(s)`; solution gồm 2 project `WebApi`, `BackendWorker` dùng chung `src/Shared/StudentInfo.cs` |
| O2–O3 | Chạy tay `dotnet run` (cổng `5100` & `5000`) | `GET /` trả `BackendWorker (Bai 8) [dtc245200321] dang chay tren may DESKTOP-3JUFCUP.`; `GET /api/status` trả `200`, `elapsedMs: 129`, cả `webapi` và `backend.backend` đều là `DESKTOP-3JUFCUP`. Khi tắt Backend: `503 Backend khong tra loi` (`Sau 4105 ms. Loi: HttpRequestException`) |
| O4 | Thứ tự ưu tiên cấu hình (`GET /api/config`) | Lần 1 (`appsettings.json`): `"runMode":"appsettings.json"` → Lần 2 (`$env:DEMO_RunMode="bien-moi-truong"`): `"runMode":"bien-moi-truong"` → Lần 3 (`--RunMode=dong-lenh`): `"runMode":"dong-lenh"` |
| O5 | Health check | Backend `/health`: `Healthy`; WebApi `/health` & `/health/ready`: `Healthy`. Khi tắt Backend: WebApi `/health` vẫn `200 Healthy`, `/health/ready` trả `503 Unhealthy` |
| O6 | Công tắc lỗi (`fail x 2`, chưa có retry) | Lần 1: `503` (`55 ms`), Lần 2: `503` (`3 ms`), Lần 3: `200` (`20 ms`, `calls: 3`) |
| O7–O8 | Docker Compose 2 container | `backendworker-1` `(healthy)` trước rồi `webapi-1` mới `Started`; cả 2 `(healthy)` (`opsdemo-dtc245200321-backendworker-1`, `opsdemo-dtc245200321-webapi-1`). Ca 3: `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`, `"machine":"9d491531e0fe"`. Ca 4: `webapi="9d491531e0fe"`, `backend="099e630c3556"`, `processId=1`, `elapsedMs=62`. Stop backend: `/health` vẫn `Healthy`, `/health/ready` trả `503 Unhealthy` |
| O9 | `AddStandardResilienceHandler` (timeout 2s, total 15s, max 3 retries, exponential + jitter) | Ca 5→6 (`fail x 2`): `200`, `elapsedMs: 1860`; log: `Thu lai lan 1 sau 1371 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 378 ms. Ly do: HTTP 503`. Ca 7→8 (`slow 3000ms x 1`): `200`, `elapsedMs: 2988`; log: `Thu lai lan 1 sau 958 ms. Ly do: TimeoutRejectedException`. Ca 9→10 (`fail x 10`): `503` sau `5415 ms` (đã thử 4 lần; log lần 1 `525 ms`, lần 2 `1421 ms`, lần 3 `3462 ms`). Ca 11: `204` |
| O10 | `POST /api/jobs` + `requests.http` 18 ca | Ca 18: `201`, `jobId: 32101`, `taskNo: 1`, `replay: false`. Ca 16: lúc đầu `"done":false`, sau 6 giây `"done":true`. Ca 17 (JSON hỏng): `400 Bad Request` |
| O11 | Dừng êm vs Giết ngay & Quan sát | `docker compose stop backendworker`: `[dtc245200321] Worker dang dung (SIGTERM)... xu ly not 3 task, da xu ly 4 task. Tam biet!`. `docker compose kill backendworker`: `Exited (137)`. `docker stats`: `webapi-1` `34.52MiB`, `backendworker-1` `16.2MiB`. `docker images`: `backendworker` `342MB`, `webapi` `343MB` (so với `sdk:10.0` `1.3GB`) |

---

## 3. Kết quả chạy thực tế Phần 3 – EduSubmitCompose (E1–E7)

| Bước | Kiểm tra | Kết quả thực tế |
| --- | --- | --- |
| E1–E2 | Chép code `Bai7.1`, hạ `net10.0`, thêm `/health` + `--health` | `dotnet build`: `0 Warning(s), 0 Error(s)` (6 project) |
| E3–E5 | 4 Dockerfile + `compose.yaml` + `up -d` | 4 image build thành công (`edusubmit/submission-api:bai8`, `notification-api:bai8`, `grading-worker:bai8`, `realtime-client:bai8`). `docker compose ps`: 4 container `Up`, 3 `(healthy)` (`rabbitmq-1` cổng `5672`/`15672`, `submission-api-1` cổng `5200`, `notification-api-1` cổng `5300`), `grading-worker-1` chỉ `Up` và **không mở cổng** |
| E6 | `docker compose run --rm realtime-client` & RabbitMQ | Client kết nối `http://notification-api:8080/hubs/submissions`, nộp `32101` lúc `09:31:54`, nhận SignalR lúc `09:31:56` (`score=8`). Node RabbitMQ: `rabbit@rmq-dtc245200321`. Tab Connections có `Notification.Api-dtc245200321` và `Grading.Worker-dtc245200321` |
| E7 | `requests.http` (ca 1–8) | Ca 1, 2: `Healthy`. Ca 3: `{"service":"Notification.Api","student":"dtc245200321","machine":"96a1643fe16f","status":"running"}`. Ca 4: `202` `submissionId: 32102`, `status: Processing`. Ca 5: `200` `score: 8`, `status: Graded`. Ca 6: `200` `status: Processing`. Ca 7: `404`. Ca 8: `400` |

---

## 4. Phá thử Phần 4 (PT1–PT4)

| Ca | Dự đoán (trước khi chạy) | Kết quả thực tế | Giải thích |
| --- | --- | --- | --- |
| **PT1a** (`OpsDemo`, `lose-reply x 1`, POST **không** có `Idempotency-Key`) | Backend đã tạo task rồi mới trả `500`. Vì `StandardResilienceHandler` mặc định thử lại cả `POST`, WebApi sẽ gửi lại và Backend có thể tạo thêm 1 task trùng cho cùng `jobId`. | Ca 13 trả `201` (`elapsedMs: 1106`), `jobId: 32102`, `taskNo: 3`, `replay: false`. Ca 16 có `count: 3`: **`jobId: 32102` bị tạo 2 lần** (`task #2` và `task #3`). Log Backend: `Da xu ly task #2 nhung GIA LAP MAT PHAN HOI (tra 500)` → `Nhan POST /api/tasks job=32102 key=(khong co) -> task #3`. Log WebApi: `Thu lai lan 1 sau 1094 ms. Ly do: HTTP 500`. | Đây là lỗi **bỏ sót khi gửi (send-omission)** — một trong 5 dạng lỗi phân tán (việc đã xử lý xong nhưng phản hồi bị mất trên đường về). Vì `StandardResilienceHandler` retry cả `POST` và không có `Idempotency-Key`, Backend xem lần gửi lại là yêu cầu mới hoàn toàn → **tạo trùng task**. |
| **PT1b** (`OpsDemo`, `lose-reply x 1`, POST **có** `Idempotency-Key: dtc245200321-bai-01`) | Backend tạo task đầu tiên rồi trả `500`, WebApi retry vẫn gửi kèm `Idempotency-Key` cũ, nên Backend nhận ra khóa trùng và trả lại kết quả cũ thay vì tạo task mới. | Ca 15 trả `200` (`elapsedMs: 1098`), `jobId: 32103`, `taskNo: 4`, `replay: true`. Ca 16 có `count: 4`: chỉ có **1 task duy nhất (`#4`)** cho `jobId: 32103`. Log Backend: `Da xu ly task #4 nhung GIA LAP MAT PHAN HOI (tra 500)` → `Nhan POST /api/tasks job=32103 key=dtc245200321-bai-01 -> task #4 (TRUNG KHOA - tra lai ket qua cu)`. Log WebApi: `Thu lai lan 1 sau 1090 ms. Ly do: HTTP 500`. | Nhờ chuyển tiếp header `Idempotency-Key`, `TaskStore.Add` kiểm tra `_byKey` và đảm bảo tính **lũy đẳng (idempotency)**: gửi lại nhiều lần cùng một khóa vẫn chỉ tạo đúng 1 tác dụng phụ (`task #4`), trả lại kết quả cũ (`replay: true`, mã `200`). |
| **PT2** (`EduSubmit`, dừng `grading-worker`) | Các dịch vụ còn lại vẫn chạy, nộp bài vẫn nhận `202 Processing` nhưng không có ai chấm nên client sẽ chờ quá giờ. Bài nộp không bị mất vì hàng đợi `edusubmit.grading.jobs` bền (`durable: true`). Khi bật lại worker, các bài chờ sẽ được chấm theo thứ tự FIFO. | `realtime-client --no-deps` nộp `32103` lúc `09:32:20` và báo `Qua thoi gian cho thong bao SubmissionGraded.` sau 15 giây. Gửi thêm ca 4 nhận `202` cho `32104`, `32105`. Hàng đợi `edusubmit.grading.jobs`: `durable=True`, `messages_ready=3`, `consumers=0`. Sau `docker compose start grading-worker`, log chấm đúng thứ tự: `32103` (`09:32:44`), `32104` (`09:32:46`), `32105` (`09:32:48`), `messages_ready=0`, `consumers=1`. | Minh họa **lỗi một phần (partial failure)**: chỉ `grading-worker` dừng, `Submission.Api`, `Notification.Api`, `RabbitMQ` vẫn phục vụ bình thường. Nhờ **hàng đợi bền (`durable=True`)** và tin nhắn `Persistent = true`, **không mất bài nộp nào**; worker sống lại sẽ tiêu thụ đúng thứ tự FIFO. Cần cờ `--no-deps` khi chạy `realtime-client` để Compose không tự bật lại worker. |
| **PT3** (`EduSubmit`, dừng `rabbitmq`) | `Submission.Api` vẫn sống (`/health` trả `Healthy`) nhưng không publish được job nên ca 9 sẽ lỗi. Sau khi bật lại RabbitMQ, các dịch vụ dùng `RabbitMQ.Client` v7 có thể tự kết nối lại. | Khi `rabbitmq-1` `Exited (0)`: ca 9 trả **`500`**; ca 1 (`/health`) vẫn trả **`200 Healthy`** (`submission-api-1` và `notification-api-1` vẫn `(healthy)`); ca 6 (`GET /api/submissions/32106`) bị kẹt ở `{"submissionId":32106,"status":"Processing"}`. Khi start lại RabbitMQ và chờ 25 giây: `Notification.Api-dtc245200321` và `Grading.Worker-dtc245200321` **tự kết nối lại** (`state=running`), bài mới `32107` được chấm `score=8` lúc `09:33:53` qua SignalR. | `rabbitmq` là **phụ thuộc chung** của cả hệ thống. `/health` chỉ kiểm tra **liveness** (tiến trình web còn trả lời HTTP), không kiểm tra kết nối RabbitMQ → container vẫn ghi `(healthy)` dù nghiệp vụ đã hỏng. Bài `32106` nộp lúc RabbitMQ tắt bị mất vì chưa vào hàng đợi, còn `Submission.Api` bản gốc chưa bắt lỗi nên để trạng thái kẹt ở `Processing`. |
| **PT4** (`EduSubmit`, đặt `RabbitMq__HostName: localhost` cho `grading-worker`) | Trong container, `localhost` là chính container `grading-worker`, không có RabbitMQ nào chạy ở đó, nên worker sẽ không kết nối được và thoát với mã lỗi. | `grading-worker-1` thoát ngay với **`Exited (139)`**. Log: `BrokerUnreachableException` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Đã **khôi phục về `RabbitMq__HostName: rabbitmq`** và `up -d` lại (`Up 4 seconds`). | Mỗi container có không gian mạng riêng (`localhost` = `127.0.0.1` của chính container đó). Bài 7 chạy trực tiếp trên máy thật nên `localhost:5672` trỏ đúng vào RabbitMQ map ra host; trong Docker Compose phải dùng **tên service (`rabbitmq`)** để DNS nội bộ phân giải đúng địa chỉ container RabbitMQ. |

---

## 5. Phần 5 – Bài tập cộng điểm (BT3 & BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **`Grading.Worker/Program.cs`**: thêm `ConnectWithRetryAsync` thử lại tối đa 4 lần (5 lượt tổng cộng) với backoff tăng dần (`1s, 2s, 4s, 8s`) + jitter ngẫu nhiên `±25%`.
2. **`compose.yaml`**: thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker` (không đặt cho `realtime-client`).
3. **`Submission.Api/Program.cs`**: bắt lỗi publish lên RabbitMQ, gọi `store.MarkFailed(submissionId)` và trả **`503 Service Unavailable`** kèm lý do rõ ràng.

**Kết quả kiểm thử thực tế BT3:**
- **Dừng RabbitMQ, gửi `POST /api/submissions`:**
  - Trả **`503`**: `{"title":"Khong gui duoc bai nop den RabbitMQ","status":503,"detail":"Submission 32101 da duoc danh dau Failed. Loi: BrokerUnreachableException: None of the specified endpoints were reachable"}`
  - `GET /api/submissions/32101` trả: `{"submissionId":32101,"status":"Failed"}` (không còn `500` và không bị kẹt ở `Processing`!).
- **Khởi động `grading-worker` trước `rabbitmq`:**
  - `[dtc245200321] Ket noi RabbitMQ (rabbitmq) that bai (lan 1/5). Thu lai sau 1135 ms. Ly do: BrokerUnreachableException`
  - `[dtc245200321] Ket noi RabbitMQ (rabbitmq) that bai (lan 2/5). Thu lai sau 1803 ms. Ly do: BrokerUnreachableException`
  - `[dtc245200321] Ket noi RabbitMQ (rabbitmq) that bai (lan 3/5). Thu lai sau 3856 ms. Ly do: BrokerUnreachableException`
  - `[dtc245200321] Ket noi RabbitMQ (rabbitmq) that bai (lan 4/5). Thu lai sau 7546 ms. Ly do: BrokerUnreachableException`
  - `[dtc245200321] Ket noi RabbitMQ (rabbitmq) thanh cong o lan thu 5.`

### BT4 – Đưa `Analytics.Worker` vào Docker Compose
- Thêm `EduSubmitCompose/docker/Analytics.Worker.Dockerfile` và service `analytics-worker` trong `compose.yaml` (**không sửa `Grading.Worker`**).
- **Kết quả kiểm thử thực tế BT4:**
  - 5 container chạy đồng thời (`analytics-worker-1`, `grading-worker-1`, `notification-api-1`, `rabbitmq-1`, `submission-api-1`).
  - `realtime-client` nộp bài `32102`, nhận SignalR `score=8`.
  - Log `analytics-worker-1`:
    - `[09:37:50] submission.received` → `Thong ke: da nhan 1 bai, da cham 0 bai`
    - `[09:37:52] submission.graded` → `Thong ke: da nhan 1 bai, da cham 1 bai`
  - RabbitMQ exchange `edusubmit.submission.events` Bindings:
    - `submission.graded` → `edusubmit.analytics.submission-events`
    - `submission.received` → `edusubmit.analytics.submission-events`
    - `submission.graded` → `edusubmit.notifications.submission-graded`
  - Connections: `Analytics.Worker-dtc245200321`, `Notification.Api-dtc245200321`, `Grading.Worker-dtc245200321` (đều `state=running`).

---

## 6. Bảng tổng hợp ảnh minh chứng (Phụ lục 1 + BT3/BT4)

> Ghi chú: Toàn bộ 14 ảnh bên dưới là **ảnh chụp trực tiếp màn hình Windows 11 (1920×1080)** có đầy đủ cửa sổ PowerShell thật, kết quả chạy Docker Desktop / .NET 10 thật và thanh taskbar kèm đồng hồ hệ thống.

| Ảnh | Bước | Ca / lệnh | Minh chứng |
| --- | --- | --- | --- |
| **B1** | O3 | 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) + ca 4 (`200`, `"student":"dtc245200321"`) | ![B1](anh/B1.png) |
| **B2** | O8 | `docker compose ps` (2 container healthy `opsdemo-dtc245200321-...`) + ca 3 (`"runMode":"docker-compose"`) | ![B2](anh/B2.png) |
| **B3** | O9 | Ca 6 (`200`, `elapsedMs: 1860`) + log `webapi` (`Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200321]`) | ![B3](anh/B3.png) |
| **B4** | E5 | `docker compose ps` (4 container `edusubmit-dtc245200321-...`, 3 healthy, cột `PORTS`) | ![B4](anh/B4.png) |
| **B5** | E6 | `docker compose run --rm realtime-client` nhận điểm + tab `Connections` RabbitMQ (`rabbit@rmq-dtc245200321`) | ![B5](anh/B5.png) |
| **B6** | E7 | `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200321"`) bên phải | ![B6](anh/B6.png) |
| **PT1a** | Phần 4 | OpsDemo ca 12–13–16 (`lose-reply` không có `Idempotency-Key`, tạo trùng task `#2` và `#3`) | ![PT1a](anh/PT1a.png) |
| **PT1b** | Phần 4 | OpsDemo ca 14–15–16 (`lose-reply` có `Idempotency-Key`, lũy đẳng `replay: true`, chỉ 1 task `#4`) | ![PT1b](anh/PT1b.png) |
| **PT2a** | Phần 4 | Dừng `grading-worker`, `realtime-client --no-deps`, hàng `edusubmit.grading.jobs` (`Ready=3`, `Consumers=0`) | ![PT2a](anh/PT2a.png) |
| **PT2b** | Phần 4 | Bật lại `grading-worker`, chấm hết 3 bài chờ theo thứ tự FIFO (`32103` → `32104` → `32105`) | ![PT2b](anh/PT2b.png) |
| **PT3a** | Phần 4 | Dừng `rabbitmq`, ca 9 (`500`), ca 1 (`200 Healthy`), ca 6 (`Processing`), `docker compose ps -a` | ![PT3a](anh/PT3a.png) |
| **PT3b** | Phần 4 | Bật lại `rabbitmq`, 2 dịch vụ tự kết nối lại và chấm bài mới `32107` (`score=8`) | ![PT3b](anh/PT3b.png) |
| **PT4** | Phần 4 | Sửa tạm `RabbitMq__HostName: localhost` (`Exited 139`, `Connection refused`), đã khôi phục về `rabbitmq` | ![PT4](anh/PT4.png) |
| **B7** | BT3 & BT4 | BT3 (`503` + `Failed` / retry kết nối RabbitMQ backoff 1,2,4,8s) và BT4 (`Analytics.Worker` + Bindings) | ![B7](anh/B7.png) |

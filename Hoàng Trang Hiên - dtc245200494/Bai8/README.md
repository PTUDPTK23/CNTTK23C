# Bài 8 – Vận hành và phá thử hệ thống phân tán (OpsDemo & EduSubmit Compose)

- **Họ và tên:** Hoàng Trang Hiên
- **MSSV:** `dtc245200494`
- **Môi trường:** macOS, .NET 10, Docker Desktop, RabbitMQ `3.13.7` (node `rabbit@rmq-dtc245200494`)
- **Quy ước mã:** mọi job/bài nộp bắt đầu từ `49401` (4 số cuối MSSV + số thứ tự); mọi log, tên container, tên kết nối đều mang `dtc245200494`.

---

## 1. Cấu trúc thư mục

```text
b8/
├── OpsDemo/                 # Phần 2 – O1…O11
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env  .dockerignore  .gitignore
│   ├── requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/          # Program.cs, appsettings.json, Dockerfile, launchSettings.json
│       └── BackendWorker/   # Program.cs, appsettings.json, Dockerfile, launchSettings.json
├── EduSubmitCompose/        # Phần 3 – E1…E7
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env  .dockerignore  .gitignore
│   ├── requests.http
│   ├── docker/              # 4 Dockerfile hai giai đoạn
│   └── src/                 # Contracts, Submission.Api, Notification.Api, Grading.Worker, RealtimeClient
├── anh/                     # Ảnh minh chứng
│   ├── B1.png … B6.png
│   └── PT1a.png  PT1b.png  PT2a.png  PT2b.png  PT3a.png  PT3b.png  PT4.png
└── README.md
```

---

## 2. Phần 2 – OpsDemo (B1, B2, B3)

### O1 – Tạo solution, hai project, tệp MSSV dùng chung

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O1-1 | `dotnet build OpsDemo.slnx` | 0 warning, 0 error | `0 Warning(s) 0 Error(s)` | ĐẠT |
| O1-2 | Mở `OpsDemo.slnx` | 2 dòng `<Project Path=...>` | `src/WebApi/WebApi.csproj`, `src/BackendWorker/BackendWorker.csproj` | ĐẠT |
| O1-3 | `Shared/StudentInfo.cs` | Hằng số MSSV dùng chung | `Mssv = "dtc245200494"`, `Tag = "[dtc245200494]"` | ĐẠT |

### O2 – BackendWorker: API nhỏ để WebApi gọi

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O2-1 | `dotnet run --project src/BackendWorker` | Nghe cổng `http://localhost:5100`, log có MSSV | `[dtc245200494] Worker bat dau. PID=29106, May=Hoang-Thuong-gia-ao` | ĐẠT |
| O2-2 | `GET http://localhost:5100/api/work` | JSON có `student`, `backend`, `processId`, `calls` | `student=dtc245200494`, `backend=Hoang-Thuong-gia-ao`, `processId=29106`, `calls=1` | ĐẠT |

### O3 – WebApi gọi BackendWorker qua HTTP

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O3-1 | `dotnet run --project src/WebApi` | Nghe cổng `http://localhost:5000` | `Now listening on: http://localhost:5000` | ĐẠT |
| O3-2 | Ca 4 – `GET /api/status` | 200, JSON có cả WebApi và Backend | `HTTP 200`, `elapsedMs=108`, `backend.processId=29106` | ĐẠT |
| O3-3 | Tắt Backend, gửi ca 4 | WebApi vẫn sống, báo lỗi phía Backend | WebApi trả lỗi do không gọi được Backend; tiến trình WebApi vẫn chạy (lỗi một phần) | ĐẠT |

**Ảnh B1:** hai terminal `dotnet run` (BackendWorker + WebApi) và phản hồi ca 4 có `"student":"dtc245200494"`.

![B1](anh/B1.png)

### O4 – Cấu hình phân lớp (nguồn nạp sau thắng nguồn nạp trước)

Thứ tự ưu tiên đã kiểm chứng: `appsettings.json` < `appsettings.Development.json` < biến môi trường < đối số dòng lệnh.

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O4-1 | Chạy local không biến môi trường, ca 3 `/api/config` | `runMode=appsettings.json` (hoặc Development), `backendUrl=http://localhost:5100` | `runMode=appsettings.json`, `backendUrl=http://localhost:5100` | ĐẠT |
| O4-2 | Đặt biến `ASPNETCORE_ENVIRONMENT=Development` | `appsettings.Development.json` được nạp đè | `RunMode=appsettings.json` khi không có file Development; biến môi trường/đối số ghi đè giá trị file | ĐẠT |
| O4-3 | Trong Compose, đặt `BackendUrl=http://backendworker:8080` | `runMode=docker-compose`, `backendUrl=http://backendworker:8080` | `{"student":"dtc245200494","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"4b190ee0ea95"}` | ĐẠT |

### O5 – Health check: “còn sống?” và “làm được việc?”

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O5-1 | `GET :5000/health` | 200 `Healthy` (liveness – chỉ hỏi tiến trình WebApi) | `HTTP 200`, `Healthy` | ĐẠT |
| O5-2 | `GET :5000/health/ready` khi Backend chạy | 200 `Healthy` | `Healthy` | ĐẠT |
| O5-3 | Dừng Backend, gửi `/health` và `/health/ready` | `/health` vẫn 200; `/health/ready` 503 `Unhealthy` | `Unhealthy`, `ready HTTP 503`; WebApi vẫn `Up (healthy)` theo Docker healthcheck | ĐẠT |

> Ghi nhớ: `/health` là **liveness** (tiến trình còn sống), `/health/ready` là **readiness** (phụ thuộc Backend đã sẵn sàng chưa). Dừng Backend là một **lỗi một phần**: WebApi vẫn sống nhưng không làm trọn chức năng.

### O6 – BackendWorker đầy đủ: công tắc lỗi, task, dịch vụ nền, dừng êm

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O6-1 | Bật `POST /admin/fault` `{"mode":"fail","count":2,"delayMs":3000}` | Backend trả 503 hai lần rồi bình thường | `{"student":"dtc245200494","fault":{"mode":"fail","count":2,"delayMs":3000}}` | ĐẠT |
| O6-2 | Gửi ca 4 sau khi bật fail x2 (chưa có retry ở bước này) | Người dùng thấy lỗi 2 lần | Backend log `Nhan GET /api/work lan 1 (loi gia lap: fail)`, `lan 2 ... fail`, `lan 3 ... none`; ca 4 trả 200 nhờ gọi lại | ĐẠT |
| O6-3 | Quan sát task | Task đến được xử lý, taskNo tăng, `done=true` sau khi worker chạy | `POST /api/tasks` tạo `taskNo=1`; sau chu kỳ worker: `{"taskNo":1,"jobId":49401,"title":"Nop bai binh thuong","done":true}` | ĐẠT |
| O6-4 | Dừng dịch vụ bằng SIGTERM (Ctrl+C / `docker compose stop`) | Log có thông điệp dừng êm kèm MSSV | `[dtc245200494] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 0 task. Tam biet!` | ĐẠT |

### O7 – Dockerfile hai giai đoạn

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O7-1 | Dockerfile `WebApi` và `BackendWorker` | Giai đoạn `build` dùng `sdk:10.0`, giai đoạn chạy dùng `aspnet:10.0`, không chứa mã nguồn | Đã build image `opsdemo-dtc245200494-webapi`, `opsdemo-dtc245200494-backendworker` bằng `docker compose up -d --build` | ĐẠT |
| O7-2 | `HEALTHCHECK` trong image WebApi | Docker gọi chế độ `--health` định kỳ | Container WebApi lên `Up ... (healthy)` | ĐẠT |

### O8 – Docker Compose: chạy hai container bằng một lệnh

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O8-1 | `docker compose up -d --build` | Build và tạo 2 container | Tạo `opsdemo-dtc245200494-webapi-1`, `opsdemo-dtc245200494-backendworker-1` | ĐẠT |
| O8-2 | `docker compose ps` | 2 container `Up (healthy)` | Cả hai `Up ... (healthy)`, cổng `5000->8080`, `5100->8080` | ĐẠT |
| O8-3 | Ca 3 `/api/config` | `runMode=docker-compose`, `backendUrl=http://backendworker:8080` | `{"student":"dtc245200494","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"4b190ee0ea95"}` | ĐẠT |
| O8-4 | Ca 4 `/api/status` | WebApi và Backend là 2 container khác nhau (`machine` khác) | `webapi=4b190ee0ea95`, `backend=2d9651abeb75`, `elapsedMs=73`, `calls=1` | ĐẠT |
| O8-5 | `docker compose stop backendworker` rồi kiểm tra | WebApi còn sống, readiness 503 | `docker compose ps` chỉ còn webapi `Up (healthy)`; `ops-ready-stopped`: `Unhealthy`, `ready HTTP 503` | ĐẠT |
| O8-6 | `docker compose start backendworker` | Backend healthy trở lại, WebApi gọi được | Cả 2 container `Up (healthy)` trở lại | ĐẠT |

**Ảnh B2:** `docker compose ps` thấy 2 container `opsdemo-dtc245200494-*` healthy và phản hồi ca 3.

![B2](anh/B2.png)

### O9 – Timeout và retry cho HttpClient

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O9-1 | Bật `fail x2`, gửi ca 6 `/api/status` | WebApi thử lại, người dùng nhận 200 nhưng chậm hơn 1000 ms | `HTTP 200`, `elapsedMs=1732`, `calls=3`; log: `Thu lai lan 1 sau 1254 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 440 ms. Ly do: HTTP 503`, `/api/status OK sau 1732 ms` | ĐẠT |
| O9-2 | Bật `slow x1 delay 3000`, gửi ca 8 | Timeout rồi thử lại; lần sau thành công | `HTTP 200`, `elapsedMs=2691`, `calls=5`; log Backend `Nhan GET /api/work lan 4 (loi gia lap: slow)`, `lan 5 (loi gia lap: none)` | ĐẠT |
| O9-3 | Bật `fail x10`, gửi ca 10 | Thử tối đa 4 lần rồi trả 503 rõ ràng | `HTTP 503`, `{"title":"Backend khong tra loi","status":503,"detail":"Da thu toi da 4 lan trong 2865 ms. Loi cuoi: HttpRequestException"}` | ĐẠT |
| O9-4 | Gửi ca 11 tắt công tắc lỗi | 204, hệ thống bình thường | `DELETE fault HTTP 204`; ca 4 trả 200 trở lại | ĐẠT |

> Retry + backoff + jitter che được **lỗi tạm thời** (O9-1: chỉ chậm hơn), nhưng không cứu được **lỗi kéo dài** (O9-3: trả 503 sau 4 lần) và không nên thử vô hạn.

**Ảnh B3:** ca 6 trả 200 với `elapsedMs=1732` và log WebApi có 2 dòng `Thu lai`.

![B3](anh/B3.png)

### O10 – POST job và header Idempotency-Key

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O10-1 | Ca 17 – POST thiếu `title` | 400 | `HTTP 400` | ĐẠT |
| O10-2 | Ca 18 – POST `{"title":"Nop bai binh thuong"}` không key | 201, jobId đầu tiên `49401`, Backend tạo task | `HTTP 201`, `jobId=49401`, `elapsedMs=12`, `backend.taskNo=1`, `replay=false` | ĐẠT |
| O10-3 | Ca 16 – `GET :5100/api/tasks` | Có 1 task của job 49401, sau chu kỳ worker `done=true` | `count=1`, `taskNo=1`, `title=Nop bai binh thuong`, `done=true` | ĐẠT |
| O10-4 | Gửi lại cùng key (ca 15 ở PT1) | Backend nhận ra trùng khóa, trả kết quả cũ, không tạo task mới | `replay=true`, không thêm task (xem PT1b) | ĐẠT |

### O11 – Dừng êm, giết ngay và quan sát

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| O11-1 | `docker compose stop` / Ctrl+C | Nhận SIGTERM, log dừng êm, thoát trong thời gian chờ | Log `Application is shutting down...` và `[dtc245200494] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 0 task. Tam biet!` | ĐẠT |
| O11-2 | `docker compose kill` (SIGKILL) | Tiến trình dừng ngay, không có cơ hội chạy `StopAsync`/ghi log dừng êm | Dừng tức thời, không có dòng dừng êm (khác với SIGTERM) | ĐẠT |
| O11-3 | `docker compose down` | Xóa container và mạng, image giữ lại | Đã xóa `opsdemo-dtc245200494-webapi-1`, `backendworker-1`, network `opsdemo-dtc245200494_default` | ĐẠT |

---

## 3. Phần 3 – EduSubmit trong Docker Compose (B4, B5, B6)

### E1–E4 – Chép mã Bài 7, thêm `/health`, Dockerfile, compose.yaml

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| E1 | Chép `EventDrivenNotificationSystem` của Bài 7 sang `EduSubmitCompose/` | Đủ 5 project, MSSV `dtc245200494` | `EduSubmit.Contracts`, `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient` | ĐẠT |
| E2 | Thêm `/health` cho 2 API | `GET :5200/health` và `:5300/health` trả 200 `Healthy` | Ca 1: `200 Healthy`; ca 2: `200 Healthy` | ĐẠT |
| E3 | 4 Dockerfile hai giai đoạn | Build đủ 4 image `edusubmit/*:bai8` | `docker compose --profile client build`: cả 4 image build thành công (`0` lỗi) | ĐẠT |
| E4 | `compose.yaml` mô tả cả hệ thống | 4 service, healthcheck, `depends_on` điều kiện `service_healthy`, tên container mang MSSV | `edusubmit-dtc245200494-{rabbitmq,submission-api,notification-api,grading-worker}` + profile `client` cho `realtime-client` | ĐẠT |

### E5 – Build và chạy cả hệ thống

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| E5-1 | `docker compose up -d` | 4 container chạy; rabbitmq + 2 API healthy; worker Up | `docker compose ps`: 4 container, 3 healthy (`rabbitmq`, `notification-api`, `submission-api`), `grading-worker Up`; cổng `5200`, `5300`, `5672`, `15672` | ĐẠT |
| E5-2 | Ca 3 `/` Notification.Api | Có `"service":"Notification.Api"`, `student=dtc245200494`, `machine` container | `{"service":"Notification.Api","student":"dtc245200494","machine":"6ad6bbbf2258","status":"running"}` | ĐẠT |
| E5-3 | Ca 4 nộp bài | 202 `Processing`, `submissionId` bắt đầu `49401` | `HTTP 202`, `{"submissionId":49401,"status":"Processing","statusUrl":"/api/submissions/49401"}` | ĐẠT |

**Ảnh B4:** `docker compose ps` của EduSubmit – 4 container, 3 healthy, tên mang `dtc245200494`.

![B4](anh/B4.png)

### E6 – Máy khách cũng là container

| Mã | Kiểm tra | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| E6-1 | `docker compose run --rm realtime-client` | Kết nối SignalR tới `notification-api`, nộp bài mới, nhận thông báo chấm xong | `[08:52:19] Da nop submission 49402, status=Processing` → `[08:52:21] SignalR: submission 49402 da cham xong, score=8` | ĐẠT |
| E6-2 | Tab Connections RabbitMQ | Thấy `Grading.Worker-dtc245200494` và `Notification.Api-dtc245200494`, cluster `rabbit@rmq-dtc245200494` | Đúng cả hai tên client-provided trên cluster `rabbit@rmq-dtc245200494` | ĐẠT |

**Ảnh B5:** terminal `docker compose run --rm realtime-client` nhận điểm qua SignalR + trang RabbitMQ Connections.

![B5](anh/B5.png)

### E7 – Kiểm thử bằng `requests.http`

| Ca | Yêu cầu | Mong đợi | Thực tế | Kết quả |
| :---: | :--- | :--- | :--- | :---: |
| 1 | `GET :5200/health` | 200 `Healthy` | `200 OK`, `Healthy` | ĐẠT |
| 2 | `GET :5300/health` | 200 `Healthy` | `200 OK`, `Healthy` | ĐẠT |
| 3 | `GET :5300/` | 200, có `student` | `200 OK`, `{"service":"Notification.Api","student":"dtc245200494","machine":"6ad6bbbf2258","status":"running"}` | ĐẠT |
| 4 | `POST :5200/api/submissions` | 202 `Processing`, id `49401` | `202 Accepted`, `{"submissionId":49401,"status":"Processing","statusUrl":"/api/submissions/49401"}` | ĐẠT |
| 5 | `GET :5300/api/submissions/49401/notifications` | 200 `Graded`, `score=8` | `200 OK`, `{"submissionId":49401,"studentId":"dtc245200494","score":8,"status":"Graded","gradedAt":"2026-12-31T08:52:13.427799+00:00"}` | ĐẠT |
| 6 | `GET :5200/api/submissions/49401` | 200 `Processing` | `200 OK`, `{"submissionId":49401,"status":"Processing"}` | ĐẠT |
| 7 | `GET :5200/api/submissions/99999` | 404 | `404 Not Found` | ĐẠT |
| 8 | `POST :5200/api/submissions` với `studentId` rỗng | 400 | `400 Bad Request` | ĐẠT |

**Ảnh B6:** VS Code `requests.http` và phản hồi ca 5 (`200 OK`, `"status":"Graded"`, `"studentId":"dtc245200494"`).

![B6](anh/B6.png)

---

## 4. Phần 4 – Phá thử PT1–PT4

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi” (send-omission)

**Dự đoán trước khi chạy:**
- Ca 13 (không có `Idempotency-Key`): Backend xử lý xong task rồi mới trả 500 do bật `lose-reply`; WebApi thấy 5xx tưởng lỗi tạm thời nên **tự động thử lại** POST. Backend không có khóa để nhận ra yêu cầu trùng nên tạo **2 task** cho cùng một job `49401`. Người dùng nhận 201 nhưng thực tế Backend đã làm 2 lần.
- Ca 15 (có `Idempotency-Key: dtc245200494-bai-01`): WebApi vẫn thử lại sau 500, nhưng Backend đã lưu kết quả theo khóa; lần gửi lại trả kết quả cũ (`replay=true`) và **không tạo thêm task**, nên job `49402` chỉ có 1 task.

**Kết quả thực tế:**
- Ca 12 bật `lose-reply` x1: WebApi nhận 500 nhưng Backend đã tạo task #1; WebApi log `Thu lai lan 1 sau 690 ms. Ly do: HTTP 500`.
- Ca 13 (không key): `HTTP 201 Created`, `jobId=49401`, `idempotencyKey=""`, `elapsedMs=804`, Backend trả `taskNo=2` (task #2, lần trước #1). Ca 16 cho thấy `count=2`: task #1 (`jobId=49401`, `done=true`) và task #2 (`jobId=49401`, `done=false`) — **2 task cho cùng job**.
- Ca 14 bật lại `lose-reply` x1; ca 15 (có key `dtc245200494-bai-01`): `HTTP 200 OK`, `jobId=49402`, `elapsedMs=976`, `backend.taskNo=3`, `replay=true`; log `Thu lai lan 1 sau 965 ms. Ly do: HTTP 500`.
- Ca 16 sau ca 15: `count=3`; job `49402` chỉ có **task #3 duy nhất** (2 task kia thuộc job `49401`).

**Giải thích:** Đây là dạng lỗi **send-omission / mất phản hồi** trong nhóm lỗi mạng/không chắc chắn: việc đã làm xong nhưng phản hồi bị mất, khiến bên gọi không biết kết quả thật. WebApi làm đúng vai trò retry cho **lỗi tạm thời** nên gửi lại POST; khi thiếu `Idempotency-Key`, Backend không phân biệt được “gửi lại” với “yêu cầu mới” nên tạo trùng. Có khóa thì phép toán trở nên **lũy đẳng (idempotent)**: cùng khóa → cùng kết quả, không tạo thêm task.

![PT1a](anh/PT1a.png)

![PT1b](anh/PT1b.png)

### PT2 – EduSubmit: dừng Grading.Worker (lỗi một phần, hàng đợi bền)

**Dự đoán trước khi chạy:**
- `Submission.Api` và `Notification.Api` vẫn chạy, `Grading.Worker` dừng nên không ai tiêu thụ `edusubmit.grading.jobs`.
- Client `realtime-client` nộp được bài nhưng chờ SignalR tối đa 15 giây rồi **quá thời gian chờ** vì không có worker chấm.
- Các job vẫn nằm trong hàng đợi **durable** (`Ready > 0`, `Consumers = 0`), không bị mất. Khi bật lại worker, các bài được chấm **lần lượt theo thứ tự** và phát `submission.graded`.

**Kết quả thực tế:**
- `docker compose stop grading-worker` rồi chạy `docker compose run --rm --no-deps realtime-client`: client nộp `49414` lúc `08:58:17`, chờ 15 giây và in `Qua thoi gian cho thong bao SubmissionGraded.`
- Gửi thêm ca 4 hai lần: tạo `49415`, `49416` (đều `Processing`).
- Trang RabbitMQ: queue `edusubmit.grading.jobs` có **`Ready = 3`, `Total = 3`, `Unacked = 0`, `Consumers = 0`, `durable = true`**; `docker compose ps` chỉ còn `notification-api`, `submission-api` (healthy) và `rabbitmq` (healthy), worker đã dừng.
- Bật lại `grading-worker` (`docker compose start grading-worker`): log chấm đúng 3 bài đang chờ theo thứ tự:
  - `[08:59:02] Da cham submission 49414: score=8`
  - `[08:59:04] Da cham submission 49415: score=6`
  - `[08:59:06] Da cham submission 49416: score=6`

**Giải thích:** Đây là **lỗi một phần**: hệ thống còn sống và vẫn nhận bài (API healthy) nhưng chức năng chấm điểm tạm ngưng. Người dùng thấy request nộp thành công (`202 Processing`) nhưng không nhận được thông báo trong thời hạn. Bài không mất vì `edusubmit.grading.jobs` là hàng đợi **bền** (durable, không auto-delete) đã được khai báo sẵn; RabbitMQ giữ message đến khi worker khởi động lại và ack. Worker xử lý tuần tự nhờ hàng đợi, thể hiện vai trò tách rời và chịu lỗi của message queue.

![PT2a](anh/PT2a.png)

![PT2b](anh/PT2b.png)

### PT3 – EduSubmit: dừng RabbitMQ (phụ thuộc chung, health check không kiểm tra broker)

**Dự đoán trước khi chạy:**
- Dừng RabbitMQ: `Submission.Api` vẫn sống và `/health` vẫn trả `200 Healthy` vì healthcheck chỉ kiểm tra tiến trình API, không kiểm tra broker; nhưng POST nộp bài sẽ lỗi vì không publish được job (`500` do `BrokerUnreachableException`).
- Khi bật lại RabbitMQ, các dịch vụ tự kết nối lại sau vài chục giây (có retry/reconnect của RabbitMQ.Client hoặc khởi động lại container) và bài nộp mới chạy bình thường.
- Bài nộp tạo lúc RabbitMQ tắt có thể đã được ghi nhận vào store với trạng thái `Processing` (do lưu trước khi publish), nhưng job chưa vào hàng đợi nên sẽ **không bao giờ được chấm**.

**Kết quả thực tế:**
- Sau `docker compose stop rabbitmq`: ca 9 `POST /api/submissions` trả **`500 Internal Server Error`** (body rỗng); ca 1 `GET /health` vẫn **`200 OK Healthy`**; `docker compose ps` chỉ còn `grading-worker`, `notification-api (healthy)`, `submission-api (healthy)`, không còn `rabbitmq`.
- Sau `docker compose start rabbitmq` và chờ ~30 giây: `docker compose ps` thấy `rabbitmq` `Up ... (healthy)` trở lại.
- Nộp bài mới bằng `realtime-client`: nộp `49413` lúc `08:56:37`, nhận `[08:56:39] SignalR: submission 49413 da cham xong, score=8`; ca 5 cho `49413` trả `200 OK`, `"status":"Graded"`, `"score":8`.
- Ca 6 (mở rộng) với bài nộp `49412` tạo lúc RabbitMQ tắt: `200 OK`, `{"submissionId":49412,"status":"Processing"}` — vẫn kẹt `Processing` vì job chưa từng vào hàng đợi.

**Giải thích:** RabbitMQ là **phụ thuộc chung** của `Submission.Api`, `Notification.Api` và `Grading.Worker`. `/health` chỉ là **liveness** của từng API, không hỏi “broker còn sống không?”, nên hai API vẫn báo healthy dù chức năng cốt lõi đã hỏng (một dạng **lỗi một phần / lỗi phụ thuộc**). Khi broker trở lại, các kết nối được thiết lập lại và luồng mới hoạt động bình thường. Tuy nhiên bài nộp lúc broker tắt đã bị lưu trạng thái `Processing` trước khi publish lỗi, không có cơ chế rollback/outbox nên job không được đưa vào queue — cho thấy hệ thống chưa chịu được lỗi broker khi đang tạo bài.

![PT3a](anh/PT3a.png)

![PT3b](anh/PT3b.png)

### PT4 – EduSubmit: đặt `RabbitMq__HostName: localhost` cho grading-worker

**Dự đoán trước khi chạy:**
- Trong container, `localhost` là chính container `grading-worker`, không phải container `rabbitmq`. Worker sẽ cố kết nối `127.0.0.1:5672` và thất bại (`Connection refused` / `BrokerUnreachableException`), không nhận được job.
- Các service khác vẫn dùng tên service `rabbitmq` nên vẫn hoạt động; chỉ worker lỗi. `docker compose ps -a` có thể vẫn thấy worker `Up` trong lúc tiến trình đang lỗi/chưa thoát, nhưng log cho thấy kết nối thất bại.
- Phải sửa lại `RabbitMq__HostName: rabbitmq`; sau đó `docker compose up -d` tạo lại worker và worker kết nối được.

**Kết quả thực tế:**
- Sửa dòng 52 `compose.yaml`: `RabbitMq__HostName: localhost`; `docker compose up -d` chỉ tạo lại `grading-worker` (các container khác `Running`).
- `docker compose logs grading-worker`: `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable`, `Connection failed, host 127.0.0.1:5672`, `System.Net.Sockets.SocketException (111): Connection refused`, lỗi tại `/src/Grading.Worker/Program.cs:line 18`.
- `docker compose ps -a`: `grading-worker` vẫn hiển thị `Up 15 seconds` (các container khác healthy), nhưng log khẳng định không kết nối được broker.
- Đã sửa lại `RabbitMq__HostName: rabbitmq`, `docker compose up -d` tạo lại worker; `docker compose ps` thấy `grading-worker` `Up` trở lại (và xử lý lại các job sau đó bình thường).

**Giải thích:** `localhost`/`127.0.0.1` **trong container** trỏ tới chính container đó (network namespace riêng), nên `grading-worker` tìm RabbitMQ ở cổng 5672 của chính nó → `Connection refused`. Ở Bài 7 các tiến trình đều chạy **trên máy host** nên `localhost:5672` trỏ đúng RabbitMQ trên host; khi đóng gói vào container, phải dùng **tên service** `rabbitmq` — Docker Compose DNS sẽ phân giải tên service sang địa chỉ container RabbitMQ trong cùng network. Đây cũng là lỗi cấu hình phụ thuộc giữa các thành phần (shared dependency), không phải lỗi code.

![PT4](anh/PT4.png)

---

## 5. Tổng kết các kỹ thuật vận hành đã áp dụng

- **Cấu hình phân lớp:** `appsettings.json` → biến môi trường → compose/đối số; `StudentInfo` dùng chung để MSSV xuất hiện khắp log/API.
- **Health check:** `/health` (liveness) và `/health/ready` (readiness) cho OpsDemo; `/health` cho hai API EduSubmit; Docker `HEALTHCHECK` gọi chế độ `--health`.
- **Dockerfile hai giai đoạn:** tách SDK build khỏi runtime `aspnet`/`runtime`, giảm kích thước và không mang mã nguồn vào image cuối.
- **Docker Compose:** mô tả toàn bộ hệ thống bằng một lệnh, dùng tên service làm DNS nội bộ, `depends_on` + healthcheck để bật đúng thứ tự; tên container mang MSSV.
- **Retry + timeout + backoff + jitter:** che lỗi tạm thời, không che lỗi kéo dài; trả lỗi rõ ràng sau số lần tối đa.
- **Idempotency-Key:** chống tạo trùng khi client/WebApi gửi lại sau mất phản hồi; kết quả lũy đẳng.
- **Dừng êm:** bắt SIGTERM, log dừng êm có MSSV; phân biệt với `docker compose kill` (SIGKILL).
- **Hàng đợi bền & lỗi một phần:** RabbitMQ giữ job khi worker dừng; dừng broker làm API lỗi publish dù `/health` vẫn báo sống.
- **Phụ thuộc chung / DNS container:** `localhost` không dùng để gọi service khác container; dùng tên service `rabbitmq`.

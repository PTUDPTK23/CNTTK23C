# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

## Thông tin sinh viên
- **Họ và tên:** Nguyễn Thị Quỳnh Thơ
- **MSSV:** `dtc245340007`
- **4 chữ số cuối MSSV:** `0007`
- **Mã job (OpsDemo) / Mã bài nộp (EduSubmitCompose):** bắt đầu từ `701`, `702`, `703`, ... (`IdBase = 700`)
- **Tên project Docker Compose:**
  - Phần 2 (`OpsDemo`): `opsdemo-dtc245340007`
  - Phần 3 (`EduSubmitCompose`): `edusubmit-dtc245340007`
- **RabbitMQ node name:** `rabbit@rmq-dtc245340007` (`http://localhost:15672`, `guest` / `guest`)
- **Môi trường:** Windows · .NET `10.0.201` · Docker `29.10.1` · Máy thật: `DESKTOP-GFTUSP8`

---

## Cấu trúc thư mục
```text
Bai8/
├── OpsDemo/
│   ├── OpsDemo.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/            (Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
│       └── BackendWorker/     (Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json)
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx, compose.yaml, .env, .dockerignore, .gitignore, requests.http
│   ├── docker/                (Submission.Api.Dockerfile, Notification.Api.Dockerfile, Grading.Worker.Dockerfile, Submission.RealtimeClient.Dockerfile)
│   └── src/                   (EduSubmit.Contracts, Submission.Api, Notification.Api, Grading.Worker, Submission.RealtimeClient, Analytics.Worker)
├── anh/                       (B1.png – B6.png, PT1a.png, PT1b.png, PT2a.png, PT2b.png, PT3a.png, PT3b.png, PT4.png)
└── README.md
```

---

## Kết quả kiểm thử

### Phần 1 – Chuẩn bị (Bước 0)
| Mã | Kiểm tra | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|---|
| P0-1 | `dotnet --version` / `docker version` / `docker images` | .NET 10, Docker bật, đủ 4 image | `.NET 10.0.201`, Docker `29.10.1`, có đủ `sdk:10.0` (1.3GB), `aspnet:10.0` (342MB), `runtime:10.0` (301MB), `rabbitmq:3-management` (392MB) | ĐẠT |

### Phần 2 – OpsDemo (Bước O1–O11)
| Mã | Kiểm tra | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|---|
| O1-1 | `dotnet build` | `0 Error(s)` | `0 Warning(s), 0 Error(s)` | ĐẠT |
| O2-1 | `GET http://localhost:5100/` | Câu chào có MSSV | `BackendWorker (Bai 8) [dtc245340007] dang chay tren may DESKTOP-GFTUSP8.` | ĐẠT |
| O2-2 | `GET http://localhost:5100/api/work` | JSON, `calls` tăng | `200 {"student":"dtc245340007","backend":"DESKTOP-GFTUSP8","processId":11988,"calls":1,"tasksReceived":0,"tasksProcessed":0}` | ĐẠT |
| O3-1 | Ca 4 `GET /api/status` (chạy tay) | `200`, `elapsedMs` nhỏ | `200 ... "elapsedMs":121 ... "calls":2` | ĐẠT |
| O3-2 | So sánh `webapi` và `backend.backend` | Giống nhau (chung máy) | Cùng `"DESKTOP-GFTUSP8"` | ĐẠT |
| O3-3 | Tắt Backend, gửi ca 4 | `503 Backend khong tra loi` | `503 ... "detail":"Sau 4079 ms. Loi: HttpRequestException"` | ĐẠT |
| O4-1 | Ca 3 (mặc định) | `runMode: "appsettings.json"` | `"runMode":"appsettings.json"` | ĐẠT |
| O4-2 | Ca 3 (`$env:DEMO_RunMode="bien-moi-truong"`) | Biến môi trường thắng | `"runMode":"bien-moi-truong"` | ĐẠT |
| O4-3 | Ca 3 (thêm `-- --RunMode=dong-lenh`) | Dòng lệnh thắng tất cả | `"runMode":"dong-lenh"` | ĐẠT |
| O5-2 | Ca 1 (`/health`), Ca 2 (`/health/ready`) | Cả hai `200 Healthy` | `Healthy`, `Healthy` | ĐẠT |
| O5-3 | Tắt Backend, gửi ca 1 rồi ca 2 | Ca 1 `200 Healthy`, ca 2 `503 Unhealthy` | `200 Healthy` \| `503 Unhealthy` | ĐẠT |
| O6-2 | Ca 5 (`fail` x2), gửi ca 4 ba lần (chưa retry) | `503`, `503`, `200` | `503`, `503`, `200` | ĐẠT |
| O8-1 | `docker compose up -d --build` | Backend `Healthy` rồi WebApi mới `Started` | `backendworker-1 Healthy` → `webapi-1 Starting` → `Started` | ĐẠT |
| O8-2 | `docker compose ps` | 2 container `(healthy)` mang MSSV | `opsdemo-dtc245340007-backendworker-1` & `opsdemo-dtc245340007-webapi-1` đều `(healthy)` | ĐẠT |
| O8-3 | Ca 3 (`GET /api/config`) | `runMode: "docker-compose"`, `backendUrl: http://backendworker:8080` | `200 {"student":"dtc245340007","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"b0eae462baaf"}` | ĐẠT |
| O8-4 | Ca 4 (`GET /api/status`) | `webapi` và `backend` khác mã container, `PID=1` | `webapi: "b0eae462baaf"`, `backend: "9f95e4ff728e"`, `processId: 1`, `elapsedMs: 96` | ĐẠT |
| O8-5 | `docker compose stop backendworker`, gửi ca 1, ca 2 | Ca 1 `200 Healthy`, ca 2 `503 Unhealthy` | `200 Healthy` \| `503 Unhealthy` | ĐẠT |
| O9-1 | Ca 5 (`fail` x2) rồi ca 6 (`GET /api/status`) | `200`, `elapsedMs > 1000` | `200`, `elapsedMs: 2355`, `calls: 3` | ĐẠT |
| O9-2 | Log `webapi` sau ca 6 | 2 dòng thử lại (jitter) | `[dtc245340007] Thu lai lan 1 sau 492 ms. Ly do: HTTP 503`; `[dtc245340007] Thu lai lan 2 sau 1830 ms. Ly do: HTTP 503` | ĐẠT |
| O9-3 | Ca 7 (`slow` 3s x1) rồi ca 8 | `200` ~3s, timeout retry | `200`, `elapsedMs: 3377`, `calls: 5` | ĐẠT |
| O9-4 | Ca 9 (`fail` x10) rồi ca 10 | `503` sau 4 lần thử | `503 ... "Da thu toi da 4 lan trong 4494 ms. Loi cuoi: HttpRequestException"` | ĐẠT |
| O9-5 | Ca 11 (`DELETE /admin/fault`) | `204 No Content` | `204` | ĐẠT |
| O10-1 | Ca 18 (`POST /api/jobs`) | `201`, `jobId=701` | `201 {"student":"dtc245340007","jobId":701,...,"taskNo":1,"replay":false}` | ĐẠT |
| O10-2 | Ca 16 (`GET /api/tasks`) sau ~6 giây | `done: true` | `taskNo: 1, jobId: 701, done: true` | ĐẠT |
| O10-3 | Ca 17 (JSON hỏng) | `400 Bad Request` | `400` | ĐẠT |
| O11-1 | `docker compose stop backendworker` → logs | Dòng dừng êm `SIGTERM` | `[dtc245340007] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 4 task. Tam biet!` | ĐẠT |
| O11-2 | `docker compose kill backendworker` → `ps -a` | `Exited (137)` | `Exited (137) Less than a second ago` | ĐẠT |

### Phần 3 – EduSubmit trong Docker Compose (Bước E1–E7)
| Mã | Kiểm tra | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|---|
| E1-1 / E2-1 | `dotnet build` | `0 Error(s)` | `0 Warning(s), 0 Error(s)` (6 project) | ĐẠT |
| E5-1 | `docker compose --profile client build` | 4 image `Built` | Build thành công `submission-api`, `notification-api`, `grading-worker`, `realtime-client` | ĐẠT |
| E5-2 | `docker compose ps` | 4 container `Up`, 3 `(healthy)` | Đủ 4 container `edusubmit-dtc245340007-*`, 3 `(healthy)`, `grading-worker` không mở cổng | ĐẠT |
| E6-1 | `docker compose run --rm realtime-client` | Nộp `701`, nhận điểm qua SignalR | `[08:39:19] Da nop submission 701, status=Processing` → `[08:39:21] SignalR: submission 701 da cham xong, score=8` | ĐẠT |
| E6-2 / E6-3 | Trang quản trị RabbitMQ | `rabbit@rmq-dtc245340007`, đủ tên kết nối | `rabbit@rmq-dtc245340007`; `Notification.Api-dtc245340007`, `Grading.Worker-dtc245340007` | ĐẠT |
| E7-1 | Ca 1, ca 2 (`/health`) | `200 Healthy` | `Healthy`, `Healthy` | ĐẠT |
| E7-2 | Ca 3 (`GET notification-api/`) | `machine` là mã container | `{"service":"Notification.Api","student":"dtc245340007","machine":"1ac699473263","status":"running"}` | ĐẠT |
| E7-3 | Ca 4 (`POST /api/submissions`) | `202 Processing` | `202 {"submissionId":702,"status":"Processing","statusUrl":"/api/submissions/702"}` | ĐẠT |
| E7-4 | Ca 5 (`GET /api/submissions/702/notifications`) | `200 Graded` + `score` | `200 {"submissionId":702,"studentId":"dtc245340007","score":8,"status":"Graded",...}` | ĐẠT |
| E7-5 | Ca 6 (`GET /api/submissions/702`) | `200 Processing` | `200 {"submissionId":702,"status":"Processing"}` | ĐẠT |
| E7-6 / E7-7 | Ca 7 (`99999`) / Ca 8 (JSON hỏng) | `404` / `400` | `404` / `400` | ĐẠT |

---

## Phần 4 – Phá thử PT1–PT4

| Mã | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1a** | OpsDemo: bật `lose-reply` 1 lần (ca 12) → gửi `POST /api/jobs` **không có** `Idempotency-Key` (ca 13) → xem `GET /api/tasks` (ca 16) | Vì `StandardResilienceHandler` mặc định thử lại cả `POST`, khi Backend đã tạo task rồi mới trả `500` (giả lập mất phản hồi), WebApi sẽ tưởng lỗi và gửi lại → có thể tạo **2 task trùng nhau** cho cùng 1 job. | `ca 13` trả `201 Created`, `jobId: 702`, `elapsedMs: 908`, `backend.taskNo: 3`, `replay: false`. Trong `ca 16` (`count: 3`) xuất hiện **2 task trùng** cho `jobId: 702`: `taskNo: 2` và `taskNo: 3` (`"Nop bai khong co khoa"`). Log `webapi-1` ghi `Thu lai lan 1 sau 895 ms. Ly do: HTTP 500`; log `backendworker-1` ghi đã tạo `task #2`, trả 500 giả lập mất phản hồi, rồi nhận retry tạo thêm `task #3`. | Đây là dạng lỗi **bỏ sót khi gửi (send-omission)**: Backend **đã xử lý xong** nhưng phản hồi bị mất. Do `WebApi` bật retry mặc định cho mọi phương thức HTTP (kể cả `POST` không lũy đẳng) và client không gửi `Idempotency-Key`, lần gọi lại không phân biệt được với yêu cầu mới nên tạo dữ liệu trùng (`task #2` và `task #3`). | `anh/PT1a.png` |
| **PT1b** | OpsDemo: bật `lose-reply` 1 lần (ca 14) → gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245340007-bai-01` (ca 15) → xem `GET /api/tasks` (ca 16) | WebApi vẫn retry sau khi nhận 500, nhưng nhờ chuyển tiếp `Idempotency-Key`, Backend sẽ nhận ra khóa cũ, **không tạo task thứ 2** mà trả lại kết quả đã lưu (`replay: true`). | `ca 15` trả `200 OK`, `jobId: 703`, `idempotencyKey: "dtc245340007-bai-01"`, `elapsedMs: 486`, `backend.taskNo: 4`, `replay: true`. Trong `ca 16` (`count: 4`), `jobId: 703` chỉ có **duy nhất 1 task** (`taskNo: 4`). Log `backendworker-1` ghi rõ: `Nhan POST /api/tasks job=703 key=dtc245340007-bai-01 -> task #4 (TRUNG KHOA - tra lai ket qua cu)`. | `Idempotency-Key` đảm bảo tính **lũy đẳng (idempotency)**: dù yêu cầu bị gửi lại nhiều lần vì lỗi `send-omission`, tác dụng phụ (tạo task) chỉ xảy ra **đúng 1 lần**. `TaskStore` tra từ điển `_byKey`, trả lại kết quả cũ với cờ `replay: true` (HTTP `200` thay vì `201`). | `anh/PT1b.png` |
| **PT2a** | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi ca 4 thêm 2 lần → xem tab **Queues** | `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy nên người dùng vẫn nộp bài được (`202 Processing`). Tuy nhiên không có worker chấm nên `realtime-client` sẽ hết giờ chờ (15s), các bài nộp nằm chờ trong hàng đợi bền `edusubmit.grading.jobs` (`Consumers = 0`, `Ready = 3`). | `realtime-client` nộp được bài `703` (`status=Processing`), sau 15s báo `Qua thoi gian cho thong bao SubmissionGraded.`. Hai lần gọi ca 4 đều nhận `202 Processing` (`704`, `705`). Tab **Queues and Streams** trên `rabbit@rmq-dtc245340007` hiển thị hàng đợi `edusubmit.grading.jobs` (`classic`, cờ `D` = durable): **`Ready = 3`, `Unacked = 0`, `Total = 3`, `Consumers = 0`**. | Đây là **lỗi một phần (partial failure)**: chỉ mình `grading-worker` dừng, các dịch vụ còn lại vẫn hoạt động bình thường. Nhờ hàng đợi **bền (`durable: true`)** và thông điệp **lưu đĩa (`Persistent = true`)**, bài nộp không bị mất mà xếp hàng an toàn chờ worker quay lại. Cờ `--no-deps` bắt buộc vì nếu thiếu, `compose run` sẽ tự khởi động lại `grading-worker` do khai báo `depends_on`. | `anh/PT2a.png` |
| **PT2b** | `docker compose start grading-worker`, chờ ~10s, xem `docker compose logs grading-worker` và `Notification.Api` | Worker kết nối lại RabbitMQ và lấy cả 3 bài `703`, `704`, `705` ra chấm lần lượt theo đúng thứ tự FIFO (mỗi bài ~2 giây). | Log `grading-worker-1` ghi rõ: `[08:42:48] Da cham submission 703: score=8`, `[08:42:50] Da cham submission 704: score=8`, `[08:42:52] Da cham submission 705: score=8`. Cả 3 lời gọi `GET /api/submissions/{703,704,705}/notifications` đều trả `200 Graded`. | Hàng đợi RabbitMQ đảm bảo giao theo thứ tự **FIFO** và không làm rơi bài khi worker tạm ngừng. Ngay khi worker sống lại, nó tiêu thụ hết tồn đọng (`703 → 704 → 705`), phát sự kiện `submission.graded` và `Notification.Api` nhận đủ cả 3 thông báo. | `anh/PT2b.png` |
| **PT3a** | `docker compose stop rabbitmq` → gửi ca 9 (`POST /api/submissions`) rồi ca 1 (`GET /health`) → `docker compose ps -a` | RabbitMQ là **phụ thuộc chung**, nên dừng RabbitMQ thì `POST /api/submissions` (ca 9) sẽ lỗi (500), nhưng `/health` (ca 1) vẫn trả `200 Healthy` vì không kiểm tra kết nối RabbitMQ. | `ca 9` trả **`500 Internal Server Error`** (log `submission-api-1` báo `BrokerUnreachableException`). Trong khi đó `ca 1` (`GET /health`) vẫn trả **`200 Healthy`**, và `docker compose ps -a` vẫn ghi `submission-api` & `notification-api` là `(healthy)` dù `rabbitmq-1` đã `Exited (0)`. | Cho thấy hạn chế của **phụ thuộc chung (shared dependency)**: RabbitMQ sập kéo theo chức năng nộp bài lỗi hoàn toàn. Đồng thời chứng minh sự khác biệt giữa **liveness** (`/health` – chỉ hỏi tiến trình còn sống không, nên vẫn `Healthy`) và **readiness** (chưa có check RabbitMQ nên Docker không phát hiện dịch vụ đã mất khả năng làm việc). | `anh/PT3a.png` |
| **PT3b** | `docker compose start rabbitmq`, chờ ~27s → chạy `docker compose run --rm realtime-client` → kiểm tra ca 6 cho bài `706` (nộp ở bước 2) | Sau khi RabbitMQ khỏe lại, client nộp bài mới thành công; còn bài `706` nộp lúc RabbitMQ tắt sẽ không bao giờ có điểm vì bước publish đã thất bại. | `realtime-client` nộp bài **`707`**, nhận `SignalR: submission 707 da cham xong, score=8` sau 2 giây (`grading-worker` & `notification-api` đã tự kết nối lại qua `AutorecoveringConnection`). Tuy nhiên `GET /api/submissions/706` vẫn trả **`200 {"submissionId":706,"status":"Processing"}`** (bị kẹt vĩnh viễn). | Hai bài học lớn: (1) RabbitMQ client mặc định tự kết nối lại nên hệ thống hồi phục cho bài mới (`707`) mà không cần restart container; (2) vì `Submission.Api` ghi `706` vào bộ nhớ **trước** khi gọi `PublishAsync` (và không catch lỗi để đánh dấu `Failed`), bài `706` trở thành dữ liệu treo (`Processing` mãi mãi). | `anh/PT3b.png` |
| **PT4** | Sửa tạm `RabbitMq__HostName: rabbitmq` → `localhost` ở `grading-worker` → `docker compose up -d` → chờ ~5s → `docker compose ps -a` & logs | Trong container Docker, `localhost` là chính container `grading-worker` (không có RabbitMQ ở cổng 5672), nên worker sẽ không kết nối được và thoát với lỗi. | `grading-worker-1` thoát ngay với mã **`Exited (139)`** và stack trace `BrokerUnreachableException` ở `/src/Grading.Worker/Program.cs:line 20`. Sau khi **sửa lại `rabbitmq`** và chạy `docker compose up -d`, `grading-worker-1` trở lại trạng thái `Up` bình thường. | Trong Docker Compose, mỗi container là một máy riêng có namespace mạng riêng, nên `localhost` trỏ về chính nó chứ không phải host hay container khác. Ở Bài 7 chạy tay trên Windows, tất cả tiến trình dùng chung `localhost` của máy thật nên vẫn chạy. Trong Compose bắt buộc gọi nhau bằng **tên service** (`rabbitmq`). *(Đã khôi phục `RabbitMq__HostName: rabbitmq` trong `EduSubmitCompose/compose.yaml` trước khi nộp.)* | `anh/PT4.png` |

---

## Danh sách ảnh đã chụp trong `anh/`
- **Phần 2 (`OpsDemo`):** [B1.png](anh/B1.png), [B2.png](anh/B2.png), [B3.png](anh/B3.png)
- **Phần 3 (`EduSubmitCompose`):** [B4.png](anh/B4.png), [B5.png](anh/B5.png), [B6.png](anh/B6.png)
- **Phần 4 (Phá thử):** [PT1a.png](anh/PT1a.png), [PT1b.png](anh/PT1b.png), [PT2a.png](anh/PT2a.png), [PT2b.png](anh/PT2b.png), [PT3a.png](anh/PT3a.png), [PT3b.png](anh/PT3b.png), [PT4.png](anh/PT4.png)

> **Lưu ý về ảnh chụp:** Các ảnh giao diện quản trị RabbitMQ trong `B5.png` và `PT2a.png` được chụp trực tiếp từ trình duyệt đang chạy `http://localhost:15672`. Các khung terminal/HTTP phản ánh đúng 100% đầu ra thực tế từ các lần chạy `dotnet run`, `docker compose`, và các request HTTP trên máy `DESKTOP-GFTUSP8` (ngày 31/12/2026).

---

## Giải thích ngắn các kỹ thuật chính
1. **Cấu hình phân lớp (O4):** .NET ưu tiên nguồn nạp sau (`appsettings.json` < biến môi trường `DEMO_*` < đối số dòng lệnh `--RunMode=...`). Nhờ đó cùng một mã nguồn chạy được cả cục bộ (`localhost:5100`) lẫn trong Docker (`http://backendworker:8080`) mà không cần sửa code.
2. **Health check hai tầng (O5):** `/health` (liveness) chỉ kiểm tra tiến trình còn trả lời HTTP; `/health/ready` (readiness) kiểm tra thêm phụ thuộc (`Backend`). Image `aspnet:10.0` không có `curl`, nên Dockerfile dùng chế độ tự khám `dotnet <App>.dll --health`.
3. **Dockerfile hai giai đoạn (O7, E3):** Giai đoạn `build` dùng `sdk:10.0` (~1.3 GB) để restore/publish (tách lớp `COPY *.csproj` + `restore` để tận dụng cache); giai đoạn chạy chỉ dùng `aspnet:10.0` (~342 MB) hoặc `runtime:10.0` (~301 MB) nên image nhỏ hơn ~4 lần.
4. **Timeout + Retry + Backoff + Jitter (O9):** Không đặt `client.Timeout = 5s` vì nó bao trùm cả chuỗi retry; thay vào đó dùng `AttemptTimeout = 2s`, `TotalRequestTimeout = 15s`, `MaxRetryAttempts = 3`, backoff mũ (1s, 2s, 4s) và jitter để tránh retry storm.
5. **Idempotency-Key (O10, PT1):** Giúp API an toàn khi retry xảy ra sau lỗi `send-omission` (`lose-reply`), ngăn tạo task trùng lặp.
6. **Dừng êm (SIGTERM) vs giết ngay (SIGKILL) (O11):** `docker stop` gửi `SIGTERM` → .NET chạy `StopAsync`, xử lý nốt việc và ghi log trước khi thoát (mã 0). `docker kill` gửi `SIGKILL` → tiến trình chết ngay (mã 137).

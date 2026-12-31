# Bài 8: Vận hành hệ thống phân tán với Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452` (4 số cuối: `0452`, mã job / bài nộp đầu tiên: `45201`)
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán (PI 8.2 – 8.3)

---

## 1. Cấu trúc thư mục `Bai8/`

```text
Bai8/
├── OpsDemo/                              # Phần 2: WebApi (:5000) gọi BackendWorker (:5100) + 8 kỹ thuật vận hành
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                              # MSSV=dtc245200452
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 18 ca kiểm thử
│   └── src/
│       ├── Shared/StudentInfo.cs         # Mssv = "dtc245200452"
│       ├── WebApi/                       # Program.cs (O10), Dockerfile, appsettings.json, launchSettings.json
│       └── BackendWorker/                # Program.cs (O6), Dockerfile, appsettings.json, launchSettings.json
├── EduSubmitCompose/                     # Phần 3 + Phần 5: EduSubmit trong Docker Compose + BT3 & BT4
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                      # rabbitmq + submission-api + notification-api + grading-worker + analytics-worker + realtime-client
│   ├── .env                              # MSSV=dtc245200452
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 9 ca kiểm thử
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Submission.RealtimeClient.Dockerfile
│   │   └── Analytics.Worker.Dockerfile   # BT4
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/
│       ├── Notification.Api/
│       ├── Grading.Worker/
│       ├── Submission.RealtimeClient/
│       └── Analytics.Worker/
├── anh/                                  # B1..B7, PT1a..PT4
└── README.md
```

---

## 2. Ảnh minh chứng (B1–B7, PT1a–PT4)

| Ảnh | Bước | Nội dung minh chứng | Trạng thái |
| :--- | :--- | :--- | :--- |
| ![B1](anh/B1.png) | O3 | 2 terminal đang `dotnet run` (`BackendWorker`, `WebApi`) + phản hồi ca 4 (`200`, `"student":"dtc245200452"`) | Đã chụp |
| ![B2](anh/B2.png) | O8 | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200452-...` + phản hồi ca 3 có `"runMode":"docker-compose"` | Đã chụp |
| ![B3](anh/B3.png) | O9 | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200452]` | Đã chụp |
| ![B4](anh/B4.png) | E5 | `docker compose ps` thấy các container `edusubmit-dtc245200452-...`, 3 `(healthy)` và cột `PORTS` | Đã chụp |
| ![B5](anh/B5.png) | E6 | Terminal `docker compose run --rm realtime-client` nhận điểm `score=8` + trình duyệt tab `Connections` mang MSSV, góc phải `rabbit@rmq-dtc245200452` | Đã chụp |
| ![B6](anh/B6.png) | E7 | `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200452"`) bên phải | Đã chụp |
| ![PT1a](anh/PT1a.png) | PT1 | Phản hồi ca 13 (POST không có `Idempotency-Key`) và danh sách task ở ca 16 (bị trùng 2 task) | Đã chụp |
| ![PT1b](anh/PT1b.png) | PT1 | Phản hồi ca 15 (POST có `Idempotency-Key`) và danh sách task ở ca 16 (chỉ có 1 task) | Đã chụp |
| ![PT2a](anh/PT2a.png) | PT2 | Terminal `realtime-client` quá giờ + tab `Queues` hàng `edusubmit.grading.jobs` (`Ready=3`, `Consumers=0`) | Đã chụp |
| ![PT2b](anh/PT2b.png) | PT2 | Log `grading-worker` sau khi `start` lại (chấm bù lần lượt 3 bài kèm giờ) | Đã chụp |
| ![PT3a](anh/PT3a.png) | PT3 | Phản hồi ca 9, ca 1 (`200 Healthy`) và bảng `docker compose ps` khi dừng `rabbitmq` | Đã chụp |
| ![PT3b](anh/PT3b.png) | PT3 | Nộp bài mới thành công sau khi bật lại `rabbitmq` | Đã chụp |
| ![PT4](anh/PT4.png) | PT4 | Dòng tạm `RabbitMq__HostName: localhost` trong `compose.yaml` + `docker compose ps -a` + log lỗi `grading-worker` | Đã chụp |
| ![B7](anh/B7.png) | Phần 5 | Minh chứng BT3 (`503` + `Failed` + log retry) & BT4 (`Analytics.Worker` + Bindings `edusubmit.analytics.submission-events`) | Đã chụp |

---

## 3. Bảng kết quả kiểm thử Phần 1–3 (`P0`, `O1–O11`, `E1–E7`)

| Nhóm | Mã ca | Thao tác | Mong đợi | Thực tế ghi nhận trên máy | Kết quả |
| :--- | :--- | :--- | :--- | :--- | :--- |
| Chuẩn bị | `P0-1` | Kiểm tra `.NET 10`, `Docker`, 4 base image | `.NET 10.0.x`, Docker Server chạy, đủ 4 image | `.NET 10.0.403`, Docker `25.0.3`, đủ `sdk:10.0` (911MB), `aspnet:10.0` (230MB), `runtime:10.0` (203MB), `rabbitmq:3-management` (252MB) | Đạt |
| OpsDemo | `O1–O7` | Tạo `OpsDemo.slnx`, `StudentInfo.cs` (`dtc245200452`), `WebApi`, `BackendWorker`, 2 Dockerfile 2 giai đoạn | `dotnet build` 0 lỗi | `0 Warning(s), 0 Error(s)` | Đạt |
| OpsDemo | `O8-1..4` | `docker compose up -d --build`, `docker compose ps`, gửi ca 1–4 | `backendworker` Healthy rồi `webapi` Started; cả 2 `(healthy)`; `runMode="docker-compose"`, `backendUrl="http://backendworker:8080"`, 2 mã container khác nhau | `opsdemo-dtc245200452-backendworker-1` (`5ed2537f4628`) và `opsdemo-dtc245200452-webapi-1` (`37a724d5a9a5`) đều `(healthy)`; ca 3 trả `"runMode":"docker-compose"`; ca 4 `200` sau `59 ms` | Đạt |
| OpsDemo | `O9-1..5` | Gửi ca 5→6 (`fail x2`), ca 7→8 (`slow 3000ms x1`), ca 9→10 (`fail x10`), ca 11 (`DELETE /admin/fault`) | Ca 6 `200` sau >1s + log 2 lần retry; ca 8 `200` sau ~3s (`TimeoutRejectedException`); ca 10 `503` sau 4 lần thử; ca 11 `204` | Ca 6 `200` (`2392 ms`, retry `874 ms`, `1502 ms`); ca 8 `200` (`3195 ms`, retry `1165 ms` lý do `TimeoutRejectedException`); ca 10 `503` (`5285 ms`, retry `557/879/3839 ms`); ca 11 `204` | Đạt |
| OpsDemo | `O10-1..3` | Gửi ca 18 (POST bình thường), ca 16 (GET tasks), ca 17 (JSON hỏng) | Ca 18 `201`, `jobId=45201`; ca 16 thấy task `done:true`; ca 17 `400` | Ca 18 `201`, `jobId=45201`, `taskNo=1` (`12 ms`); ca 16 có `taskNo=1`, `"done":true`; ca 17 `400` | Đạt |
| OpsDemo | `O11-1..4` | `stop backendworker` + `logs`; `kill backendworker` + `ps -a`; `docker images` | `stop` có log `SIGTERM ... Tam biet!`; `kill` ra `Exited (137)`; image ~230–340 MB | `stop` in `[dtc245200452] Worker dang dung (SIGTERM)... xu ly not 3 task, da xu ly 4 task. Tam biet!`; `kill` ra `Exited (137)`; image `webapi` `231MB`, `backendworker` `230MB` | Đạt |
| EduSubmit | `E1–E5` | Chép code Bài 7, bỏ `"Urls"` trong `appsettings.json` để dùng cổng `8080` trong Docker, thêm `/health`, 4 Dockerfile, `compose.yaml`, build & `up -d` | `dotnet build` 0 lỗi; 4 container `Up`, 3 `(healthy)` | `0 Warning(s), 0 Error(s)`; `rabbitmq`, `submission-api`, `notification-api` đều `(healthy)`, `grading-worker` `Up` | Đạt |
| EduSubmit | `E6-1..3` | `docker compose run --rm realtime-client` + kiểm tra RabbitMQ Management | Nhận `score=8` cho bài `45201`; node `rabbit@rmq-dtc245200452`; Connections mang MSSV | `[dtc245200452] [08:42:20] SignalR: submission 45201 da cham xong, score=8`; node `rabbit@rmq-dtc245200452`; Connections có `Notification.Api-dtc245200452`, `Grading.Worker-dtc245200452` | Đạt |
| EduSubmit | `E7-1..7` | Gửi ca 1–8 trong `requests.http` | Ca 1, 2 `200 Healthy`; ca 3 có mã container; ca 4 `202` (`45202`); ca 5 `200 Graded` (`score=8`); ca 6 `200 Processing`; ca 7 `404`; ca 8 `400` | Ca 3 `"machine":"1448c1b57f9a"`; ca 4 `202` (`45202`); ca 5 `200 Graded` (`score=8`); ca 6 `200 Processing`; ca 7 `404`; ca 8 `400` | Đạt |

---

## 4. Phần 4 – Phá thử PT1–PT4 (Dự đoán → Kết quả thật → Giải thích)

| Mã | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (số liệu, mã job/bài nộp, container) | Tự giải thích (liên hệ các khái niệm) | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | **OpsDemo**: Ca 12 (`lose-reply` x1) → Ca 13 (POST không có `Idempotency-Key`) → Ca 16; sau đó Ca 14 (`lose-reply` x1) → Ca 15 (POST có `Idempotency-Key: dtc245200452-bai-01`) → Ca 16 | **PT1a (không khóa):** Backend tạo task xong nhưng trả `500` giả lập mất phản hồi; `WebApi` tự retry POST nên Backend nhận lần 2 và tạo **2 task trùng** cho cùng 1 `jobId`. **PT1b (có khóa):** `WebApi` vẫn retry kèm cùng `Idempotency-Key`, Backend phát hiện trùng khóa nên trả lại kết quả cũ (`replay: true`, `200`), chỉ tạo **đúng 1 task**. | **PT1a (`jobId=45202`, không khóa):** Backend tạo `task #2` rồi trả `500`; `WebApi` log `Thu lai lan 1 sau 1024 ms. Ly do: HTTP 500` và gửi lại → Backend tạo tiếp `task #3`. Phản hồi ca 13: `201`, `elapsedMs=1028`, `replay=false`. Ca 16: `jobId=45202` xuất hiện **2 lần** (`taskNo: 2` và `taskNo: 3`).<br>**PT1b (`jobId=45203`, có khóa `dtc245200452-bai-01`):** Backend tạo `task #4` rồi trả `500`; `WebApi` retry sau `761 ms` → Backend log `TRUNG KHOA - tra lai ket qua cu`. Phản hồi ca 15: `200`, `elapsedMs=767`, `replay=true`. Ca 16: `jobId=45203` chỉ có **đúng 1 task** (`taskNo: 4`). | Đây là dạng **lỗi bỏ sót khi gửi (*send-omission*)** trong 5 dạng lỗi hệ phân tán: máy chủ đã xử lý xong nhưng phản hồi bị mất trên đường về. Vì `StandardResilienceHandler` mặc định **retry cả yêu cầu `POST`**, nếu thao tác không **lũy đẳng (*idempotent*)** thì retry sẽ gây tạo trùng dữ liệu (`jobId=45202` bị 2 task). Header **`Idempotency-Key`** giúp Backend nhận ra yêu cầu gửi lại là cùng một thao tác nghiệp vụ, trả về kết quả cũ mà không tạo bản ghi mới, biến `POST` thành an toàn khi retry. | ![PT1a](anh/PT1a.png) ![PT1b](anh/PT1b.png) |
| **PT2** | **EduSubmit**: `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi ca 4 thêm 2 lần → xem tab `Queues` → `docker compose start grading-worker` → xem log worker | `Submission.Api`, `Notification.Api`, `RabbitMQ` vẫn sống nên người dùng vẫn nộp bài nhận `202 Processing`, nhưng `realtime-client` chờ 15s sẽ quá giờ. Cả 3 bài nộp sẽ không mất mà xếp hàng trong hàng đợi bền `edusubmit.grading.jobs` (`Ready=3, Consumers=0`). Khi bật lại `grading-worker`, worker sẽ tự rút và chấm bù đủ 3 bài theo đúng thứ tự FIFO. | `realtime-client` nộp bài `45203` (`Processing`) rồi sau 15s in `Qua thoi gian cho thong bao SubmissionGraded.` Gửi ca 4 thêm 2 lần trả `202` cho `45204` và `45205`. Kiểm tra RabbitMQ hàng đợi `edusubmit.grading.jobs`: `ready=3`, `consumers=0`, `durable=True`. Khi `docker compose start grading-worker`, log worker chấm bù đúng thứ tự từng 2 giây: `[08:43:22] submission 45203 (score=8)` → `[08:43:24] submission 45204 (score=8)` → `[08:43:26] submission 45205 (score=8)`. | Minh họa rõ **"lỗi một phần" (*partial failure*)**: `grading-worker` ngừng hoạt động nhưng `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy bình thường, người dùng vẫn nộp được bài (chỉ bị chậm có điểm). Bài nộp **không bị mất** vì `edusubmit.grading.jobs` là **hàng đợi bền (*durable queue*)** và thông điệp có `Persistent = true`, lưu lại chờ worker quay lại xử lý theo thứ tự **FIFO**. Cần cờ `--no-deps` khi chạy `realtime-client` vì `depends_on` mặc định sẽ tự bật lại `grading-worker`. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| **PT3** | **EduSubmit**: `docker compose stop rabbitmq` → gửi ca 9 (POST nộp bài) và ca 1 (`GET /health`) → `docker compose ps` → `docker compose start rabbitmq` (chờ ~25s) → nộp bài mới → gửi ca 6 với mã bài nộp lúc RabbitMQ tắt | RabbitMQ là phụ thuộc chung nên khi dừng, ca 9 (`POST /api/submissions`) sẽ lỗi `500` vì không kết nối được broker, nhưng ca 1 (`GET /health`) vẫn trả `200 Healthy` (do chỉ kiểm tra tiến trình). Bật lại RabbitMQ thì các dịch vụ .NET tự phục hồi kết nối và nộp bài mới chấm bình thường; riêng bài nộp lúc RabbitMQ tắt vẫn kẹt ở `Processing`. | Khi dừng `edusubmit-dtc245200452-rabbitmq-1` (`Exited (0)`): ca 9 (tạo bài `45206`) trả **HTTP 500**; ca 1 (`GET /health`) vẫn trả **HTTP 200 `Healthy`**; `docker compose ps` cho thấy `submission-api` và `notification-api` vẫn `Up (healthy)`, `grading-worker` vẫn `Up`. Sau khi `start rabbitmq` (~25s): nộp bài mới `45207` qua `realtime-client` nhận `score=8` sau ~2s (RabbitMQ.Client tự kết nối lại). Gửi ca 6 cho bài cũ `45206`: vẫn trả `200 {"submissionId":45206,"status":"Processing"}`. | RabbitMQ là **phụ thuộc chung** của toàn hệ thống. Endpoint `/health` chỉ kiểm tra **liveness** ("tiến trình web còn sống không?"), **không** kiểm tra phụ thuộc RabbitMQ, nên container vẫn báo `(healthy)` dù không làm việc được. Khi RabbitMQ lên lại, `RabbitMQ.Client` có cơ chế tự khôi phục kết nối nên luồng mới chạy lại bình thường. Tuy nhiên bài `45206` đã được lưu vào `SubmissionStore` trước khi gọi RabbitMQ và không có khối `catch`, nên bị kẹt vĩnh viễn ở `Processing` (đã khắc phục ở BT3). | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| **PT4** | **EduSubmit**: sửa tạm `RabbitMq__HostName: localhost` trong khối `grading-worker` của `compose.yaml` → `docker compose up -d` → chờ 5s xem `ps -a` và `logs grading-worker` → sửa lại `rabbitmq` và `up -d` | `grading-worker` sẽ thoát ngay vì lỗi không kết nối được `localhost:5672` (`Connection refused`), do trong container `localhost` trỏ về chính container `grading-worker` chứ không phải `rabbitmq`. Sửa lại `rabbitmq` sẽ chạy `Up` bình thường. | `docker compose up -d` chỉ tạo lại `edusubmit-dtc245200452-grading-worker-1`. Sau 5s, `ps -a` ghi `edusubmit-dtc245200452-grading-worker-1 Exited (139)`. Log worker báo `SocketException (111): Connection refused` tại `Grading.Worker/Program.cs:line 16`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, `grading-worker` trở lại `Up` bình thường. | Trong Docker, mỗi container có không gian mạng riêng nên **`localhost` là chính container đó** — bên trong `grading-worker` không có RabbitMQ chạy ở cổng `5672`. Ở **Bài 7**, tất cả tiến trình chạy trực tiếp trên máy thật và RabbitMQ ánh xạ cổng `-p 5672:5672` ra máy thật nên `localhost:5672` kết nối được. Trong Docker Compose, các container phải gọi nhau bằng **tên service** (`rabbitmq`) qua DNS nội bộ của mạng Compose. | ![PT4](anh/PT4.png) |

---

## 5. Phần 5 – Bài tập cộng điểm (+0,5đ): BT3 & BT4

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt
1. **`Grading.Worker` retry kết nối RabbitMQ (`src/Grading.Worker/Program.cs`):**
   - Bổ sung `ConnectWithRetryAsync` thử kết nối tối đa 4 lần thử lại với độ trễ tăng dần theo cấp số nhân `1, 2, 4, 8` giây cộng nhiễu ngẫu nhiên (`Random.Shared.Next(0, 500)` ms), ghi log rõ từng lần thử lại.
2. **Tự khởi động lại trong `compose.yaml`:**
   - Bổ sung `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker`, `analytics-worker` để Docker tự khởi động lại nếu container thoát vì lỗi.
3. **`Submission.Api` bắt lỗi gửi job (`src/Submission.Api/Program.cs`, `Messages.cs`):**
   - Thêm hằng `SubmissionStatuses.Failed = "Failed"` và `SubmissionStore.MarkFailed(submissionId)`.
   - Bọc `PublishSubmissionAsync` trong `try/catch`: nếu RabbitMQ tắt/không kết nối được, đánh dấu bài nộp là `Failed` và trả **HTTP 503** (`Results.Problem`) kèm lý do rõ ràng.
4. **Kết quả kiểm thử thực tế:**
   - Dừng `rabbitmq`, gọi `POST /api/submissions` (bài `45202`) → nhận **HTTP 503**: `"detail": "Submission 45202 da duoc danh dau Failed. Loi: BrokerUnreachableException - None of the specified endpoints were reachable"`.
   - Gọi `GET /api/submissions/45202` → nhận **HTTP 200**: `{"submissionId":45202,"status":"Failed"}` (không còn kẹt ở `Processing` như PT3).
   - Bật `grading-worker` trước `rabbitmq` → log in rõ retry tăng dần + jitter (`lan 1/4 ... 1490 ms`, `lan 2/4 ... 2146 ms`, `lan 3/4 ... 4340 ms`), Docker tự khởi động lại nhờ `restart: on-failure` và khi `rabbitmq` lên, `grading-worker` kết nối thành công (`Up`).

### BT4 – Thêm dịch vụ mới `Analytics.Worker` vào Docker Compose
1. Tạo `docker/Analytics.Worker.Dockerfile` (2 giai đoạn: `sdk:10.0` build, `runtime:10.0` chạy) từ khuôn của `Grading.Worker.Dockerfile`.
2. Thêm service `analytics-worker` (`image: edusubmit/analytics-worker:bai8`, `RabbitMq__HostName: rabbitmq`, `depends_on: rabbitmq (service_healthy)`, `restart: on-failure`) vào `compose.yaml` mà **không sửa logic chấm điểm của `Grading.Worker`**.
3. **Kết quả kiểm thử thực tế:**
   - `docker compose ps`: đủ 5 container `Up` (`rabbitmq`, `submission-api`, `notification-api` đều `(healthy)`, kèm `grading-worker` và `analytics-worker`).
   - Kiểm tra Bindings trên exchange `edusubmit.submission.events`: có đủ 3 binding:
     - `edusubmit.notifications.submission-graded` (`submission.graded`)
     - `edusubmit.analytics.submission-events` (`submission.received`)
     - `edusubmit.analytics.submission-events` (`submission.graded`)
   - Khi chạy `realtime-client` nộp bài `45201`, log `analytics-worker` ghi nhận đủ cả 2 sự kiện: `Thong ke: da nhan 1 bai, da cham 0 bai` → `Thong ke: da nhan 1 bai, da cham 1 bai`.

# BÀI 8 – VẬN HÀNH HỆ THỐNG PHÂN TÁN (DOCKER COMPOSE, QUAN SÁT & XỬ LÝ LỖI)

## 1. Thông tin sinh viên

- **Họ tên:** Ma Thị Uyên
- **MSSV:** `dtc245200424` (4 số cuối: `0424` → mã job / mã bài nộp bắt đầu từ `42401`)
- **Môn học:** Phát triển ứng dụng phân tán – PI 8.2, 8.3
- **Môi trường chạy thực tế:** `.NET 10.0.403`, Docker Desktop `4.103.0` (Docker Engine `29.10.2`), Windows PowerShell

---

## 2. Cấu trúc thư mục

```text
Bai8\
├── OpsDemo\
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                          (MSSV=dtc245200424)
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                 (18 ca kiểm thử)
│   └── src\
│       ├── Shared\StudentInfo.cs     (dùng chung MSSV cho 2 project)
│       ├── WebApi\                   (Program.cs bản O10, WebApi.csproj, appsettings.json, Dockerfile, Properties\launchSettings.json)
│       └── BackendWorker\            (Program.cs bản O6, BackendWorker.csproj, appsettings.json, Dockerfile, Properties\launchSettings.json)
├── EduSubmitCompose\
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml
│   ├── .env                          (MSSV=dtc245200424)
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                 (9 ca kiểm thử)
│   ├── docker\
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src\
│       ├── EduSubmit.Contracts\
│       ├── Submission.Api\           (đã thêm --health, /health, tên máy)
│       ├── Notification.Api\         (đã thêm --health, /health, machine)
│       ├── Grading.Worker\
│       └── Submission.RealtimeClient\
├── anh\                              (B1.png – B6.png, PT1a.png – PT4.png – sinh viên tự chụp và đặt vào đây)
└── README.md
```

> **Lưu ý về cổng khi chạy kiểm thử tự động:** Trên máy hiện có sẵn tiến trình `Server.exe` (PID `12340`, cổng `5000`) và container `rabbitmq` cũ (cổng `5672`/`15672`). Để không ảnh hưởng các tiến trình này, các ca kiểm thử Docker Compose bên dưới được chạy bằng tệp override cổng tạm ở ngoài repo (`15000:8080`, `15100:8080` cho OpsDemo; `15200:8080`, `15300:8080`, `25672:5672`, `25673:15672` cho EduSubmitCompose). Hai tệp `OpsDemo/compose.yaml` và `EduSubmitCompose/compose.yaml` nộp bài vẫn giữ nguyên cổng chuẩn theo hướng dẫn (`5000`, `5100`, `5200`, `5300`, `5672`, `15672`). Khi chụp ảnh `B1`–`B6`, `PT1a`–`PT4`, hãy tắt hai tiến trình cũ đó (nếu không còn dùng) rồi chạy đúng lệnh trong tài liệu.

---

## 3. Kết quả thực hiện Phần 2 – OpsDemo (PI 8.2)

### 3.1. Kích thước image (Dockerfile hai giai đoạn)

| Image | Dung lượng |
|---|---|
| `mcr.microsoft.com/dotnet/sdk:10.0` | `1.3GB` |
| `mcr.microsoft.com/dotnet/aspnet:10.0` | `342MB` |
| `mcr.microsoft.com/dotnet/runtime:10.0` | `301MB` |
| `rabbitmq:3-management` | `392MB` |
| `opsdemo-dtc245200424-webapi:latest` | `343MB` |
| `opsdemo-dtc245200424-backendworker:latest` | `342MB` |

### 3.2. Các ca kiểm tra chính (O8–O11)

- **O8-1 & O8-2 (`docker compose ps`):** `opsdemo-dtc245200424-backendworker-1` (`6333b0cc465f`) đạt `(healthy)` trước, sau đó `opsdemo-dtc245200424-webapi-1` (`a2af32b3febc`) mới khởi động và đạt `(healthy)`.
- **O8-3 (`GET /api/config`):** `{"student":"dtc245200424","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"a2af32b3febc"}`.
- **O8-4 (`GET /api/status`):** `webapi="a2af32b3febc"`, `backend="6333b0cc465f"` (hai mã container 12 ký tự khác nhau), `processId=1`, `calls=1`, `elapsedMs=211`.
- **O9-1 (bật `fail x2`, gửi `GET /api/status`):** vẫn trả `200` sau `1750 ms` (`Thu lai lan 1 sau 787 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 931 ms. Ly do: HTTP 503`), `calls=4`.
- **O9-3 (bật `slow x1, 3000ms`, gửi `GET /api/status`):** vẫn trả `200` sau `3332 ms` (`Thu lai lan 1 sau 1214 ms. Ly do: TimeoutRejectedException`), `calls=6`.
- **O9-4 (bật `fail x10`, gửi `GET /api/status`):** trả `503` sau `3071 ms` (`"Da thu toi da 4 lan trong 3071 ms. Loi cuoi: HttpRequestException"`), log đủ `Thu lai lan 1` (`760 ms`), `lan 2` (`979 ms`), `lan 3` (`1310 ms`).
- **O9-5 (`DELETE /admin/fault`):** `204 No Content`.
- **O10-1 (ca 18 – `POST /api/jobs` bình thường):** `201 Created`, `jobId=42401`, `taskNo=1`, `elapsedMs=46`.
- **O10-2 (ca 16 – `GET /api/tasks` sau 6 giây):** `count=1`, `taskNo=1`, `done=true`.
- **O10-3 (ca 17 – JSON hỏng):** `400 Bad Request`.
- **O11-1 (`docker compose stop backendworker` – `SIGTERM`):** in log dừng êm `[dtc245200424] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 4 task. Tam biet!`.
- **O11-2 (`docker compose kill backendworker` – `SIGKILL`):** `Exited (137)`.

---

## 4. Kết quả thực hiện Phần 3 – EduSubmitCompose (PI 8.3)

### 4.1. Kích thước image

| Image | Dung lượng |
|---|---|
| `edusubmit/submission-api:bai8` | `342MB` |
| `edusubmit/notification-api:bai8` | `342MB` |
| `edusubmit/grading-worker:bai8` | `302MB` |
| `edusubmit/realtime-client:bai8` | `303MB` |

### 4.2. Các ca kiểm tra chính (E5–E7)

- **E5-2 (`docker compose ps`):** 4 container `edusubmit-dtc245200424-*` đều `Up`; 3 container `(healthy)` (`rabbitmq`, `submission-api`, `notification-api`); `grading-worker` chỉ `Up` (không có HTTP healthcheck và không mở port ra máy thật).
- **E6-1 (`docker compose run --rm realtime-client`):**
  ```text
  [dtc245200424] Da ket noi SignalR: http://notification-api:8080/hubs/submissions
  [dtc245200424] [09:06:22] Da nop submission 42401, status=Processing
  [dtc245200424] Dang theo doi submission:42401, cho toi da 15 giay...
  [dtc245200424] [09:06:24] SignalR: submission 42401 da cham xong, score=8
  ```
- **E6-2 (RabbitMQ node):** `rabbit@rmq-dtc245200424`.
- **E6-3 (RabbitMQ Connections):** `Notification.Api-dtc245200424` và `Grading.Worker-dtc245200424`.
- **E7 (`requests.http` ca 1–8):**
  - Ca 1 (`GET /health` Submission.Api): `200 Healthy`
  - Ca 2 (`GET /health` Notification.Api): `200 Healthy`
  - Ca 3 (`GET /` Notification.Api): `{"service":"Notification.Api","student":"dtc245200424","machine":"bcb9104a9e83","status":"running"}`
  - Ca 4 (`POST /api/submissions`): `202`, `submissionId=42402`, `status="Processing"`
  - Ca 5 (`GET /api/submissions/42402/notifications` sau 3s): `200`, `studentId="dtc245200424"`, `score=8`, `status="Graded"`
  - Ca 6 (`GET /api/submissions/42402`): `200`, `status="Processing"` (đúng thiết kế Bài 7: kết quả chấm đi theo sự kiện sang Notification.Api)
  - Ca 7 (`GET /api/submissions/99999`): `404 Not Found`
  - Ca 8 (JSON hỏng): `400 Bad Request`

---

## 5. Phần 4 – Phá thử PT1–PT4

| Ca | Dự đoán (trước khi chạy) | Kết quả thực tế (số liệu thật) | Giải thích | Ảnh cần chụp |
|---|---|---|---|---|
| **PT1a** – OpsDemo: `lose-reply` x1, `POST /api/jobs` **không** có `Idempotency-Key` | Backend vẫn tạo task trước rồi mới trả 500 giả mất phản hồi; `WebApi` dùng `StandardResilienceHandler` sẽ tự retry `POST`, nên `jobId` có thể bị tạo thành **2 task trùng nhau** trong `TaskStore`. | `jobId=42402` (container Backend `6333b0cc465f`, WebApi `a2af32b3febc`): Backend ghi nhận `task #2` rồi giả mất phản hồi (`500`). Log `WebApi`: `Thu lai lan 1 sau 1003 ms. Ly do: HTTP 500`. Lần thử lại tạo thêm **`task #3`** cùng `jobId=42402`. Client nhận `HTTP 201` (`elapsedMs=1015`, `taskNo=3`, `replay=false`), còn `GET /api/tasks` có `count=3` (gồm `#1` của job `42401`, và **hai task `#2`, `#3` đều của job `42402`**). | Đây là dạng lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán: máy chủ đã xử lý xong nhưng phản hồi bị mất trên đường về. `AddStandardResilienceHandler` mặc định thử lại mọi phương thức kể cả `POST`, nên khi nhận `500`, `WebApi` gửi lại yêu cầu lần hai. Vì không có `Idempotency-Key` để nhận diện yêu cầu trùng, `BackendWorker` coi đó là yêu cầu mới và tạo task thứ hai → mất tính **lũy đẳng**. | `anh/PT1a.png` |
| **PT1b** – OpsDemo: `lose-reply` x1, `POST /api/jobs` **có** `Idempotency-Key: dtc245200424-bai-01` | Backend vẫn xử lý lần đầu và trả 500, `WebApi` retry kèm lại đúng header `Idempotency-Key`, nhưng Backend phát hiện trùng khóa nên **không tạo task mới** mà trả kết quả cũ. | `jobId=42403`, key `dtc245200424-bai-01`: Backend tạo `task #4` rồi giả trả `500`. Log `WebApi`: `Thu lai lan 1 sau 121 ms. Ly do: HTTP 500`. Lần gọi lại kèm cùng header được Backend ghi log: `Nhan POST /api/tasks job=42403 key=dtc245200424-bai-01 -> task #4 (TRUNG KHOA - tra lai ket qua cu)`. Client nhận `HTTP 200` (`elapsedMs=130`, `taskNo=4`, `replay=true`), và `GET /api/tasks` chỉ có **1 task duy nhất (`#4`)** cho `job 42403` (`count=4`). | Khi `WebApi` chuyển tiếp header `Idempotency-Key`, `TaskStore` dùng `_byKey` ánh xạ khóa sang kết quả đã lưu. Dù phản hồi lần đầu bị mất (send-omission) và `WebApi` thử lại `POST`, thao tác vẫn **lũy đẳng (idempotent)**: thực hiện nhiều lần với cùng khóa chỉ sinh ra đúng **1 task** và trả lại kết quả cũ (`replay: true`, HTTP `200`). | `anh/PT1b.png` |
| **PT2** – EduSubmit: dừng `grading-worker` | `Submission.Api`, `Notification.Api`, `RabbitMQ` vẫn chạy; người dùng vẫn nộp bài được (`202 Processing`) nhưng không nhận được điểm ngay. Các bài nộp sẽ nằm chờ an toàn trong hàng đợi bền `edusubmit.grading.jobs` và được chấm lần lượt khi bật lại worker. | Sau `stop grading-worker`: `realtime-client --no-deps` nộp bài `42403` → `status=Processing`, sau 15 giây báo `Qua thoi gian cho thong bao SubmissionGraded.` Nộp thêm `42404`, `42405`. RabbitMQ queue `edusubmit.grading.jobs` có `messages_ready=3`, `messages=3`, `consumers=0`, `durable=True`. Khi `start grading-worker`, worker chấm đúng thứ tự FIFO (mỗi bài 2 giây): `[09:06:59]` bài `42403` (`score=8`), `[09:07:01]` bài `42404` (`score=8`), `[09:07:03]` bài `42405` (`score=8`). `Notification.Api` nhận và đẩy SignalR đủ cả 3 sự kiện. | Đây là **lỗi một phần (partial failure)**: worker ngừng nhưng `submission-api`, `notification-api`, `rabbitmq` vẫn hoạt động nên người dùng vẫn nộp bài được, chỉ bị trễ kết quả chấm. Bài nộp **không bị mất** vì `edusubmit.grading.jobs` là **hàng đợi bền (`durable=True`)** và thông điệp đặt `Persistent = true`. Khi worker chạy lại, nó đọc hàng đợi theo thứ tự FIFO và chấm hết tồn đọng (`42403` → `42404` → `42405`). | `anh/PT2a.png`, `anh/PT2b.png` |
| **PT3** – EduSubmit: dừng `rabbitmq` | `Submission.Api` vẫn trả `/health` là `Healthy` (không kiểm tra RabbitMQ), nhưng `POST /api/submissions` (ca 9) sẽ lỗi `500` vì không kết nối được RabbitMQ. Sau khi bật lại RabbitMQ, các dịch vụ có thể tự kết nối lại và nộp bài mới bình thường. | Khi `rabbitmq` dừng: ca 9 (`POST /api/submissions`) trả **`HTTP 500`**; ca 1 (`GET /health` của `Submission.Api`) vẫn trả **`Healthy`**; `docker compose ps` chỉ còn `grading-worker` (`Up`), `notification-api` (`healthy`), `submission-api` (`healthy`). Bật lại `rabbitmq`, chờ ~28 giây rồi chạy `realtime-client`: nộp bài `42407` thành công lúc `[09:07:47]`, nhận điểm `score=8` lúc `[09:07:49]`. Kiểm tra bước 6 (ca 6 với mã `42406` nộp ở bước 2): trả `{"submissionId":42406,"status":"Processing"}` nhưng **không hề có log chấm** trong worker hay notification-api. | RabbitMQ là **phụ thuộc chung** của cả `Submission.Api`, `Grading.Worker`, `Notification.Api`. `/health` chỉ hỏi tiến trình web còn sống không (không hỏi kết nối RabbitMQ), nên container vẫn báo `healthy` dù nghiệp vụ nộp bài hỏng (`500`). Khi RabbitMQ chạy lại, `Grading.Worker` và `Notification.Api` tự kết nối lại nhờ cơ chế tự phục hồi (`AutorecoveringConnection` của `RabbitMQ.Client`), nên bài mới `42407` được xử lý bình thường. Riêng bài `42406` đã được lưu `Processing` trong `SubmissionStore` trước khi `PublishAsync` văng lỗi, nên bị kẹt `Processing` mãi mà không có job nào trong hàng đợi (vấn đề mà phần cộng điểm BT3 khắc phục). | `anh/PT3a.png`, `anh/PT3b.png` |
| **PT4** – EduSubmit: đặt `RabbitMq__HostName: localhost` cho `grading-worker` | Container `grading-worker` sẽ thoát lỗi ngay khi khởi động vì bên trong container, `localhost` là chính container worker chứ không phải container `rabbitmq`. | `edusubmit-dtc245200424-grading-worker-1` thoát với trạng thái **`Exited (139)`** sau vài giây. Log: `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` → `Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Trong khi đó `rabbitmq`, `submission-api`, `notification-api` vẫn `Up (healthy)`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq`, `grading-worker` chạy `Up` bình thường. | Trong mạng container, mỗi container có giao diện mạng và `localhost` (`127.0.0.1`) riêng. Ở Bài 7, cả worker lẫn RabbitMQ đều chạy trên máy thật nên `localhost:5672` có RabbitMQ đang nghe. Trong Docker Compose, các container phải gọi nhau bằng **tên service** (`rabbitmq`) để DNS nội bộ dịch sang đúng địa chỉ IP của container RabbitMQ. (Đã kiểm tra lại: `EduSubmitCompose/compose.yaml` giữ đúng `RabbitMq__HostName: rabbitmq`.) | `anh/PT4.png` |

---

## 6. Danh sách ảnh minh chứng cần chụp (thư mục `anh/`)

Theo yêu cầu đề bài, ảnh nộp phải chụp cửa sổ màn hình/VS Code/trình duyệt có thấy đồng hồ trên thanh tác vụ Windows và MSSV `dtc245200424`:

- [ ] `anh/B1.png` – 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) và phản hồi ca 4 (`200`, `"student":"dtc245200424"`)
- [ ] `anh/B2.png` – `docker compose ps` (2 container `(healthy)` tên `opsdemo-dtc245200424-...`) và phản hồi ca 3 (`"runMode":"docker-compose"`)
- [ ] `anh/B3.png` – Phản hồi ca 6 (`200`, `elapsedMs > 1000`) và terminal `docker compose logs -f webapi` thấy `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200424]`
- [ ] `anh/B4.png` – `docker compose ps` của `EduSubmitCompose` thấy 4 container `edusubmit-dtc245200424-...`, 3 `(healthy)`, cột `PORTS`
- [ ] `anh/B5.png` – Terminal `docker compose run --rm realtime-client` nhận điểm và trình duyệt tab **Connections** (`http://localhost:15672`) có tên kết nối mang `dtc245200424`, góc phải `rabbit@rmq-dtc245200424`
- [ ] `anh/B6.png` – VS Code: `EduSubmitCompose/requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200424"`) bên phải
- [ ] `anh/PT1a.png` – Phản hồi ca 13 và danh sách task ở ca 16 (job `42402` bị tạo trùng 2 task)
- [ ] `anh/PT1b.png` – Phản hồi ca 15 và danh sách task ở ca 16 (job `42403` chỉ có 1 task)
- [ ] `anh/PT2a.png` – Terminal máy khách (`--no-deps`) + tab **Queues**, hàng `edusubmit.grading.jobs` (`Ready=3`, `Consumers=0`)
- [ ] `anh/PT2b.png` – Log `grading-worker` sau khi start lại (mã bài nộp, giờ chấm)
- [ ] `anh/PT3a.png` – Phản hồi ca 9 (`500`), ca 1 (`Healthy`) và bảng `docker compose ps`
- [ ] `anh/PT3b.png` – Bài nộp mới sau khi bật lại RabbitMQ
- [ ] `anh/PT4.png` – Dòng sửa tạm `RabbitMq__HostName: localhost` trong `compose.yaml` + `docker compose ps -a` + log `grading-worker`

*(Lưu ý: phần cộng điểm BT3/BT4 – `anh/B7.png` chưa thực hiện.)*

---

## 7. Kết luận

Qua Bài 8, em đã nắm được cách đóng gói dịch vụ .NET bằng Dockerfile hai giai đoạn (giảm dung lượng image từ `1.3GB` SDK xuống `~302–343MB` runtime), điều phối nhiều container bằng Docker Compose với `depends_on` theo `service_healthy`, cấu hình phân lớp ghi đè qua biến môi trường và đối số dòng lệnh, phân biệt `/health` (liveness) và `/health/ready` (readiness), áp dụng timeout + retry (exponential backoff + jitter), nhận diện nguy cơ tạo trùng khi retry `POST` mất phản hồi và xử lý bằng `Idempotency-Key` (lũy đẳng), dừng êm với `SIGTERM`/`StopAsync` so với `SIGKILL` (`Exited 137`), và quan sát các dạng lỗi một phần/phụ thuộc chung trong hệ thống phân tán.

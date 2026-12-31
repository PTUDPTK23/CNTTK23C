# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

## Thông tin cá nhân
- **Họ tên:** Nguyễn Ngọc Linh
- **MSSV:** `dtc245200048`
- **Tiền tố log:** `[dtc245200048]`
- **Mã bắt đầu Job / Submission:** `4801` (`int.Parse("0048") * 100 = 4800` → `4801`, `4802`, `4803`, ...)
- **RabbitMQ node:** `rabbit@rmq-dtc245200048`

## Cấu trúc thư mục
```text
Bai8-dtc245200048-NguyenNgocLinh/
├── OpsDemo/
│   ├── OpsDemo.slnx
│   ├── .env                         # MSSV=dtc245200048
│   ├── .dockerignore
│   ├── .gitignore
│   ├── compose.yaml                 # name: opsdemo-${MSSV}
│   ├── requests.http                # Đầy đủ 18 ca test
│   └── src/
│       ├── Shared/StudentInfo.cs    # const Mssv = "dtc245200048"
│       ├── WebApi/                  # Program.cs bản cuối O10, Dockerfile, appsettings.json, launchSettings.json (5000), Microsoft.Extensions.Http.Resilience 10.11.1
│       └── BackendWorker/           # Program.cs bản cuối O6, Dockerfile, appsettings.json, launchSettings.json (5100)
├── EduSubmitCompose/
│   ├── EventDrivenNotificationSystem.slnx
│   ├── .env                         # MSSV=dtc245200048
│   ├── .dockerignore
│   ├── .gitignore
│   ├── compose.yaml                 # name: edusubmit-${MSSV}, rabbitmq hostname: rmq-${MSSV}, check_port_connectivity
│   ├── requests.http                # Đầy đủ 9 ca test, studentId = "dtc245200048"
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/
│       ├── Notification.Api/
│       ├── Grading.Worker/
│       └── Submission.RealtimeClient/
├── anh/                             # Lưu 13 ảnh minh chứng B1–B6, PT1a–PT4
└── README.md
```

---

## Dung lượng Docker image đã build (đa giai đoạn)

| Image | Dung lượng | Ghi chú |
|---|---:|---|
| `mcr.microsoft.com/dotnet/sdk:10.0` | `1.3GB` | Chỉ dùng ở giai đoạn `build` |
| `mcr.microsoft.com/dotnet/aspnet:10.0` | `342MB` | Runtime cho Web API |
| `mcr.microsoft.com/dotnet/runtime:10.0` | `301MB` | Runtime cho console worker/client |
| `rabbitmq:3-management` | `392MB` | Broker + trang quản trị `15672` |
| `opsdemo-dtc245200048-webapi:latest` | `343MB` | Multi-stage từ `aspnet:10.0` |
| `opsdemo-dtc245200048-backendworker:latest` | `342MB` | Multi-stage từ `aspnet:10.0` |
| `edusubmit/submission-api:bai8` | `342MB` | Multi-stage từ `aspnet:10.0` |
| `edusubmit/notification-api:bai8` | `342MB` | Multi-stage từ `aspnet:10.0` |
| `edusubmit/grading-worker:bai8` | `302MB` | Multi-stage từ `runtime:10.0` |
| `edusubmit/realtime-client:bai8` | `303MB` | Multi-stage từ `runtime:10.0` |

---

## Phần 2 – Kết quả chạy kiểm thử thực tế `OpsDemo` (Docker Compose)

> `dotnet build`: `Build succeeded. 0 Warning(s), 0 Error(s)`  
> `docker compose up -d --build`: `opsdemo-dtc245200048-backendworker-1` (`healthy`) → `opsdemo-dtc245200048-webapi-1` (`healthy`).

| Ca test | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|
| Ca 1 (`GET /health`) | `200 Healthy` | `200 Healthy` | Đạt |
| Ca 2 (`GET /health/ready`) | `200 Healthy` | `200 Healthy` | Đạt |
| Ca 3 (`GET /api/config`) | `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"` | `{"student":"dtc245200048","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"a9b206077361"}` | Đạt |
| Ca 4 (`GET /api/status`) | `200`, 2 mã container khác nhau | `webapi: "a9b206077361"`, `backend: "d95a390df79b"`, `elapsedMs: 188`, `calls: 1`, `processId: 1` | Đạt |
| Ca 5 + Ca 6 (`fail x 2` rồi `GET /api/status`) | `200`, `elapsedMs > 1000`, log thử lại 2 lần | `200`, `elapsedMs: 1760`, `calls: 4`; log: `Thu lai lan 1 ... HTTP 503`, `Thu lai lan 2 sau 837 ms. Ly do: HTTP 503` | Đạt |
| Ca 7 + Ca 8 (`slow 3000ms x 1` rồi `GET /api/status`) | `200` ~3s, log `TimeoutRejectedException` | `200`, `elapsedMs: 2781`, `calls: 6`; log: `Thu lai lan 1 sau 742 ms. Ly do: TimeoutRejectedException` | Đạt |
| Ca 9 + Ca 10 (`fail x 10` rồi `GET /api/status`) | `503` sau tối đa 4 lần thử | `503`, `"detail":"Da thu toi da 4 lan trong 5709 ms. Loi cuoi: HttpRequestException"`; log đủ lần 1 (`1129 ms`), 2 (`1085 ms`), 3 (`3484 ms`) | Đạt |
| Ca 11 (`DELETE /admin/fault`) | `204` | `204 No Content` | Đạt |
| Ca 18 (`POST /api/jobs`) | `201`, `jobId: 4801` | `201`, `jobId: 4801`, `taskNo: 1`, `replay: false`, `elapsedMs: 35` | Đạt |
| Ca 17 (`POST /api/jobs` JSON hỏng) | `400` | `400 Bad Request` | Đạt |
| Ca 16 (`GET /api/tasks` sau ~6s) | `done: true` | `count: 1`, `{"taskNo":1,"jobId":4801,"title":"Nop bai binh thuong","done":true}` | Đạt |
| O11 (`docker compose stop backendworker`) | Log dừng êm `SIGTERM` | `[dtc245200048] Worker dang dung (SIGTERM)... xu ly not 2 task, da xu ly 4 task. Tam biet!` | Đạt |
| O11 (`docker compose kill backendworker`) | `Exited (137)` | `opsdemo-dtc245200048-backendworker-1 Exited (137)` | Đạt |

---

## Phần 3 – Kết quả chạy kiểm thử thực tế `EduSubmitCompose` (E5–E7)

> `dotnet build`: `Build succeeded. 0 Warning(s), 0 Error(s)`  
> `docker compose --profile client build`: build đủ 4 image `edusubmit/*:bai8` từ mã nguồn `dtc245200048`.  
> `docker compose up -d`: `rabbitmq` chuyển `(healthy)` trước, sau đó 3 dịch vụ .NET mới khởi động.  
> **Lưu ý:** Nếu dùng chung máy với thư mục MSSV khác có cùng tên tag `edusubmit/*:bai8`, hãy chạy `docker compose --profile client build` trước khi `up -d` để đảm bảo image mang đúng `dtc245200048`.

| Bước / Ca test | Mong đợi | Kết quả thực tế | Đánh giá |
|---|---|---|---|
| **E5** (`docker compose ps`) | 4 container `Up`, 3 `(healthy)`, worker không có `PORTS` | `edusubmit-dtc245200048-grading-worker-1` (`Up`, không `PORTS`), `notification-api-1` (`healthy`, `5300->8080`), `rabbitmq-1` (`healthy`, `5672`, `15672`), `submission-api-1` (`healthy`, `5200->8080`) | Đạt |
| **E6** (`docker compose run --rm realtime-client`) | Kết nối SignalR bằng tên service, nộp `4801`, nhận điểm sau ~2s | `[dtc245200048] Da ket noi SignalR: http://notification-api:8080/hubs/submissions` → `[09:56:20] Da nop submission 4801, status=Processing` → `[09:56:22] SignalR: submission 4801 da cham xong, score=8` | Đạt |
| **E6** (RabbitMQ `15672`) | Node `rabbit@rmq-dtc245200048`, 2 kết nối mang MSSV | Node: `rabbit@rmq-dtc245200048`; Connections: `Notification.Api-dtc245200048 (running)`, `Grading.Worker-dtc245200048 (running)` | Đạt |
| **E7 Ca 1** (`GET :5200/health`) | `200 Healthy` | `200 Healthy` | Đạt |
| **E7 Ca 2** (`GET :5300/health`) | `200 Healthy` | `200 Healthy` | Đạt |
| **E7 Ca 3** (`GET :5300/`) | `200`, `machine` là mã container 12 ký tự | `{"service":"Notification.Api","student":"dtc245200048","machine":"2726f1d9f1c5","status":"running"}` | Đạt |
| **E7 Ca 4** (`POST :5200/api/submissions`) | `202 Processing` | `{"submissionId":4802,"status":"Processing","statusUrl":"/api/submissions/4802"}` | Đạt |
| **E7 Ca 5** (`GET :5300/api/submissions/4802/notifications`) | `200 Graded`, `score=8` | `{"submissionId":4802,"studentId":"dtc245200048","score":8,"status":"Graded","gradedAt":"2026-12-31T09:56:25.7010864+00:00"}` | Đạt |
| **E7 Ca 6** (`GET :5200/api/submissions/4802`) | `200 Processing` | `{"submissionId":4802,"status":"Processing"}` | Đạt |
| **E7 Ca 7** (`GET :5200/api/submissions/99999`) | `404` | `404 Not Found` | Đạt |
| **E7 Ca 8** (`POST` JSON hỏng) | `400` | `400 Bad Request` | Đạt |

---

## Phần 4 – Phá thử PT1–PT4

> Đã chạy thực tế toàn bộ PT1–PT4 trên container thật mang MSSV `dtc245200048` (khi bạn tự thao tác lại để chụp ảnh `anh\PT*.png`, mã thời gian có thể khác đôi chút nhưng hành vi sẽ tương tự).

| Ca | Dự đoán | Thao tác & Ảnh cần chụp | Kết quả thật | Giải thích |
|---|---|---|---|---|
| **PT1a** (`OpsDemo`, mất phản hồi **không** có `Idempotency-Key`) | Khi `lose-reply` làm Backend xử lý xong rồi trả `500`, `StandardResilienceHandler` của WebApi mặc định retry cả `POST`, nên yêu cầu có thể bị gửi lại và tạo **2 task trùng** cho cùng 1 `jobId`. | `Ca 12` → `Ca 13` → `Ca 16` → chụp `anh\PT1a.png` | `Ca 13` trả `201` sau `1382 ms`, `jobId: 4802`, `taskNo: 3`, `replay: false`. `Ca 16` thấy `jobId: 4802` có **2 task**: `#2` (`done: true`) và `#3` (`done: false`). Log WebApi: `Thu lai lan 1 sau 1376 ms. Ly do: HTTP 500`. | Đây là dạng lỗi **bỏ sót khi gửi (send-omission)**: Backend đã tạo task `#2` nhưng phản hồi bị trả `500` như mất reply. Vì WebApi không biết Backend đã xử lý hay chưa và retry mặc định cả `POST`, lần thử lại tạo thêm task `#3` trùng lặp. |
| **PT1b** (`OpsDemo`, mất phản hồi **có** `Idempotency-Key`) | Có gửi `Idempotency-Key: dtc245200048-bai-01`, lần thử lại Backend nhận ra khóa trùng trong `_byKey` nên chỉ có **1 task duy nhất** và trả kết quả cũ (`replay: true`). | `Ca 14` → `Ca 15` → `Ca 16` → chụp `anh\PT1b.png` | `Ca 15` trả `200` sau `1156 ms`, `jobId: 4803`, `idempotencyKey: "dtc245200048-bai-01"`, `taskNo: 4`, `replay: true`. `Ca 16` thấy `jobId: 4803` chỉ có **1 task duy nhất** (`#4`). Log Backend: `task #4 (TRUNG KHOA - tra lai ket qua cu)`. | `Idempotency-Key` giúp thao tác tạo task trở nên **lũy đẳng (idempotent)**: dù WebApi retry sau lỗi `500` (`Thu lai lan 1 sau 1149 ms`), Backend tra khóa cũ và trả lại kết quả task `#4` thay vì tạo task mới. |
| **PT2** (`EduSubmitCompose`, dừng `grading-worker`) | Người dùng vẫn nộp được bài (`202 Processing`) vì `submission-api` và `rabbitmq` còn sống, nhưng không có kết quả chấm ngay (máy khách hết giờ). Job được giữ trong hàng đợi bền `edusubmit.grading.jobs` và khi bật lại worker sẽ chấm bù theo đúng thứ tự. | `docker compose stop grading-worker` → `docker compose run --rm --no-deps realtime-client` → gửi `Ca 4` thêm 2 lần → tab Queues (`edusubmit.grading.jobs`) chụp `anh\PT2a.png` → `docker compose start grading-worker`, chờ ~10s, xem log chụp `anh\PT2b.png` | `realtime-client --no-deps` nộp `4803` (`09:57:11`) rồi báo `Qua thoi gian cho thong bao SubmissionGraded.` sau 15s. Hai lần `Ca 4` tạo `4804`, `4805` đều trả `202 Processing`. RabbitMQ queue `edusubmit.grading.jobs`: `durable=True`, `messages_ready=3`, `consumers=0`. Sau khi `start grading-worker`, worker chấm đủ 3 bài theo đúng thứ tự: `4803` (`09:57:36`), `4804` (`09:57:38`), `4805` (`09:57:40`), đều `score=8`. | Đây là **lỗi một phần**: `grading-worker` chết nhưng `submission-api`, `notification-api`, `rabbitmq` vẫn hoạt động bình thường. Nhờ **hàng đợi bền (`durable: true`)**, 3 bài nộp không bị mất mà xếp hàng chờ (`Ready=3`, `Consumers=0`). Khi worker sống lại, nó lấy job theo thứ tự FIFO để chấm bù. Phải dùng `--no-deps` khi chạy `realtime-client` vì service này có `depends_on: grading-worker` — nếu thiếu `--no-deps`, Docker Compose sẽ tự bật lại worker làm hỏng thí nghiệm. |
| **PT3** (`EduSubmitCompose`, dừng `rabbitmq`) | `rabbitmq` là **phụ thuộc chung** nên khi dừng `rabbitmq`, nộp bài mới sẽ lỗi (`500`). Tuy nhiên `/health` của hai API vẫn trả `200 Healthy` vì chỉ kiểm tra tiến trình HTTP còn sống chứ không kiểm tra kết nối RabbitMQ. | `docker compose stop rabbitmq` → gửi `Ca 9`, `Ca 1` → `docker compose ps` chụp `anh\PT3a.png` → `docker compose start rabbitmq`, chờ 25–30s → nộp bài mới (`realtime-client`) chụp `anh\PT3b.png` → gửi `Ca 6` với mã bài ở bước 2 | Sau khi `stop rabbitmq`: `Ca 9` (`4806`) trả `500`; `Ca 1` (`submission-api /health`) và `Ca 2` (`notification-api /health`) đều vẫn trả **`200 Healthy`**; `docker compose ps -a` thấy `rabbitmq Exited (0)` còn 2 API vẫn `(healthy)`, `grading-worker Up`. Sau khi `start rabbitmq` + 25s: `realtime-client` nộp `4807` (`09:58:23`) và nhận điểm `score=8` (`09:58:25`). Riêng `Ca 6` (`GET /api/submissions/4806`) trả `200 {"submissionId":4806,"status":"Processing"}` và `GET :5300/api/submissions/4806/notifications` trả `404`. | `rabbitmq` là **phụ thuộc chung** của cả 3 dịch vụ .NET. `/health` chỉ là liveness probe (hỏi tiến trình web còn trả lời HTTP không), **không** hỏi tình trạng RabbitMQ nên 2 API vẫn báo `Healthy`. `RabbitMQ.Client` có cơ chế tự kết nối lại (`AutorecoveringConnection`) nên khi RabbitMQ bật lại, bài mới `4807` chạy thông suốt. Riêng bài `4806` bị kẹt ở `Processing` vì `SubmissionStore` đã lưu trước khi `PublishAsync` văng lỗi `500` và job chưa bao giờ vào hàng đợi. |
| **PT4** (`EduSubmitCompose`, đặt `localhost` cho worker) | Trong container, `localhost` (`127.0.0.1`) là chính container `grading-worker`, không phải container `rabbitmq`, nên worker sẽ không kết nối được tới cổng `5672` và thoát với lỗi `BrokerUnreachableException`. | Sửa tạm `grading-worker` trong `compose.yaml`: `RabbitMq__HostName: localhost` → `docker compose up -d` → chờ ~5s → `docker compose ps -a` + `docker compose logs grading-worker` chụp `anh\PT4.png` → **SỬA LẠI `rabbitmq`**, lưu, `docker compose up -d` | `docker compose ps -a`: `edusubmit-dtc245200048-grading-worker-1` **`Exited (139)`** sau 5s, trong khi 3 container còn lại vẫn chạy `(healthy)`. Log worker: `BrokerUnreachableException` → `ConnectFailureException: Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, worker trở lại `Up`. | Ở **Bài 7**, các tiến trình chạy trực tiếp trên máy thật cùng chia sẻ cổng `localhost:5672` nên dùng `localhost` vẫn chạy. Trong **Docker Compose**, mỗi container là một máy mạng riêng (`localhost` = `127.0.0.1` của chính nó), nên dịch vụ phải gọi nhau bằng **tên service** (`rabbitmq`) qua DNS nội bộ của Compose. |

> **ĐÃ KHÔI PHỤC:** Tệp `EduSubmitCompose/compose.yaml` đã được khôi phục lại `RabbitMq__HostName: rabbitmq` chuẩn UTF-8 cho cả 3 dịch vụ (`submission-api`, `notification-api`, `grading-worker`) và đã `docker compose down` sạch sẽ.

---

## Bảng kiểm tra 13 ảnh minh chứng bắt buộc (thư mục `anh\`)

Tất cả ảnh chụp toàn cửa sổ/màn hình thấy **đồng hồ thanh tác vụ** và **MSSV `dtc245200048`**.

| Đã chụp | Tên ảnh | Bước / Phần | Phải thấy gì trong ảnh |
| :---: |---|---|---|
| [ ] | `B1.png` | Bước O3 | 2 terminal đang chạy `dotnet run` (`BackendWorker`, `WebApi`) + phản hồi ca 4 (`200`, `"student":"dtc245200048"`) |
| [ ] | `B2.png` | Bước O8 | Terminal `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200048-...` + phản hồi ca 3 (`"runMode":"docker-compose"`) |
| [ ] | `B3.png` | Bước O9 | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` có dòng `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200048]` |
| [ ] | `B4.png` | Bước E5 | Terminal `docker compose ps` thấy 4 container `edusubmit-dtc245200048-...`, 3 `(healthy)`, cột `PORTS` |
| [ ] | `B5.png` | Bước E6 | Terminal `docker compose run --rm realtime-client` nhận điểm + trình duyệt RabbitMQ tab `Connections` có tên kết nối mang `dtc245200048`, góc phải `rabbit@rmq-dtc245200048` |
| [ ] | `B6.png` | Bước E7 | VS Code: tệp `requests.http` bên trái + phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200048"`) bên phải |
| [ ] | `PT1a.png` | Phần 4 (PT1) | OpsDemo: phản hồi ca 13 (`POST` không có khóa) + danh sách task ở ca 16 |
| [ ] | `PT1b.png` | Phần 4 (PT1) | OpsDemo: phản hồi ca 15 (`POST` có `Idempotency-Key`) + danh sách task ở ca 16 |
| [ ] | `PT2a.png` | Phần 4 (PT2) | Terminal máy khách chạy với `--no-deps` + RabbitMQ tab `Queues`, hàng `edusubmit.grading.jobs` (cột `Ready`, `Consumers`) |
| [ ] | `PT2b.png` | Phần 4 (PT2) | Log `grading-worker` sau khi start lại (thấy mã bài nộp, giờ) |
| [ ] | `PT3a.png` | Phần 4 (PT3) | Sau khi dừng RabbitMQ: phản hồi ca 9, ca 1 + bảng `docker compose ps` |
| [ ] | `PT3b.png` | Phần 4 (PT3) | Bài nộp mới sau khi bật lại RabbitMQ |
| [ ] | `PT4.png` | Phần 4 (PT4) | Dòng sửa `localhost` trong `compose.yaml` + kết quả `docker compose ps -a` + log `grading-worker` (**chụp xong nhớ sửa lại `rabbitmq`!**) |

---

## Gợi ý các Commit Git (≥ 8 commit)
1. `Bai8 - O1: tao solution OpsDemo, MSSV dung chung.`
2. `Bai8 - O3: WebApi goi Backend (B1).`
3. `Bai8 - O4-O6: cau hinh phan lop, health check, Backend day du.`
4. `Bai8 - O7-O8: Dockerfile hai giai doan, compose.yaml (B2).`
5. `Bai8 - O9-O11: timeout + retry (B3), Idempotency-Key, dung em.`
6. `Bai8 - E1-E3: EduSubmitCompose code, /health, 4 Dockerfile.`
7. `Bai8 - E4-E7: compose.yaml, realtime-client, requests.http (B4, B5, B6).`
8. `Bai8 - PT: anh pha thu PT1-PT4 va cap nhat README.`

> Không đưa `bin/`, `obj/` lên Git (đã có `.gitignore`). Có đưa tệp `.env` (chứa `MSSV=dtc245200048`).

# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Họ và tên:** Ma Thị Thanh Tú
- **MSSV:** `dtc245200587` (4 số cuối: `0587` → mã job / mã bài nộp bắt đầu từ `58701`)
- **Môn học:** Phát triển ứng dụng phân tán · **Giảng viên:** TS. Dương Thu Mây · **PI 8.2 – 8.3**
- **Môi trường thực hiện:** .NET `10.0.202`, Docker Engine `29.10.2` (Docker Desktop), Windows PowerShell (`DESKTOP-MU694D0`)

---

## 1. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/                              # Phần 2 – 8 kỹ thuật vận hành trên 2 dịch vụ nhỏ
│   ├── OpsDemo.slnx
│   ├── compose.yaml
│   ├── .env                              # MSSV=dtc245200587 (có đưa lên Git)
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # Đủ 18 ca kiểm thử REST Client
│   └── src/
│       ├── Shared/StudentInfo.cs         # Dùng chung cho WebApi và BackendWorker
│       ├── WebApi/                       # Program.cs, WebApi.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json
│       └── BackendWorker/                # Program.cs, BackendWorker.csproj, appsettings.json, Dockerfile, Properties/launchSettings.json
├── EduSubmitCompose/                     # Phần 3 + Phần 5 – EduSubmit chạy bằng Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml                      # RabbitMQ + Submission.Api + Notification.Api + Grading.Worker + Analytics.Worker + realtime-client (profile client)
│   ├── .env                              # MSSV=dtc245200587 (có đưa lên Git)
│   ├── .dockerignore
│   ├── .gitignore
│   ├── requests.http                     # 9 ca kiểm thử (bao gồm ca 9 cho PT3)
│   ├── docker/
│   │   ├── Submission.Api.Dockerfile
│   │   ├── Notification.Api.Dockerfile
│   │   ├── Grading.Worker.Dockerfile
│   │   ├── Analytics.Worker.Dockerfile   # BT4 – dịch vụ thống kê mới
│   │   └── Submission.RealtimeClient.Dockerfile
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/
│       ├── Notification.Api/
│       ├── Grading.Worker/
│       ├── Analytics.Worker/             # BT4 – lắng nghe exchange edusubmit.submission.events
│       └── Submission.RealtimeClient/
├── anh/                                  # 14 ảnh minh chứng (B1–B7, PT1a–PT4)
└── README.md
```

---

## 2. Hướng dẫn chạy nhanh

### 2.1 OpsDemo (Phần 2)

```powershell
cd OpsDemo

# Cách 1: Chạy tay 2 tiến trình (cổng 5100 và 5000)
dotnet run --project src/BackendWorker    # Terminal 1
dotnet run --project src/WebApi           # Terminal 2

# Cách 2: Chạy bằng Docker Compose (nhớ tắt dotnet run trước)
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
# Khi xong:
docker compose down
```

### 2.2 EduSubmitCompose (Phần 3 & Phần 5)

```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps                         # Chờ ~20 giây: 5 container Up, 3 (healthy)

# Chạy máy khách trong container (nộp bài qua REST, nhận điểm qua SignalR)
docker compose run --rm realtime-client

# Xem RabbitMQ Management UI: http://localhost:15672 (guest / guest)
# Khi xong:
docker compose down
```

---

## 3. Kết quả kiểm thử Phần 2 – OpsDemo (Bước O1–O11)

| Bước | Ca test | Kết quả quan sát thực tế | Trạng thái |
|---|---|---|---|
| **O1** | O1-1, O1-2 | `dotnet build` → `0 Warning(s), 0 Error(s)`. `OpsDemo.slnx` chứa 2 project `WebApi` và `BackendWorker`, cùng liên kết `src/Shared/StudentInfo.cs` (`dtc245200587`). | Đạt |
| **O2–O3** | O2-1..O3-3 | Chạy cục bộ trên máy `DESKTOP-MU694D0`: `GET /api/status` trả `200 OK`, `webapi="DESKTOP-MU694D0"`, `backend="DESKTOP-MU694D0"`, `elapsedMs=60–75`. Khi tắt BackendWorker, WebApi vẫn sống và trả `503 Service Unavailable` (`HttpRequestException`) → minh họa **lỗi một phần**. Ảnh: `anh/B1.png`. | Đạt |
| **O4** | O4-1..O4-4 | Cấu hình phân lớp theo thứ tự ưu tiên **nguồn nạp sau thắng nguồn nạp trước**: mặc định `appsettings.json` → biến môi trường `DEMO_RunMode=bien-moi-truong` thắng `appsettings.json` → đối số `--RunMode=dong-lenh` thắng cả hai (`AddCommandLine(args)` được nạp lại sau `AddEnvironmentVariables("DEMO_")`). Log khởi động ghi rõ `[dtc245200587] WebApi khoi dong. RunMode=dong-lenh, BackendUrl=http://localhost:5100, May=DESKTOP-MU694D0`. | Đạt |
| **O5** | O5-1..O5-3 | Khi Backend chạy: `/health` = `200 Healthy`, `/health/ready` = `200 Healthy`. Khi dừng Backend: `/health` vẫn `200 Healthy` (liveness: tiến trình còn sống), `/health/ready` chuyển `503 Unhealthy` (readiness: phụ thuộc Backend không gọi được). | Đạt |
| **O6** | O6-1..O6-3 | `DemoWorkerService` khởi động (`PID=22612`). Bật `fail x 2` (ca 5), gọi `/api/status` 3 lần khi **chưa có retry**: lần 1 & 2 người dùng thấy `503`, lần 3 mới `200` (`calls=3`). | Đạt |
| **O7–O8** | O8-1..O8-6 | `docker compose up -d --build`: `backendworker-1` đạt `Healthy` rồi `webapi-1` mới `Started` (nhờ `depends_on: condition: service_healthy`). `docker compose ps` hiện cả 2 container `opsdemo-dtc245200587-*` `(healthy)`. Ca 3 trả `runMode="docker-compose"`, `backendUrl="http://backendworker:8080"`, `machine="6e8c8d45e8c2"`. Ca 4 cho thấy 2 mã container khác nhau (`webapi="6e8c8d45e8c2"`, `backend="fe67e1e20fb0"`, `processId=1`). Ảnh: `anh/B2.png`. | Đạt |
| **O9** | O9-1..O9-5 | Gắn `AddStandardResilienceHandler` (`AttemptTimeout=2s`, `TotalRequestTimeout=15s`, `MaxRetryAttempts=3`, `Exponential` 1s/2s/4s + `UseJitter=true`, bỏ `client.Timeout=5s` để không cắt ngang retry). **Ca 5→6** (`fail x 2`): người dùng vẫn nhận `200 OK` sau `elapsedMs=2040`, log WebApi ghi `Thu lai lan 1 sau 690 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 1256 ms. Ly do: HTTP 503` (số lẻ do jitter). **Ca 7→8** (`slow 3000ms x 1`): `200 OK` sau `3314 ms`, log `Thu lai lan 1 sau 1287 ms. Ly do: TimeoutRejectedException`. **Ca 9→10** (`fail x 10`): trả `503` sau `4166 ms` (`Da thu toi da 4 lan`). **Ca 11**: `204 No Content`. Ảnh: `anh/B3.png`. | Đạt |
| **O10** | O10-1..O10-3 | **Ca 18**: `POST /api/jobs` trả `201 Created`, `jobId=58701` (`0587 × 100 + 1`), `taskNo=1`. **Ca 16**: ngay lập tức `done=false`, sau ~6 giây `DemoWorkerService` xử lý xong thành `done=true`. **Ca 17** (JSON hỏng): `400 Bad Request`. | Đạt |
| **O11** | O11-1..O11-4 | `docker compose stop backendworker` gửi `SIGTERM` → .NET gọi `StopAsync`, ghi log `[dtc245200587] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 1 task. Tam biet!`, mã thoát `0`. `docker compose kill backendworker` gửi `SIGKILL` → chết ngay, `ps -a` ghi `Exited (137)`. `docker stats`: WebApi `33.98 MiB`, BackendWorker `25.16 MiB`. `docker images`: image chạy ~`342–343 MB` so với SDK `1.3 GB` (nhỏ hơn ~4 lần nhờ multi-stage build). | Đạt |

---

## 4. Kết quả kiểm thử Phần 3 – EduSubmit trong Docker Compose (Bước E1–E7)

| Bước | Ca test | Kết quả quan sát thực tế | Trạng thái |
|---|---|---|---|
| **E1–E2** | E1-1, E2-1 | Chép code Bài 7 sang `EduSubmitCompose`, giữ đúng MSSV `dtc245200587` và tên biến `RabbitMq__HostName`. Thêm chế độ tự khám `--health`, `/health`, `return 0;` và `Environment.MachineName` cho `Submission.Api` và `Notification.Api`. `dotnet build` → `0 Warning(s), 0 Error(s)`. | Đạt |
| **E3–E4** | — | Viết 4 Dockerfile hai giai đoạn (2 API dùng `aspnet:10.0` có `HEALTHCHECK --start-period=15s`; `Grading.Worker` và `Submission.RealtimeClient` dùng `runtime:10.0` nhỏ gọn hơn). `compose.yaml` dùng `name: edusubmit-${MSSV}`, `hostname: rmq-${MSSV}`, `check_port_connectivity` cho RabbitMQ, `depends_on: condition: service_healthy`, `profiles: ["client"]` cho `realtime-client`. | Đạt |
| **E5** | E5-1, E5-2 | `docker compose --profile client build` build đủ 4 image. `docker compose up -d`: RabbitMQ đạt `Healthy` trước, rồi 3 dịch vụ .NET mới khởi động. `docker compose ps` hiện 4 container `edusubmit-dtc245200587-*` đều `Up`, 3 cái `(healthy)`, `grading-worker` không mở cổng ra máy thật. Ảnh: `anh/B4.png`. | Đạt |
| **E6** | E6-1..E6-3 | `docker compose run --rm realtime-client` kết nối SignalR qua tên service `http://notification-api:8080/hubs/submissions`, nộp bài `58701` (`status=Processing`), nhận kết quả `score=8` sau ~3 giây. Trang quản trị RabbitMQ hiện góc phải `rabbit@rmq-dtc245200587`, tab **Connections** có đủ `Grading.Worker-dtc245200587` và `Notification.Api-dtc245200587`. Ảnh: `anh/B5.png`. | Đạt |
| **E7** | E7-1..E7-7 | Ca 1 & 2: `200 Healthy`. Ca 3: `student="dtc245200587"`, `machine="1dd27596f5ae"` (mã container 12 ký tự). Ca 4: `202 Accepted` (`submissionId=58702`). Ca 5 (sau ~3s): `200 OK` (`status="Graded"`, `score=8`). Ca 6: `200 OK` (`status="Processing"` — giữ nguyên thiết kế tách rời của Bài 7). Ca 7: `404 Not Found`. Ca 8: `400 Bad Request`. Ảnh: `anh/B6.png`. | Đạt |

---

## 5. Phần 4 – Phá thử PT1–PT4

| Ca phá thử | Dự đoán (trước khi chạy) | Kết quả thật (số liệu, mã job/bài nộp, tên container) | Giải thích & Khái niệm liên quan |
|---|---|---|---|
| **PT1a & PT1b** *(OpsDemo: `lose-reply` mất phản hồi)*<br>Ảnh: `anh/PT1a.png`, `anh/PT1b.png` | **PT1a (không có `Idempotency-Key`):** Backend sẽ xử lý xong và tạo task thứ nhất nhưng trả `500` giả lập mất phản hồi; WebApi có `StandardResilienceHandler` (mặc định thử lại cả `POST`) sẽ tự retry lần 1 và khiến Backend tạo thêm task thứ hai bị trùng cho cùng một `jobId`.<br>**PT1b (có `Idempotency-Key`):** WebApi vẫn retry khi nhận `500`, nhưng chuyển tiếp header `Idempotency-Key`; Backend nhận ra khóa đã tồn tại nên trả lại kết quả cũ (`replay: true`, `200 OK`) và chỉ có đúng 1 task cho job đó. | **Container:** `opsdemo-dtc245200587-webapi-1` (`9192d5a96db9`), `opsdemo-dtc245200587-backendworker-1` (`fe67e1e20fb0`).<br>**PT1a (ca 12→13→16, không có khóa):** Backend nhận `job=58702` tạo `task #1` rồi log `GIA LAP MAT PHAN HOI (tra 500)`. WebApi log `Thu lai lan 1 sau 805 ms. Ly do: HTTP 500` rồi gửi lại `POST /api/tasks` → Backend tạo thêm `task #2` cho cùng `job=58702`. Ca 13 trả `201 Created`, `elapsedMs=839`, `taskNo=2`, `replay=false`. Ca 16 (`GET /api/tasks`) có **`count=2`**: cả `task #1` và `task #2` đều là `jobId=58702` (`"Nop bai khong co khoa"`).<br>**PT1b (ca 14→15→16, có `Idempotency-Key: dtc245200587-bai-01`):** Backend tạo `task #3` cho `job=58703` rồi trả `500`. WebApi retry lần 1 sau `1323 ms` (`HTTP 500`), chuyển tiếp khóa → Backend log `task #3 (TRUNG KHOA - tra lai ket qua cu)`. Ca 15 trả **`200 OK`**, `elapsedMs=1331`, `taskNo=3`, **`replay=true`**. Ca 16 có `count=3` trong đó `jobId=58703` chỉ có **đúng 1 task** (`task #3`). | **Khớp hoàn toàn dự đoán.**<br>- **Dạng lỗi:** `lose-reply` mô phỏng lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán (bên cạnh *crash*, *receive-omission*, *timing/slow*, *byzantine*): máy chủ đã hoàn tất thao tác thay đổi trạng thái nhưng phản hồi bị thất lạc trên đường về.<br>- **Hành vi WebApi:** `StandardResilienceHandler` mặc định retry **mọi phương thức HTTP kể cả `POST`**, nên không thể phân biệt giữa "Backend chưa nhận" với "Backend đã làm xong nhưng mất phản hồi".<br>- **Lũy đẳng (Idempotency) & `Idempotency-Key`:** Không có khóa, retry thao tác không lũy đẳng (`POST`) gây **trùng lặp nghiệp vụ** (2 task cho `job 58702`). Khi máy khách gửi kèm `Idempotency-Key` và máy chủ lưu kết quả theo khóa (`TaskStore._byKey`), yêu cầu gửi lại trả về đúng kết quả cũ (`replay: true`, `200 OK`) mà không tạo bản ghi mới — đảm bảo tính **lũy đẳng** khi retry. |
| **PT2** *(EduSubmit: dừng `Grading.Worker`)*<br>Ảnh: `anh/PT2a.png`, `anh/PT2b.png` | Khi dừng `grading-worker`, `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn chạy nên người dùng vẫn nộp được bài (`202 Processing`) nhưng không nhận được điểm (máy khách `realtime-client --no-deps` sẽ hết giờ sau 15 giây). Các bài nộp nằm chờ an toàn trong hàng đợi bền `edusubmit.grading.jobs` (`Ready=3`, `Consumers=0`). Khi bật lại worker, cả 3 bài được chấm lần lượt theo đúng thứ tự nộp (FIFO), không mất bài nào. | **Bước 1–3:** Dừng `edusubmit-dtc245200587-grading-worker-1`. Chạy `docker compose run --rm --no-deps realtime-client` → nộp thành công `submission 58703` (`status=Processing` lúc `09:10:54`), chờ 15s rồi báo `Qua thoi gian cho thong bao SubmissionGraded.`. Gửi ca 4 thêm 2 lần → nhận `202 Accepted` cho `58704` và `58705`.<br>**Bước 4 (PT2a):** Trên `rabbit@rmq-dtc245200587`, tab **Queues**, hàng đợi `edusubmit.grading.jobs` có `Features=D` (durable), **`Ready=3`**, **`Consumers=0`**, `Total=3`.<br>**Bước 5 (PT2b):** Bật lại `grading-worker` → worker lập tức kéo và chấm bù đủ 3 bài theo đúng thứ tự **FIFO** cách nhau 2 giây: `58703` (`09:12:47`, `score=8`) → `58704` (`09:12:49`, `score=8`) → `58705` (`09:12:51`, `score=8`). `Notification.Api` lưu đủ cả 3 thông báo `Graded`. | **Khớp hoàn toàn dự đoán.**<br>- **Lỗi một phần (Partial failure):** Dù `grading-worker` dừng, các thành phần còn lại (`rabbitmq`, `submission-api`, `notification-api`) vẫn hoạt động bình thường; người dùng vẫn nộp bài được (`202 Processing`), chỉ bị trễ nhận điểm.<br>- **Hàng đợi bền (Durable Queue):** Không có bài nào bị mất vì `edusubmit.grading.jobs` được khai báo `durable: true` và thông điệp gửi với `Persistent = true`, RabbitMQ lưu giữ an toàn cho đến khi có consumer nhận và `BasicAck`.<br>- **Thứ tự chấm:** Hàng đợi xử lý theo **FIFO** (`58703 → 58704 → 58705`).<br>- **Lý do dùng `--no-deps`:** Vì `realtime-client` khai báo `depends_on: grading-worker`, nếu thiếu `--no-deps` thì `docker compose run` sẽ tự khởi động lại worker làm hỏng thí nghiệm. |
| **PT3** *(EduSubmit: dừng RabbitMQ)*<br>Ảnh: `anh/PT3a.png`, `anh/PT3b.png` | RabbitMQ là phụ thuộc chung nên khi dừng, ca 9 (`POST /api/submissions`) sẽ lỗi (`500` vì code Bài 7 chưa bắt lỗi publish), nhưng ca 1 (`GET /health`) vẫn trả `200 Healthy` vì `/health` không kiểm tra RabbitMQ. Bài nộp lúc RabbitMQ tắt có thể bị lưu trạng thái `Processing` trong bộ nhớ mà không bao giờ được chấm. Sau khi bật lại RabbitMQ ~25–30s, các dịch vụ tự kết nối lại và bài nộp mới sẽ được chấm bình thường. | **PT3a (RabbitMQ dừng):** `edusubmit-dtc245200587-rabbitmq-1` chuyển `Exited (0)`. **Ca 9** (`POST /api/submissions`) trả **`HTTP 500 Internal Server Error`**. **Ca 1** (`GET /health` của `Submission.Api`) vẫn trả **`200 OK Healthy`**. `docker compose ps` vẫn hiển thị `submission-api` `(healthy)`, `notification-api` `(healthy)`, `grading-worker` `Up`.<br>**PT3b (bật lại RabbitMQ, chờ 28s):** Chạy `realtime-client` nộp bài mới **`58707`** lúc `09:14:21` → được chấm và nhận điểm qua SignalR lúc `09:14:23` (**`score=8`**), chứng tỏ cả `Grading.Worker` và `Notification.Api` đều tự kết nối lại.<br>**Bước 6 (ca 6 cho bài cũ `58706` nộp ở bước 2):** `GET /api/submissions/58706` trả `200 OK` với **`{"submissionId":58706,"status":"Processing"}`**, còn `GET /api/submissions/58706/notifications` trả `404 Not Found`. | **Khớp hoàn toàn dự đoán.**<br>- **Phụ thuộc chung (Shared dependency / SPOF):** Cả 3 dịch vụ đều giao tiếp qua RabbitMQ, nên RabbitMQ dừng làm gián đoạn toàn bộ luồng nghiệp vụ.<br>- **`/health` hỏi gì và không hỏi gì:** `/health` chỉ là kiểm tra **sống (liveness)** — chỉ xác nhận tiến trình ASP.NET Core còn phản hồi HTTP, **không** kiểm tra kết nối tới RabbitMQ (khác với `/health/ready`), vì vậy vẫn báo `Healthy` dù không đẩy được job.<br>- **Tự kết nối lại:** `RabbitMQ.Client` v7 mặc định bật `AutomaticRecoveryEnabled = true` nên `Grading.Worker` và `Notification.Api` tự khôi phục kết nối, channel và consumer khi RabbitMQ lên lại.<br>- **Bài nộp lúc RabbitMQ tắt (`58706`):** Do `Submission.Api` tạo bản ghi `Processing` trong `SubmissionStore` *trước* khi `PublishAsync` văng lỗi `500`, bài `58706` bị **kẹt vĩnh viễn ở `Processing`** dù chưa hề vào hàng đợi (điểm yếu này được khắc phục trong **BT3** ở Phần 5). |
| **PT4** *(EduSubmit: đặt `localhost` cho `grading-worker`)*<br>Ảnh: `anh/PT4.png` | Khi sửa `RabbitMq__HostName` thành `localhost` trong `compose.yaml`, `docker compose up -d` chỉ tạo lại container `grading-worker`. Worker sẽ cố kết nối `127.0.0.1:5672` bên trong chính container của nó, gặp `Connection refused` (`BrokerUnreachableException`) và thoát với mã lỗi khác 0. Sửa lại `rabbitmq` thì chạy bình thường. | `docker compose up -d` chỉ tạo lại `edusubmit-dtc245200587-grading-worker-1` (3 container khác giữ nguyên). Sau 5 giây, `docker compose ps -a` báo `edusubmit-dtc245200587-grading-worker-1` **`Exited (139)`**. Log `grading-worker`: `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException` → `Connection failed, host 127.0.0.1:5672` → `SocketException (111): Connection refused` tại `Program.cs:line 16`. Sau khi sửa lại `RabbitMq__HostName: rabbitmq` và `docker compose up -d`, `grading-worker` hoạt động `Up` bình thường. | **Khớp hoàn toàn dự đoán.**<br>- **`localhost` trong container là gì:** Mỗi container có network namespace và giao diện loopback (`127.0.0.1`) riêng; `localhost` bên trong `grading-worker` chỉ trỏ về chính container `grading-worker` — nơi không có dịch vụ nào nghe cổng `5672`.<br>- **Vì sao Bài 7 dùng `localhost` vẫn chạy:** Ở Bài 7, `Grading.Worker` chạy trực tiếp trên máy thật Windows, còn RabbitMQ được ánh xạ cổng `-p 5672:5672` ra máy thật nên `localhost:5672` kết nối đúng tới RabbitMQ.<br>- **Tên service:** Trong mạng nội bộ Docker Compose, các container gọi nhau bằng **tên service** (`rabbitmq`), được DNS nội bộ của Compose phân giải thành IP động của container `edusubmit-dtc245200587-rabbitmq-1`. *(Đã sửa lại `rabbitmq` ngay sau thí nghiệm.)* |

---

## 6. Phần 5 – Bài tập cộng điểm (BT3 & BT4 · ảnh `anh/B7.png`)

### 6.1 BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt

1. **Retry kết nối ban đầu trong `Grading.Worker`** ([`EduSubmitCompose/src/Grading.Worker/Program.cs`](EduSubmitCompose/src/Grading.Worker/Program.cs)):
   - Viết hàm `ConnectWithRetryAsync` thử lại tối đa 4 lần (tổng 5 lần) với thời gian chờ tăng dần theo hàm mũ (`1s, 2s, 4s, 8s`) cộng nhiễu ngẫu nhiên **jitter** (`100–500 ms`), áp dụng đúng kỹ thuật ở Bước O9.
   - **Kiểm thử thực tế (khởi động `grading-worker` TRƯỚC RabbitMQ bằng `docker compose up -d --no-deps grading-worker`, sau 5 giây mới chạy `docker compose up -d`):**
     - `09:20:54`: thất bại lần 1/5 → thử lại sau `1412 ms` (`BrokerUnreachableException`)
     - `09:20:59`: thất bại lần 2/5 → thử lại sau `2339 ms` (`BrokerUnreachableException`)
     - `09:21:01`: thất bại lần 3/5 → thử lại sau `4271 ms` (`BrokerUnreachableException`)
     - `09:21:06`: **`Da ket noi RabbitMQ (rabbitmq) o lan thu 4.`** — không sập container, tự kết nối ngay khi RabbitMQ sẵn sàng!
2. **Tự khởi động lại trong `compose.yaml`** ([`EduSubmitCompose/compose.yaml`](EduSubmitCompose/compose.yaml)):
   - Thêm `restart: on-failure` cho `submission-api`, `notification-api`, `grading-worker` và `analytics-worker` để Docker tự khởi động lại nếu tiến trình thoát do lỗi.
3. **Bắt lỗi publish trong `Submission.Api`** ([`EduSubmitCompose/src/Submission.Api/Program.cs`](EduSubmitCompose/src/Submission.Api/Program.cs)):
   - Thêm `SubmissionStore.MarkFailed(submissionId)` và bọc `publisher.PublishAsync` trong `try/catch`: khi không gửi được job tới RabbitMQ thì đánh dấu bài là **`Failed`** và trả **`HTTP 503 Service Unavailable`** kèm ProblemDetails rõ ràng (khắc phục triệt để lỗi bài kẹt ở `Processing` + `500` quan sát ở PT3).
   - **Kiểm thử thực tế khi dừng RabbitMQ:**
     - `POST /api/submissions` → **`HTTP/1.1 503 Service Unavailable`**: `"title":"RabbitMQ tam thoi khong san sang"`, `"detail":"Khong the day bai nop 58704 vao hang doi (da danh dau Failed). Loi: BrokerUnreachableException"`.
     - `GET /api/submissions/58704` → `{"submissionId":58704,"status":"Failed"}`.

### 6.2 BT4 – Thêm dịch vụ mới `Analytics.Worker` (không sửa `Grading.Worker`)

- Tạo project mới [`EduSubmitCompose/src/Analytics.Worker`](EduSubmitCompose/src/Analytics.Worker/Program.cs), thêm vào `EventDrivenNotificationSystem.slnx`, khai báo tên hàng đợi `edusubmit.analytics.submission-graded` trong `EduSubmit.Contracts/Messages.cs`.
- Tạo [`EduSubmitCompose/docker/Analytics.Worker.Dockerfile`](EduSubmitCompose/docker/Analytics.Worker.Dockerfile) (theo đúng khuôn `Grading.Worker.Dockerfile`, image `mcr.microsoft.com/dotnet/runtime:10.0`) và thêm khối service `analytics-worker` trong `compose.yaml` (`depends_on: rabbitmq: service_healthy`, `restart: on-failure`). **Không sửa một dòng nào của `Grading.Worker`** khi thêm dịch vụ mới (minh chứng tính tách rời của mô hình Pub/Sub).
- **Kiểm thử thực tế với 3 bài nộp (`58701` → 8 điểm, `58702` → 6 điểm, `58703` → 10 điểm):**
  - `analytics-worker` log: `Tong=3, DiemTB=8.00, CaoNhat=10, ThapNhat=6`.
  - Trang quản trị RabbitMQ (`rabbit@rmq-dtc245200587`) tab **Exchanges → `edusubmit.submission.events` → Bindings** hiển thị đủ cả **2 hàng đợi** cùng nhận sự kiện với routing key `submission.graded`:
    1. `edusubmit.analytics.submission-graded`
    2. `edusubmit.notifications.submission-graded`

---

## 7. Tổng hợp ảnh minh chứng (`anh/`)

| Ảnh | Bước / Phần | Nội dung minh chứng |
|---|---|---|
| [`anh/B1.png`](anh/B1.png) | Bước O3 | 2 terminal chạy `dotnet run` (`BackendWorker`, `WebApi`) và phản hồi ca 4 (`200`, `"student":"dtc245200587"`). |
| [`anh/B2.png`](anh/B2.png) | Bước O8 | `docker compose ps` có 2 container `opsdemo-dtc245200587-*` `(healthy)` và ca 3 có `"runMode":"docker-compose"`. |
| [`anh/B3.png`](anh/B3.png) | Bước O9 | Ca 6 (`200`, `elapsedMs=2040`) và log `webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200587]`. |
| [`anh/B4.png`](anh/B4.png) | Bước E5 | `docker compose ps` thấy 4 container `edusubmit-dtc245200587-*`, 3 `(healthy)`, cột `PORTS`. |
| [`anh/B5.png`](anh/B5.png) | Bước E6 | `docker compose run --rm realtime-client` nhận điểm `58701` (`score=8`) và tab **Connections** RabbitMQ (`rabbit@rmq-dtc245200587`, kết nối mang MSSV). |
| [`anh/B6.png`](anh/B6.png) | Bước E7 | `requests.http` bên trái và phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200587"`) bên phải. |
| [`anh/PT1a.png`](anh/PT1a.png) | Phần 4 – PT1a | `lose-reply` không có `Idempotency-Key`: ca 13 (`201`) và ca 16 (2 task trùng nhau cho `jobId=58702`) + log retry. |
| [`anh/PT1b.png`](anh/PT1b.png) | Phần 4 – PT1b | `lose-reply` có `Idempotency-Key: dtc245200587-bai-01`: ca 15 (`200`, `replay: true`) và ca 16 (chỉ 1 task cho `jobId=58703`). |
| [`anh/PT2a.png`](anh/PT2a.png) | Phần 4 – PT2a | Dừng `grading-worker`, `realtime-client --no-deps` hết giờ 15s + tab **Queues** `edusubmit.grading.jobs` (`Ready=3`, `Consumers=0`). |
| [`anh/PT2b.png`](anh/PT2b.png) | Phần 4 – PT2b | Bật lại `grading-worker`, log chấm bù 3 bài `58703`, `58704`, `58705` theo thứ tự FIFO. |
| [`anh/PT3a.png`](anh/PT3a.png) | Phần 4 – PT3a | Dừng RabbitMQ: ca 9 (`500`), ca 1 (`/health` vẫn `200 Healthy`) và `docker compose ps`. |
| [`anh/PT3b.png`](anh/PT3b.png) | Phần 4 – PT3b | Bật lại RabbitMQ: bài mới `58707` chấm thành công (`score=8`), bài cũ `58706` kẹt ở `Processing`. |
| [`anh/PT4.png`](anh/PT4.png) | Phần 4 – PT4 | Sửa tạm `RabbitMq__HostName: localhost` trong `compose.yaml` + `ps -a` (`Exited (139)`) + log `Connection refused 127.0.0.1:5672`. |
| [`anh/B7.png`](anh/B7.png) | Phần 5 – BT3 & BT4 | Log retry + `503 Failed` của **BT3**, log thống kê `Analytics.Worker` và tab **Exchanges → `edusubmit.submission.events` → Bindings** của **BT4**. |

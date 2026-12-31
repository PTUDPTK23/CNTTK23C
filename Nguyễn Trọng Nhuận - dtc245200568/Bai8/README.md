# Bài 8 – Vận hành hệ thống phân tán: Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Nguyễn Trọng Nhuận
- **MSSV:** `dtc245200568`
- **Mã bắt đầu (`jobId` / `submissionId`):** `56801` (`0568 × 100 + 1`)
- **RabbitMQ:** `rabbit@rmq-dtc245200568`
- **Target Framework:** `net10.0` (đã retarget `EduSubmitCompose` từ `net11.0` của Bài 7 sang `net10.0` để khớp các Docker image `mcr.microsoft.com/dotnet/*:10.0`; nhánh `Bai7` giữ nguyên không chỉnh sửa)

---

## Phần 4 – Bảng phá thử PT1–PT4

| Mã | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích vì sao | Ảnh minh chứng |
|---|---|---|---|---|---|
| **PT1a** | OpsDemo: gửi Ca 12 (bật `lose-reply` 1 lần), Ca 13 (`POST /api/jobs` **không** có `Idempotency-Key`), Ca 16 (`GET /api/tasks`) | Backend đã xử lý xong (tạo 1 task) rồi trả 500; WebApi thấy lỗi 500 nên tự động retry (lần 2). Vì không có `Idempotency-Key`, Backend sẽ tạo **2 task trùng** cho cùng 1 `jobId`, và client nhận `201 Created` ở lần retry. | **Đúng dự đoán.** Ca 13 (`jobId: 56802`, không có khóa) trả **`201 Created`**, `elapsedMs: 1313`, `replay: false`, `taskNo: 2`. Log WebApi (`23e93aa438f9`) ghi `Thu lai lan 1 sau 1292 ms. Ly do: HTTP 500`. Log Backend (`f5394499cb96`) ghi đã tạo **`task #1`** (rồi giả lập mất phản hồi HTTP 500) và sau đó tạo tiếp **`task #2`** cho cùng `job=56802`. Ca 16 có **`count: 2`**, gồm **2 task trùng** cho `jobId: 56802` (`taskNo: 1`, `taskNo: 2`). | Đây là dạng lỗi **bỏ sót khi gửi (send-omission)**: Backend đã thực thi xong nghiệp vụ nhưng phản hồi bị mất trên đường về (mô phỏng bằng `HTTP 500`). `AddStandardResilienceHandler` mặc định retry cả phương thức `POST`. Do yêu cầu không kèm `Idempotency-Key`, Backend không thể nhận ra đây là bản gửi lại nên xử lý lần thứ hai, vi phạm tính **lũy đẳng (idempotency)** và sinh bản ghi trùng lặp. | `anh/PT1a.png` *(cần tự chụp)* |
| **PT1b** | OpsDemo: gửi Ca 14 (bật `lose-reply` 1 lần), Ca 15 (`POST /api/jobs` **có** `Idempotency-Key: dtc245200568-bai-01`), Ca 16 | Backend tạo task lần 1 rồi trả 500; WebApi retry và chuyển tiếp nguyên header `Idempotency-Key`. Backend phát hiện khóa trùng nên **không** tạo task mới mà trả lại kết quả cũ (`200 OK`, `replay: true`). Tổng số task cho job này chỉ là **1**. | **Đúng dự đoán.** Ca 15 (`jobId: 56803`, `Idempotency-Key: dtc245200568-bai-01`) trả **`200 OK`**, `elapsedMs: 1261`, `replay: true`, `taskNo: 3`. Log WebApi ghi `Thu lai lan 1 sau 1250 ms. Ly do: HTTP 500`. Log Backend ghi lần 1 tạo `task #3` rồi giả lập HTTP 500; lần retry ghi `task #3 (TRUNG KHOA - tra lai ket qua cu)`. Ca 16 có **`count: 3`** (`task #1`, `#2` của `56802`, và chỉ **duy nhất 1 task** `#3` của `56803`; sau đó dịch vụ nền đánh dấu cả 3 `"done": true`). | `Idempotency-Key` giúp biến thao tác `POST` không lũy đẳng thành **lũy đẳng (idempotent)**: WebApi chuyển tiếp nguyên header sang Backend; khi retry do lỗi `send-omission`, `TaskStore` tra cứu khóa trong `ConcurrentDictionary` thấy đã tồn tại nên không tạo task mới mà trả lại kết quả cũ (`replay: true`). Nhờ đó retry an toàn hơn và không bị trùng dữ liệu. | `anh/PT1b.png` *(cần tự chụp)* |
| **PT2** | EduSubmit: `docker compose stop grading-worker`, `docker compose run --rm --no-deps realtime-client`, gửi Ca 4 thêm 2 lần, xem tab Queues (`edusubmit.grading.jobs`), sau đó `docker compose start grading-worker` | `Submission.Api` và `Notification.Api` vẫn hoạt động bình thường. Client nộp bài được (`202 Processing`) nhưng chờ 15s không thấy điểm (timeout). 3 job nằm chờ trong hàng đợi bền `edusubmit.grading.jobs` (`Ready: 3, Consumers: 0`). Khi start lại worker, worker chấm bù cả 3 job theo thứ tự FIFO mà không mất bài nào. | **Đúng dự đoán.** Sau khi dừng `grading-worker`: máy khách (`--no-deps`) kết nối SignalR bình thường, nộp **`56803`** lúc `08:52:09` (`status=Processing`), chờ 15s rồi in `Qua thoi gian cho thong bao SubmissionGraded.` Gửi thêm 2 lần Ca 4 tạo **`56804`** và **`56805`** (`202 Processing`). Hàng đợi `edusubmit.grading.jobs` báo `durable=True`, **`messages_ready=3`**, **`consumers=0`**. Sau `docker compose start grading-worker`, log worker chấm lần lượt: `56803` (`08:52:33`, `score=8`), `56804` (`08:52:35`, `score=8`), `56805` (`08:52:37`, `score=8`); hàng đợi về `messages_ready=0`, `consumers=1`. | Minh họa **lỗi một phần (partial failure)**: worker chết nhưng `Submission.Api`, `Notification.Api` và RabbitMQ vẫn sống nên người dùng vẫn nộp bài được (chỉ bị chậm có điểm). Vì hàng đợi `edusubmit.grading.jobs` là **bền (`durable=true`)** và job đặt `Persistent=true`, cả 3 bài không bị mất mà được giữ chờ trong RabbitMQ. Khi worker chạy lại, RabbitMQ giao bù đúng thứ tự **FIFO** (cách nhau 2s chấm bài). Phải có `--no-deps` để Compose không tự bật lại `grading-worker` trước khi thí nghiệm chạy. | `anh/PT2a.png`, `anh/PT2b.png` *(cần tự chụp)* |
| **PT3** | EduSubmit: `docker compose stop rabbitmq`, gửi Ca 9 rồi Ca 1, xem `docker compose ps -a`, sau đó `docker compose start rabbitmq`, chờ 28s, nộp bài mới và gửi Ca 6 cho mã bài ở Ca 9 | Ca 9 (`POST /api/submissions`) bị lỗi **500** vì `Submission.Api` không kết nối được RabbitMQ. Ca 1 (`GET /health`) vẫn trả **200 Healthy** vì `/health` chỉ kiểm tra tiến trình web còn sống, không kiểm tra RabbitMQ. `docker compose ps` vẫn báo 2 API `(healthy)`. Khi bật lại RabbitMQ, nộp bài mới thành công; bài ở Ca 9 có thể kẹt ở `Processing` trong bộ nhớ. | **Đúng dự đoán.** Khi `rabbitmq` dừng (`Exited (0)`): Ca 9 trả **`500`** (log `Submission.Api` báo lỗi tại `RabbitMqPublisher.PublishAsync` dòng 114 khi gọi `CreateConnectionAsync`), trong khi `GET /health` của cả `Submission.Api` và `Notification.Api` đều vẫn trả **`200 Healthy`**, và `docker compose ps -a` vẫn ghi cả 2 API `(healthy)`, `grading-worker` vẫn `Up`. Sau khi start lại RabbitMQ và chờ 28s (`Up ... (healthy)`), `realtime-client` nộp **`56807`** lúc `08:53:35` và nhận `score=8` qua SignalR lúc `08:53:37` mà **không cần** restart worker hay API (`RabbitMQ.Client` 7.x mặc định `AutomaticRecoveryEnabled = true`). Gửi Ca 6 với mã bài của Ca 9 (`56806`) trả **`200 {"submissionId":56806,"status":"Processing"}`**. | RabbitMQ là **phụ thuộc chung (shared dependency)** của cả hệ thống nên dừng RabbitMQ khiến luồng nộp bài hỏng ngay. Tuy nhiên `/health` chỉ là **liveness check** (kiểm tra tiến trình web còn phản hồi), không kiểm tra kết nối RabbitMQ, nên Compose vẫn hiển thị `(healthy)` — khác với `/health/ready` ở OpsDemo. Cả `grading-worker` lẫn `notification-api` tự khôi phục kết nối nhờ cơ chế auto-recovery của `RabbitMQ.Client` 7.x, và `Submission.Api` mở connection mới mỗi lần gửi. Riêng bài `56806` bị kẹt vĩnh viễn ở `Processing` vì `store.CreateProcessingSubmission()` chạy *trước* khi `PublishAsync()` ném ngoại lệ (nên mất job nhưng vẫn còn bản ghi trong RAM). | `anh/PT3a.png`, `anh/PT3b.png` *(cần tự chụp)* |
| **PT4** | EduSubmit: sửa tạm `RabbitMq__HostName: localhost` trong khối `grading-worker` của `compose.yaml`, `docker compose up -d`, chờ ~5s, xem `ps -a` và `logs grading-worker`; sau đó sửa lại `rabbitmq` | Container `grading-worker` sẽ thoát ngay (mã thoát khác 0, `Exited`) với lỗi không kết nối được `localhost:5672` (`BrokerUnreachableException` / `Connection refused`), vì trong container `localhost` là chính container worker chứ không phải container RabbitMQ. | **Đúng dự đoán.** Chỉ duy nhất `edusubmit-dtc245200568-grading-worker-1` được recreate. Sau 6s, `docker compose ps -a` báo **`Exited (139) 4 seconds ago`**, trong khi 3 container còn lại vẫn `Up (healthy)`. Log `grading-worker` in: `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException ... Connection failed, host 127.0.0.1:5672 ---> SocketException (111): Connection refused` tại `/src/Grading.Worker/Program.cs:line 18`. **Đã sửa lại `RabbitMq__HostName: rabbitmq`**, chạy lại `docker compose up -d` và xác nhận `grading-worker` trở lại `Up` (không còn `localhost` trong `compose.yaml`). | Trong mạng Docker, mỗi container có network namespace riêng nên `localhost` (`127.0.0.1`) luôn trỏ về **chính container đó**, không phải máy thật hay container khác. Ở Bài 7, mọi tiến trình đều chạy trên cùng máy thật nên `localhost:5672` trỏ đúng vào RabbitMQ được publish ra cổng máy thật. Trong Docker Compose, các container phải gọi nhau bằng **tên service** (`rabbitmq`, `submission-api`, `notification-api`) thông qua DNS nội bộ. | `anh/PT4.png` *(cần tự chụp)* |

---

## Tóm tắt kết quả kiểm thử đã chạy

### Phần 2 – `OpsDemo`
- **O1:** `dotnet build` → `0 Warning(s), 0 Error(s)`; `OpsDemo.slnx` có 2 project dùng chung `src/Shared/StudentInfo.cs`.
- **O2–O3 (chạy tay):**
  - `GET http://localhost:5100/` → `BackendWorker (Bai 8) [dtc245200568] dang chay tren may MSI.`
  - `GET http://localhost:5000/api/status` → `200`, `webapi: "MSI"`, `backend.backend: "MSI"`, `elapsedMs: 119`, `processId: 4436`, `calls: 2`.
  - Tắt Backend → `503` `Backend khong tra loi`, `Sau 4070 ms. Loi: HttpRequestException`.
- **O4 (cấu hình phân lớp):** `RunMode` đổi đúng thứ tự ưu tiên: `appsettings.json` → `bien-moi-truong` (`DEMO_RunMode`) → `dong-lenh` (`-- --RunMode=dong-lenh`).
- **O5 (health check):** Backend `/health` → `200 Healthy`; WebApi khi tắt Backend → `/health` vẫn `200 Healthy`, `/health/ready` trả `503 Unhealthy`.
- **O6 (công tắc lỗi):** `fail x 2` → 2 lần đầu `503`, lần 3 `200`. Log có `[dtc245200568] Worker bat dau. PID=18768, May=MSI` và `[dtc245200568] BAT loi gia lap: fail x 2 lan (delay 3000 ms)`.
- **O8 (Docker Compose):**
  - Thứ tự khởi động: `backendworker-1 Waiting` → `Healthy` → `webapi-1 Starting` → `Started`.
  - 2 container `(healthy)`: `opsdemo-dtc245200568-backendworker-1` (`5100->8080`), `opsdemo-dtc245200568-webapi-1` (`5000->8080`).
  - `GET /api/config` → `runMode: "docker-compose"`, `backendUrl: "http://backendworker:8080"`, `machine: "66792076cbb6"`.
  - `GET /api/status` → `webapi: "66792076cbb6"`, `backend.backend: "f5394499cb96"`, `processId: 1`, `elapsedMs: 55`.
- **O9 (timeout & retry):**
  - Ca 5 (`fail x 2`) + Ca 6 → `200`, `elapsedMs: 1512`, `calls: 3` (retry 1 sau `1134 ms`, retry 2 sau `260 ms`, lý do `HTTP 503`).
  - Ca 7 (`slow x 1, 3000ms`) + Ca 8 → `200`, `elapsedMs: 2816`, `calls: 5` (retry 1 sau `792 ms`, lý do `TimeoutRejectedException`).
  - Ca 9 (`fail x 10`) + Ca 10 → `503`, `Da thu toi da 4 lan trong 3927 ms. Loi cuoi: HttpRequestException` (retry 1/2/3 sau `858 ms`, `968 ms`, `2092 ms`).
  - Ca 11 → `204 No Content`.
- **O10 (`POST /api/jobs`):** Ca 18 → `201`, `jobId: 56801`, `taskNo: 1`; Ca 16 ban đầu `"done": false`, sau 6s `"done": true`; Ca 17 (JSON hỏng) → `400`.
- **O11 (dừng êm vs giết ngay & quan sát):**
  - `docker compose stop backendworker` → log `[dtc245200568] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 1 task. Tam biet!`.
  - `docker compose kill backendworker` → `Exited (137)`.
  - `docker stats --no-stream` → `webapi-1`: `31.93MiB`, `backendworker-1`: `23.59MiB`.
  - `docker images` → `opsdemo-dtc245200568-webapi: 343MB`, `opsdemo-dtc245200568-backendworker: 342MB` (so với `sdk:10.0: 1.3GB`).

### Phần 3 – `EduSubmitCompose`
- **E1–E2:** Chép code từ nhánh `Bai7` (gồm cả `Analytics.Worker` từ BT1 Bài 7), retarget sang `net10.0`, thêm `--health` và `/health` + `Environment.MachineName` cho 2 API. `dotnet build` → `0 Warning(s), 0 Error(s)`.
- **E3–E5:** 4 Dockerfile hai giai đoạn (2 API dùng `aspnet:10.0`, worker và client dùng `runtime:10.0`). `docker compose --profile client build` → 4 image `Built`. `docker compose up -d` → 4 container `Up`, 3 container `(healthy)` (`rabbitmq`, `submission-api`, `notification-api`), `grading-worker` không mở port.
- **E6:** `docker compose run --rm realtime-client` → kết nối `http://notification-api:8080/hubs/submissions`, nộp `56801` (`08:51:34`), nhận điểm `score=8` (`08:51:36`). Node RabbitMQ: `rabbit@rmq-dtc245200568`. Connections: `Notification.Api-dtc245200568`, `Grading.Worker-dtc245200568`.
- **E7 (`requests.http`):** Ca 1, 2 → `200 Healthy`; Ca 3 → `machine: "19ca73523d13"`; Ca 4 → `202`, `submissionId: 56802`; Ca 5 → `200`, `score: 8`, `status: "Graded"`; Ca 6 → `200`, `status: "Processing"` (đúng thiết kế Bài 7); Ca 7 → `404`; Ca 8 → `400`.

---

## Danh sách ảnh cần tự chụp bằng Win+Shift+S (kèm đồng hồ taskbar)

Do tác vụ chạy qua terminal không tự chụp ảnh màn hình Windows, bạn cần chạy lại các màn hình sau và lưu vào thư mục `anh/`:

- `anh/B1.png`: OpsDemo chạy tay (`dotnet run` 2 terminal BackendWorker, WebApi) + phản hồi Ca 4 (`200`, `"student":"dtc245200568"`).
- `anh/B2.png`: OpsDemo `docker compose ps` (2 container `(healthy)` tên `opsdemo-dtc245200568-...`) + phản hồi Ca 3 (`"runMode":"docker-compose"`).
- `anh/B3.png`: OpsDemo phản hồi Ca 6 (`200`, `elapsedMs > 1000`) + terminal `docker compose logs -f webapi` thấy `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200568]`.
- `anh/B4.png`: EduSubmitCompose `docker compose ps` (4 container `edusubmit-dtc245200568-...`, 3 `(healthy)`, cột `PORTS`).
- `anh/B5.png`: Terminal `docker compose run --rm realtime-client` nhận điểm + trình duyệt `http://localhost:15672` tab **Connections** thấy `Grading.Worker-dtc245200568`, `Notification.Api-dtc245200568`, góc phải `rabbit@rmq-dtc245200568`.
- `anh/B6.png`: VS Code mở `EduSubmitCompose/requests.http` bên trái + phản hồi Ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200568"`) bên phải.
- `anh/PT1a.png`, `anh/PT1b.png`: OpsDemo Ca 12–16 (phản hồi Ca 13/15 + danh sách task ở Ca 16).
- `anh/PT2a.png`, `anh/PT2b.png`: Terminal `realtime-client --no-deps` + tab **Queues** `edusubmit.grading.jobs` (`Ready`, `Consumers`), và log `grading-worker` sau khi `start`.
- `anh/PT3a.png`, `anh/PT3b.png`: Phản hồi Ca 9, Ca 1 + `docker compose ps`, và bài nộp mới sau khi bật lại RabbitMQ.
- `anh/PT4.png`: Dòng `RabbitMq__HostName: localhost` trong `compose.yaml` + `docker compose ps -a` + `docker compose logs grading-worker` *(nhớ sửa lại `rabbitmq` sau khi chụp!)*.

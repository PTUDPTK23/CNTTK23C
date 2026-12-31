# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- Sinh viên: **Nguyễn Đức Dũng**
- MSSV: **dtc245200406**
- Mã job OpsDemo bắt đầu từ **40601** (406 × 100 + 1). Mã bài nộp EduSubmit bắt đầu từ **40601**.

## 1. Cấu trúc thư mục

```
Bai8/
├── OpsDemo/                    Phần 2 – WebApi + BackendWorker
│   ├── OpsDemo.slnx
│   ├── compose.yaml  .env  .dockerignore  .gitignore  requests.http
│   └── src/
│       ├── Shared/StudentInfo.cs
│       ├── WebApi/             Program.cs  WebApi.csproj  appsettings.json  Dockerfile  Properties/launchSettings.json
│       └── BackendWorker/      Program.cs  BackendWorker.csproj  appsettings.json  Dockerfile  Properties/launchSettings.json
├── EduSubmitCompose/           Phần 3 – EduSubmit trong Docker Compose
│   ├── EventDrivenNotificationSystem.slnx
│   ├── compose.yaml  .env  .dockerignore  .gitignore  requests.http
│   ├── docker/                 Submission.Api.Dockerfile  Notification.Api.Dockerfile
│   │                           Grading.Worker.Dockerfile  Submission.RealtimeClient.Dockerfile
│   └── src/                    EduSubmit.Contracts  Submission.Api  Notification.Api
│                               Grading.Worker  Submission.RealtimeClient
├── anh/                        Ảnh nộp bài: B1.png … B6.png, PT1a.png … PT4.png
└── README.md                   Tệp này
```

## 2. Cách chạy

```powershell
# OpsDemo
cd Bai8\OpsDemo
docker compose up -d --build
docker compose ps

# EduSubmit (tắt RabbitMQ chạy tay của Bài 7 trước nếu nó đang giữ cổng 5672/15672)
cd Bai8\EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client

# Tắt
docker compose down
```

**Ghi chú về `.env`:** kho lớp bỏ qua tệp `.env`, nên trên GitHub không có hai tệp này. Khi chạy lại, tạo `OpsDemo/.env` và `EduSubmitCompose/.env`, mỗi tệp ghi một dòng `MSSV=dtc245200406` (đúng bằng `StudentInfo.Mssv` trong mã nguồn).
## 3. Kết quả chạy thật (máy dtc245200406, .NET 10.0.201, Docker 29.9.2)

### OpsDemo – các ca kiểm tra

| Mã | Ca | Kết quả thật |
|----|----|--------------|
| O8-1 | `docker compose up -d --build` | backendworker-1 Healthy → webapi-1 Started |
| O8-2 | `docker compose ps` | 2 container `opsdemo-dtc245200406-*-1`, cả hai (healthy), cổng 5100/5000 |
| O8-3 | Ca 3 `/api/config` | `{"student":"dtc245200406","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"b35b057110a5"}` |
| O8-4 | Ca 4 `/api/status` | 200, `"webapi":"b35b057110a5"`, `"backend":"a9044b0b6fd8"` (hai mã khác nhau) |
| O8-5 | `stop backendworker`, ca 1, ca 2 | ca 1 `Healthy [200]`, ca 2 `Unhealthy [503]`; webapi vẫn (healthy) |
| O9-1 | Ca 5 (fail ×2) rồi ca 6 | 200, `elapsedMs: 2330`; log: `Thu lai lan 1 sau 1315 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 993 ms. Ly do: HTTP 503` |
| O9-2 | Ca 7 (slow 3000ms ×1) rồi ca 8 | 200, `elapsedMs: 2605`; log: `Thu lai lan 1 sau 540 ms. Ly do: TimeoutRejectedException` |
| O9-3 | Ca 9 (fail ×10) rồi ca 10 | 503, `"detail":"Da thu toi da 4 lan trong 4000 ms. Loi cuoi: HttpRequestException"`; log có Thu lai lan 1, 2, 3 |
| O9-4 | Ca 11 | `204 No Content` |
| O10-1 | Ca 18 | 201, `jobId: 40603` (lần gửi đầu tiên của phiên chạy: `jobId: 40601`) |
| O10-2 | Ca 16 | 200, danh sách task; sau ~5 giây `"done": true` |
| O10-3 | Ca 17 | `400 Bad Request` |
| O11-1 | `stop backendworker` | log: `[dtc245200406] Worker dang dung (SIGTERM)... xu ly not 0 task, da xu ly 0 task. Tam biet!` |
| O11-2 | `kill backendworker`, `ps -a` | `Exited (137)` |
| O11-3 | `docker images` | `opsdemo-dtc245200406-webapi` 343MB, `...-backendworker` 342MB (SDK 1,3 GB) |

### EduSubmit – các ca kiểm tra

| Mã | Ca | Kết quả thật |
|----|----|--------------|
| E5-2 | `docker compose ps` | 4 container `edusubmit-dtc245200406-*`: rabbitmq (healthy), submission-api (healthy, 5200), notification-api (healthy, 5300), grading-worker Up |
| E6-1 | `docker compose run --rm realtime-client` | `Da nop submission 40601, status=Processing` → `SignalR: submission 40601 da cham xong, score=8` |
| E6-2 | Trang quản trị | node `rabbit@rmq-dtc245200406` |
| E6-3 | Tab Connections | `Submission.Api-dtc245200406`, `Notification.Api-dtc245200406`, `Grading.Worker-dtc245200406` |
| E7-1 | Ca 1, ca 2 | `Healthy [200]`, `Healthy [200]` |
| E7-2 | Ca 3 | 200, `"machine":"f299305d8859"` (mã container), `"student":"dtc245200406"` |
| E7-3 | Ca 4 | 202 `{"submissionId":40602,"status":"Processing"}` |
| E7-4 | Ca 5 | 200 `{"submissionId":40602,"studentId":"dtc245200406","score":2,"status":"Graded",...}` |
| E7-5 | Ca 6 | 200 `{"submissionId":40602,"status":"Processing"}` (API không nhận lại kết quả – đúng thiết kế Bài 7) |
| E7-6 | Ca 7 | 404 |
| E7-7 | Ca 8 | 400 |

## 4. Phá thử (Phần 4)

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi”

**Dự đoán (ghi trước khi gửi):**
- PT1a: em nghĩ Backend vẫn làm xong task rồi mới giả vờ mất phản hồi (trả 500). WebApi thấy 500 sẽ tự thử lại. Vì không có khóa, lần thử lại có thể tạo thêm task thứ hai cho cùng job, nên job 40601 có lẽ có 2 task.
- PT1b: có Idempotency-Key thì Backend nhận ra yêu cầu cũ và trả lại kết quả cũ, không tạo task mới. Em đoán job 40602 chỉ có 1 task, phản hồi có `replay: true`.

**Kết quả thật:**
- PT1a – Ca 12 (lose-reply ×1) → ca 13 (POST không khóa): phản hồi **201** `{"jobId":40601,"idempotencyKey":"","elapsedMs":1075,"backend":{"taskNo":2,"jobId":40601,...,"replay":false}}`. Ca 16 thấy `"count":2`: task #1 và task #2 cùng `jobId: 40601`. Log backend: `Nhan POST /api/tasks job=40601 key=(khong co) -> task #1`, `Da xu ly task #1 nhung GIA LAP MAT PHAN HOI (tra 500)`, rồi `... -> task #2`. Log webapi: `Thu lai lan 1 sau 1053 ms. Ly do: HTTP 500`.
- PT1b – Ca 14 (lose-reply ×1) → ca 15 (POST có khóa `dtc245200406-bai-01`): phản hồi **200** `{"jobId":40602,"idempotencyKey":"dtc245200406-bai-01","elapsedMs":1134,"backend":{"taskNo":3,"jobId":40602,...,"replay":true}}`. Ca 16 thấy `"count":3`: job 40602 chỉ có **1 task** (task #3). Log backend: `Nhan POST /api/tasks job=40602 key=dtc245200406-bai-01 -> task #3 (TRUNG KHOA - tra lai ket qua cu)`.

**Giải thích:**
- Dạng lỗi ở PT1 là **bỏ sót khi gửi (send-omission)**: việc đã làm xong ở Backend nhưng phản hồi bị mất trên đường về. WebApi chỉ thấy 500 nên tưởng yêu cầu thất bại.
- WebApi có **retry tự động** (StandardResilienceHandler thử lại cả POST) nên đã gửi lại yêu cầu sau ~1 giây. Nhờ vậy phản hồi cuối cùng trả về người dùng là 201/200.
- Không có Idempotency-Key: lần gửi lại tạo task mới → job 40601 bị xử lý **hai lần** (task #1 và #2), đây là trùng lặp do retry.
- Có Idempotency-Key: Backend dùng khóa để nhận ra yêu cầu đã xử lý, trả lại `taskNo: 3` cũ (`replay: true`) → **lũy đẳng**: gửi một lần hay nhiều lần đều có cùng một kết quả và chỉ một task. Khóa do máy khách sinh và gửi kèm.

### PT2 – EduSubmit: dừng Grading.Worker

**Dự đoán (ghi trước khi gửi):** em đoán worker tắt thì máy khách vẫn kết nối được SignalR và nộp được bài (Submission.Api vẫn chạy), nhưng chờ hết 15 giây không nhận thông báo. Bài nộp sẽ nằm chờ trong hàng đợi, Consumers = 0. Bật lại worker thì nó lấy bài chờ chấm lần lượt rồi trả kết quả.

**Kết quả thật:**
- `docker compose stop grading-worker` → `grading-worker-1 Stopped`.
- Ca 9: POST /api/submissions → `{"submissionId":40606,"status":"Processing"}`.
- Ca 2: `docker compose run --rm --no-deps realtime-client` → `Da nop submission 40607, status=Processing` rồi `Qua thoi gian cho thong bao SubmissionGraded.` (hết 15 giây).
- Ca 4: `list_queues` – `edusubmit.grading.jobs`: `messages_ready: 2`, `consumers: 0`.
- Ca 5: `docker compose start grading-worker` → log: `Da cham submission 40606: score=2` (09:13:41), `40607: score=8` (09:13:43). GET thông báo 40606/40607 trả `Graded`; hàng đợi còn Ready 0, Consumers 1.

**Giải thích:**
- **Lỗi một phần**: Grading.Worker chết nhưng Submission.Api, Notification.Api, RabbitMQ vẫn chạy. Người dùng vẫn nộp được bài (202). Người dùng chỉ thấy hệ thống không trả điểm (máy khách chờ 15 giây rồi báo quá giờ).
- Bài nộp **không mất** vì hàng đợi khai báo `durable: true` và job là persistent; chúng nằm chờ trong `edusubmit.grading.jobs` (2 bài Ready).
- Khi worker sống lại, nó lấy lần lượt từng bài theo thứ tự trong hàng đợi (40606 → 40607), mỗi bài ~2 giây, rồi phát `submission.graded` để Notification.Api gửi SignalR. Bài cũ có điểm trễ nhưng vẫn có điểm.

### PT3 – EduSubmit: dừng RabbitMQ

**Dự đoán (ghi trước khi gửi):** em đoán nộp bài lúc RabbitMQ tắt sẽ thất bại (lỗi 500) vì Submission.Api không gửi được job. Còn `/health` vẫn 200 Healthy vì chỉ kiểm tra tiến trình, không kiểm tra RabbitMQ. Bật lại RabbitMQ thì bài mới nộp lại được; bài nộp lúc RabbitMQ tắt em nghĩ sẽ mất vì không vào được hàng đợi.

**Kết quả thật:**
- `docker compose stop rabbitmq` → `rabbitmq-1 Exited (0)`; submission-api, notification-api (healthy), grading-worker vẫn **Up**.
- Ca 9: `HTTP/1.1 500 Internal Server Error` (không có body).
- Ca 1: `Healthy`.
- `docker compose start rabbitmq`, chờ 32 giây (healthy) → `docker compose run --rm --no-deps realtime-client`: `Da nop submission 40609, status=Processing` → `SignalR: submission 40609 da cham xong, score=8`. Worker và Notification.Api **tự kết nối lại** (không cần restart), queue/binding được khôi phục.
- Ca 6 (bổ sung) với mã 40606 (bài nộp lúc RabbitMQ tắt): Submission.Api trả `200 {"status":"Processing"}`; `/notifications` trả **404** → bài này không được chấm, kẹt ở Processing mãi.

**Giải thích:**
- RabbitMQ là **phụ thuộc chung**: cả 3 dịch vụ đều cần nó để gửi/nhận. Khi nó tắt, nghiệp vụ nộp bài hỏng ở bước publish job.
- `/health` chỉ kiểm tra tiến trình còn trả lời, **không hỏi** RabbitMQ còn kết nối được không. Vì vậy API vẫn báo Healthy dù không gửi được job → đây là điểm yếu của health check một tầng (đúng ra nên thêm kiểm tra phụ thuộc như `/health/ready` ở OpsDemo).
- Các dịch vụ **có tự kết nối lại**: RabbitMQ.Client tự động phục hồi kết nối, khai báo lại hàng đợi/exchange/binding và đăng ký lại consumer, nên sau khi RabbitMQ bật lại hệ thống chạy tiếp mà không cần restart container.
- Bài nộp lúc RabbitMQ tắt: Submission.Api đã lưu bản ghi `Processing` trong bộ nhớ rồi mới publish; publish lỗi → người dùng nhận 500, job không vào hàng đợi → **bài nộp bị mất**, không bao giờ được chấm (40608). (Gợi ý BT3: bắt lỗi publish, đánh dấu bài Failed và trả 503 có lý do.)

### PT4 – EduSubmit: đặt localhost cho worker

**Dự đoán (ghi trước khi gửi):** em đoán worker sẽ không kết nối được RabbitMQ, vì trong container `localhost` là chính container worker, ở đó không có RabbitMQ. Worker có lẽ thoát ngay khi khởi động.

**Kết quả thật:**
- Sửa `RabbitMq__HostName: localhost` trong khối `grading-worker`, `docker compose up -d` chỉ tạo lại container worker.
- `ps -a`: `edusubmit-dtc245200406-grading-worker-1  Exited (139) 7 seconds ago`; 3 container khác vẫn Up.
- Log: `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable ... Connection failed, host 127.0.0.1:5672 ... SocketException (111): Connection refused` at `Program.cs:line 17`.
- Sửa lại `rabbitmq`, `docker compose up -d` → worker **Up**, log `Grading.Worker dang cho job trong queue edusubmit.grading.jobs...`. (`compose.yaml` trong bài nộp đã để lại `rabbitmq`.)

**Giải thích:**
- Trong container, `localhost`/`127.0.0.1` chỉ là chính container worker (mỗi container có mạng riêng). RabbitMQ nằm ở container khác.
- Bài 7 chạy trên máy thật, mọi tiến trình dùng chung một mạng nên `localhost` chỉ đúng máy RabbitMQ → vẫn chạy.
- Trong compose, tên service `rabbitmq` là tên máy trong mạng nội bộ, được Docker phân giải ra IP container RabbitMQ. Vì vậy phải dùng `RabbitMq__HostName: rabbitmq`.

## 5. Ảnh đã chụp (thư mục `anh/`)

Mỗi ảnh chụp cửa sổ dòng lệnh của lần chạy thật (các lệnh `docker compose …` và `curl …`). Không dùng ảnh của lần chạy cũ.

| Ảnh | Nội dung trong ảnh |
|-----|-------------------|
| B1.png | Chạy `dotnet run` BackendWorker + WebApi trên máy: ca 3 `"runMode":"appsettings.json"`, `"backendUrl":"http://localhost:5100"`, `"machine":"ADMIN-PC"`; ca 4 `elapsedMs` nhỏ, backend `processId` 14640; log `Now listening on: http://localhost:5100` và `:5000` |
| B2.png | `docker compose ps` (2 container `opsdemo-dtc245200406-*` healthy, cổng 5000/5100) + ca 3 `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"` + ca 4 |
| B3.png | Ca 8 (slow 3000 ms → 200, `elapsedMs` ~3,2 giây), ca 10 (fail ×10 → 503, đã thử 4 lần trong ~5,6 giây), log webapi có `Thu lai lan … Ly do: TimeoutRejectedException` và `Thu lai … HTTP 503` |
| B4.png | `docker compose ps` của EduSubmit: 4 container `edusubmit-dtc245200406-*` (rabbitmq, submission-api, notification-api healthy; grading-worker Up), cột PORTS; ca 1, ca 2 `Healthy`; ca 3 `"machine":"c86492fc3d08"` |
| B5.png | `docker compose run --rm realtime-client`: `Da nop submission 40602` → `SignalR: submission 40602 da cham xong, score=8`; node `rabbit@rmq-dtc245200406`; tên kết nối `Grading.Worker-dtc245200406`, `Notification.Api-dtc245200406`, `Submission.Api-dtc245200406` |
| B6.png | Ca 5 → 200 `{"submissionId":40603,"studentId":"dtc245200406","score":2,"status":"Graded"}`; ca 6 → 200 `Processing`; ca 7 → 404; ca 8 → 400 |
| PT1a.png | Ca 13: `HTTP/1.1 201`, `jobId 40601`, `taskNo 2`, `replay false`; ca 16: `count 2` (task #1 và #2 cùng job 40601); log `Thu lai lan 1 … HTTP 500` và `task #1`/`task #2` |
| PT1b.png | Ca 15: `HTTP/1.1 200`, `jobId 40602`, `idempotencyKey dtc245200406-bai-01`, `taskNo 3`, `replay true`; ca 16: `count 3` (job 40602 chỉ có task #3); log `TRUNG KHOA - tra lai ket qua cu` |
| PT2a.png | `stop grading-worker` → STOPPED; ca 9: `{"submissionId":40606,"status":"Processing"}`; máy khách: `Da nop submission 40607` → `Qua thoi gian cho thong bao SubmissionGraded.`; hàng đợi `edusubmit.grading.jobs`: Ready 2, Consumers 0 |
| PT2b.png | `start grading-worker` → Started; log `Da cham submission 40606: score=2` (09:13:41) và `40607: score=8` (09:13:43); GET thông báo 40606/40607 → `Graded`; hàng đợi Ready 0, Consumers 1 |
| PT3a.png | `stop rabbitmq` → `rabbitmq-1 Exited (0)`; ca 9 → `HTTP/1.1 500 Internal Server Error`; ca 1 → `Healthy` (submission-api vẫn healthy) |
| PT3b.png | `start rabbitmq` → healthy; 4 container Up (không cái nào bị tạo lại); máy khách nộp 40609 → `SignalR: submission 40609 da cham xong, score=8`; ca 1 → `Healthy` |
| PT4.png | `RabbitMq__HostName: localhost` ở dòng 48 `compose.yaml`; `grading-worker-1 Exited (139)`; log `BrokerUnreachableException … host 127.0.0.1:5672 … SocketException (111): Connection refused … Program.cs:line 17` |

Ghi chú khi làm PT2: `docker compose run --rm realtime-client` sẽ khởi động lại các service trong `depends_on` (có `grading-worker`). Vì vậy lúc worker đang tắt phải chạy `docker compose run --rm --no-deps realtime-client`, nếu không worker sẽ sống lại và hàng đợi không còn Ready.

## 6. Commit gợi ý

```
Bai8 - O1: tao solution OpsDemo, MSSV dung chung
Bai8 - O3: WebApi goi Backend (B1)
Bai8 - O4: cau hinh phan lop
Bai8 - O5: health check
Bai8 - O6: Backend day du, cong tac loi
Bai8 - O7: Dockerfile hai giai doan
Bai8 - O8: compose.yaml, chay 2 container (B2)
Bai8 - O9: timeout + retry (B3)
Bai8 - O10: POST /api/jobs, Idempotency-Key, requests.http 18 ca
Bai8 - O11: dung em, quan sat
Bai8 - E1: chep code Bai 7
Bai8 - E2: them /health cho 2 API
Bai8 - E3: 4 Dockerfile
Bai8 - E4: compose.yaml EduSubmit
Bai8 - E5: chay EduSubmit bang compose (B4)
Bai8 - E6: may khach trong container (B5)
Bai8 - E7: requests.http EduSubmit (B6)
Bai8 - PT: anh pha thu
Bai8 - README
```

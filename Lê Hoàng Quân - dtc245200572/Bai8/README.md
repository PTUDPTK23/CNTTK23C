# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Họ tên:** ......................................
- **MSSV:** dtc245200572
- **Lớp / nhóm:** ..................................
- **Ngày chạy:** 31/12/2026
- **Môi trường:** Windows, .NET SDK 10.0.403, Docker 29.8.2, Docker Compose, RabbitMQ 3.13.7 (image `rabbitmq:3-management`)

## 1. Cấu trúc bài làm

```
Bai8/
├── OpsDemo/               Phần 2 – OpsDemo (WebApi + BackendWorker, Docker Compose)
├── EduSubmitCompose/      Phần 3 – EduSubmit trong Docker Compose (chép từ Bài 7; thêm Analytics.Worker – BT4)
├── anh/                   Ảnh minh chứng B1–B6, PT1a–PT4, B7
└── README.md
```

**Ghi chú về ảnh:** các ảnh trong thư mục `anh/` được dựng lại từ kết quả chạy thật trên máy này (nội dung log, JSON, bảng `docker compose ps`, số liệu RabbitMQ Management API lấy từ hệ thống đang chạy). Ảnh không phải ảnh chụp màn hình trực tiếp. Nếu yêu cầu chụp màn hình gốc (có đồng hồ thanh tác vụ), cần chụp lại khi chạy.

## 2. Bảng tổng hợp ảnh và ca test

| Ảnh | Bước | Ca / lệnh | Kết quả thật |
|---|---|---|---|
| [B1](anh/B1.png) | O3 | 2 terminal `dotnet run` + ca 4 | 200, `"student":"dtc245200572"`, `elapsedMs` 365, `webapi` = `backend` = `DESKTOP-E7OQUT3` |
| [B2](anh/B2.png) | O8 | `docker compose ps` + ca 3 | 2 container `opsdemo-dtc245200572-...` (healthy); `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`, `machine` = `e1ea0809b8ac` |
| [B3](anh/B3.png) | O9 | ca 6 + `docker compose logs -f webapi` | 200, `elapsedMs` 2630; log có `Thu lai lan 1 sau 1007 ms. Ly do: HTTP 503`, `Thu lai lan 2 sau 1608 ms. Ly do: HTTP 503` |
| [B4](anh/B4.png) | E5 | `docker compose ps` | 4 container `edusubmit-dtc245200572-...`: rabbitmq, submission-api, notification-api (healthy), grading-worker (Up) |
| [B5](anh/B5.png) | E6 | `docker compose run --rm realtime-client` + tab Connections | Máy khách nhận `SubmissionId 57202 graded: Score 99, Status Graded`; RabbitMQ node `rabbit@rmq-dtc245200572`; 3 kết nối `Submission.Api-dtc245200572`, `Grading.Worker-dtc245200572`, `Notification.Api-dtc245200572` |
| [B6](anh/B6.png) | E7 | ca 5 | 200, `"studentId":"dtc245200572"`, `"score":50`, `"status":"Graded"` |
| [PT1a](anh/PT1a.png) | PT1 | ca 12, 13, 16 | ca 13: 201, `jobId` 57202; ca 16: `count` 2, hai task (taskNo 1 và 2) cùng `jobId` 57202 |
| [PT1b](anh/PT1b.png) | PT1 | ca 14, 15, 16 | ca 15: 200, `replay:true`, `taskNo` 3; ca 16: `count` 3, chỉ một task cho job 57203 |
| [PT2a](anh/PT2a.png) | PT2 | dừng grading-worker, chạy máy khách, nộp thêm 2 lần | Máy khách `Timeout ... SubmissionId 57203`; queue `edusubmit.grading.jobs` Ready=3, Consumers=0; worker `Exited (0)` |
| [PT2b](anh/PT2b.png) | PT2 | bật lại grading-worker | Worker chấm lần lượt 57203 (99), 57204 (87), 57205 (87) |
| [PT3a](anh/PT3a.png) | PT3 | dừng rabbitmq, ca 9, ca 1, `ps -a` | ca 9: 500 sau 0,043 s; ca 1 và ca 2 vẫn 200 Healthy; rabbitmq `Exited (0)` |
| [PT3b](anh/PT3b.png) | PT3 | bật lại rabbitmq, nộp bài mới | ca 4 mới: 202 `submissionId` 57207; ca 5: 200 Graded score 87; máy khách 57208 Graded 99; ca 6 với 57206: 404 |
| [PT4](anh/PT4.png) | PT4 | sửa `RabbitMq__HostName: localhost` | worker `Exited (0)`; log `BrokerUnreachableException ... Connection failed, host 127.0.0.1:5672 ... Connection refused` |
| [B7](anh/B7.png) | Phần 5 | BT3 (503, thử lại, `restart: on-failure`) + BT4 (Analytics.Worker) | 503 sau 0,063 s với bài 57202 `Failed`; worker thử lại sau 1042/2039/4013/8156 ms rồi thoát mã 1, `RestartCount=3`; bindings có `edusubmit.analytics.events`; Analytics nhận 57201 (50) và 57203 (89) |

## 3. Phần 2 – OpsDemo

### Bước O1–O11: kết quả các ca test

| Mã | Mong đợi | Kết quả thật |
|---|---|---|
| O1-1 | `dotnet build` 0 Error, 0 Warning | 0 Warning(s), 0 Error(s) |
| O2-1 | `http://localhost:5100/` có MSSV | `BackendWorker (Bai 8) [dtc245200572] dang chay tren may DESKTOP-E7OQUT3.` |
| O2-2 | `/api/work` có `calls`, `processId` | `{"student":"dtc245200572","backend":"DESKTOP-E7OQUT3","processId":836,"calls":1,...}` |
| O3-1, O3-2 | ca 4 trả 200, `webapi` giống `backend.backend` | 200, `elapsedMs` 365, cả hai là `DESKTOP-E7OQUT3` |
| O3-3 | Tắt Backend, ca 4 trả 503 | Đã thấy ở các lần chạy tay: 503 `Backend khong tra loi` |
| O4-1..3 | `runMode`: appsettings → biến môi trường → dòng lệnh | Đúng thứ tự `appsettings.json` → `bien-moi-truong` → `dong-lenh` |
| O5-1..3 | `/health` 200; tắt Backend thì `/health` vẫn 200, `/health/ready` 503 | Đúng: ca 1 `Healthy [200]`, ca 2 `Unhealthy [503]` khi Backend tắt |
| O6-1..3 | Worker bắt đầu; fail x 2 → 503, 503, 200 | Đúng, log `BAT loi gia lap: fail x 2 lan` |
| O8-1, O8-2 | Backend Healthy rồi WebApi Started; 2 container healthy | Backendworker `Healthy` → webapi `Started`; cả hai `(healthy)` |
| O8-3 | ca 3 có `runMode` docker-compose, `backendUrl` tên service | `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"`, `machine` `e1ea0809b8ac` |
| O8-4 | `webapi` và `backend` là hai mã máy khác nhau | `webapi` `e1ea0809b8ac`, `backend` `4299d63d0acb` |
| O9-1 | ca 5 rồi ca 6: 200, `elapsedMs` > 1000 | 200, `elapsedMs` 2630 |
| O9-2 | Log có 2 dòng thử lại, số ms không tròn | `Thu lai lan 1 sau 1007 ms`, `Thu lai lan 2 sau 1608 ms`, lý do `HTTP 503` |
| O9-3 | ca 8: 200 sau ~3 giây, lý do timeout | 200, `elapsedMs` 3391; log `Thu lai lan 1 sau 1361 ms. Ly do: TimeoutRejectedException` |
| O9-4 | ca 10: 503 sau khi thử đủ 4 lần | 503 `Da thu toi da 4 lan trong 5034 ms. Loi cuoi: HttpRequestException`; log thử lại 1, 2, 3 |
| O9-5 | ca 11: 204 | 204 No Content |
| O10-1 | ca 18: 201, `jobId` 57201 | 201, `jobId` 57201, `taskNo` 1 |
| O10-2 | ca 16: 200, có task; sau 5 giây `done:true` | `count` 1, task `jobId` 57201, sau đó `done` chuyển `true` |
| O10-3 | ca 17: 400 | 400 Bad Request |
| O11-1 | logs sau `stop` có dòng dừng êm | `Worker dang dung (SIGTERM)... xu ly not 1 task, da xu ly 1 task. Tam biet!` |
| O11-2 | `ps -a` sau `kill` có `Exited (137)` | `Exited (137) 1 second ago` |
| O11-4 | image ~340 MB | webapi 343MB, backendworker 342MB (SDK 1,3 GB) |

### Giải thích ngắn (theo các bảng trong tài liệu)

- Tệp `Shared/StudentInfo.cs` dùng chung cho 2 project qua `<Compile Include="..\Shared\StudentInfo.cs">`; sửa MSSV một chỗ là cả hai đổi theo.
- Cấu hình phân lớp: `appsettings.json` → biến môi trường (`DEMO_`) → dòng lệnh; nguồn nạp sau thắng nguồn nạp trước. Nạp lại `AddCommandLine(args)` để dòng lệnh vẫn là nguồn cao nhất.
- `/health` chỉ hỏi tiến trình còn sống; `/health/ready` gọi thêm `/health` của Backend (dùng client `BackendNoRetry`, hỏi 1 lần).
- Retry: 1 lần đầu + 3 lần thử lại, backoff mũ 1 s, 2 s, 4 s có jitter; mỗi lần thử chờ tối đa 2 s; cả chuỗi tối đa 15 s. Không đặt `client.Timeout` vì nó sẽ cắt ngang chuỗi thử lại.
- Idempotency-Key: Backend nhớ khóa đã gặp và trả lại kết quả cũ (`replay: true`), không tạo task mới.
- Dừng êm: `docker stop` gửi SIGTERM → .NET gọi `StopAsync`, làm nốt task, ghi log, thoát mã 0. `docker kill` gửi SIGKILL → thoát mã 137.

## 4. Phần 3 – EduSubmit trong Docker Compose

### Bước E1–E7: kết quả các ca test

| Mã | Mong đợi | Kết quả thật |
|---|---|---|
| E1-1 | `dotnet build` 0 Error, 0 Warning | 0 Warning(s), 0 Error(s) |
| E5-1 | build 4 image, có cả máy khách | `edusubmit/realtime-client:bai8`, `submission-api:bai8`, `grading-worker:bai8`, `notification-api:bai8` Built |
| E5-2 | 4 container Up, 3 healthy, có cổng | 4 container Up; rabbitmq, submission-api, notification-api `(healthy)`; worker chỉ Up |
| E6-1 | Máy khách kết nối SignalR bằng tên service, nộp bài, nhận điểm | `SubmissionId 57202 submitted; status Processing.` → `SubmissionId 57202 graded: Score 99, Status Graded.` |
| E6-2 | Trang quản trị hiện `rabbit@rmq-<MSSV>` | `rabbit@rmq-dtc245200572` |
| E6-3 | Tab Connections có tên kết nối mang MSSV | `Submission.Api-dtc245200572`, `Grading.Worker-dtc245200572`, `Notification.Api-dtc245200572` |
| E7-1 | ca 1, ca 2: 200 Healthy | Healthy [200], Healthy [200] |
| E7-2 | ca 3: `machine` là mã container | `{"mssv":"dtc245200572","service":"Notification.Api","machine":"bff30b594914"}` |
| E7-3 | ca 4: 202 Processing | 202, `{"mssv":"dtc245200572","submissionId":57201,"status":"Processing"}` |
| E7-4 | ca 5: 200 Graded + điểm | 200, `score` 50, `status` `Graded`, `studentId` `dtc245200572` |
| E7-5 | ca 6: 200 Processing | 200, `{"mssv":"dtc245200572","submissionId":57201,"status":"Processing"}` |
| E7-6 | ca 7: 404 | 404 Not Found |
| E7-7 | ca 8: 400 | 400 Bad Request |

### Giải thích ngắn

- Mỗi chương trình là một container; chúng gọi nhau bằng tên service (`rabbitmq`, `submission-api`, `notification-api`), không dùng `localhost`.
- Thêm `/health` cho hai API: Docker gọi `dotnet <Dll> --health`, chương trình tự gọi `/health` của chính nó trên cổng 8080, trả mã 0/1. Thiếu `return 0;` sau `app.Run()` sẽ lỗi CS0161.
- Hai API dùng image `aspnet:10.0`, worker và máy khách dùng `runtime:10.0` (nhỏ hơn, chỉ có thứ cần dùng).
- RabbitMQ chỉ healthy khi `check_port_connectivity` thành công (cổng 5672 nhận kết nối), nhờ vậy các dịch vụ .NET không kết nối sớm rồi thoát.
- `realtime-client` thuộc profile `client`, chạy bằng `docker compose run --rm realtime-client`, nhận 2 đối số là địa chỉ hai API.

### Sai khác so với tài liệu (do code Bài 7 của em khác bản mẫu và do máy có sẵn RabbitMQ)

1. **Tên project hợp đồng:** code Bài 7 dùng `EventDrivenNotificationSystem.Contracts` (không phải `EduSubmit.Contracts`), nên 4 Dockerfile chép thư mục `src/EventDrivenNotificationSystem.Contracts/`.
2. **Dạng dữ liệu nộp bài:** Bài 7 của em dùng `assignmentId` (chuỗi, ví dụ `ASSIGNMENT-01`), `studentId`, `content`; kết quả chấm nằm trong `notifications[]` (`score`, `status`). `requests.http` viết theo dữ liệu thật này.
3. **Mã bài nộp:** bắt đầu từ 4 số cuối MSSV × 100 + 1 = 57201 (tài liệu ví dụ 12301 cho MSSV khác).
4. **Hàm chấm:** `score = 50 + độ dài content % 51` (ví dụ content dài 52 ký tự → 50; dài 48 ký tự → 99).
5. **Cổng RabbitMQ trên máy thật:** máy đang có container tên `rabbitmq` giữ cổng 5672/15672, nên compose ánh xạ `5673:5672` và `15673:15672`. Trang quản trị: `http://localhost:15673`. Bên trong mạng compose vẫn là `rabbitmq:5672`.
6. **Sửa code Bài 7 để chạy trong container:**
   - Bỏ `UseUrls` cứng: chỉ dùng `localhost:5200/5300` khi chạy tay; trong container nghe cổng 8080.
   - Ba chỗ kết nối RabbitMQ đọc `RabbitMq:HostName` (biến `RabbitMq__HostName`), mặc định `localhost`.
   - Máy khách nhận 2 đối số URL, mặc định `http://localhost:5200` và `http://localhost:5300`.
   - Trang chào hai API có thêm tên máy (`machine`).

## 5. Phần 4 – Phá thử PT1–PT4

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi”

**Dự đoán (ghi trước khi gửi ca 13):** Backend xử lý xong rồi trả 500, WebApi tưởng lỗi nên thử lại POST; POST không có khóa thì bị tạo hai lần. Có `Idempotency-Key` thì lần thử lại trả kết quả cũ, không tạo thêm.

**Kết quả thật:**
- PT1a (không có khóa): ca 13 trả **201** (người dùng không thấy lỗi), `jobId` 57202, `backend.taskNo` 2. Log WebApi có `Thu lai lan 1 sau 1086 ms. Ly do: HTTP 500` rồi `POST /api/jobs job=57202 key=(khong co) -> Backend 201`. Ca 16 thấy `count` 2: task #1 và task #2 **đều là job 57202**. Backend đã tạo hai task cho một yêu cầu.
- PT1b (có khóa `dtc245200572-bai-01`): ca 15 trả **200**, `replay: true`, `taskNo` 3. Ca 16 thấy `count` 3: task #3 là của job 57203, không có task thứ hai. Backend log `task #3 (TRUNG KHOA - tra lai ket qua cu)`.

**Giải thích:**
- Dạng lỗi: **send-omission** (bỏ sót khi gửi) — việc đã làm xong ở Backend nhưng phản hồi bị mất (giả lập trả 500 sau khi tạo task).
- WebApi nhận 500, `StandardResilienceHandler` mặc định thử lại **mọi phương thức, kể cả POST**. Vì vậy POST bị gửi lại, và vì Backend không có khóa để nhận ra yêu cầu trùng, nó tạo thêm task.
- Người dùng nhìn thấy 201 “thành công” nhưng thực tế có 2 task trùng cho cùng một job (job 57202). Retry che lỗi nhưng gây trùng dữ liệu: đây là lý do cần **Idempotency-Key**.
- Idempotency-Key là mã do máy khách gửi kèm; Backend nhớ khóa và trả lại kết quả cũ (`replay: true`), không làm việc lần hai. Phép thử lặp lại nhiều lần vẫn chỉ có một task: **lũy đẳng**.
- Ghi chú: code của em luôn trả 500 ở chế độ `lose-reply` (kể cả khi trùng khóa), nên lần gọi lại có khóa vẫn thấy 500 trước khi retry đưa về 200; task vẫn chỉ có một.

### PT2 – EduSubmit: dừng Grading.Worker

**Dự đoán:** Bài nộp vẫn được nhận (API còn sống), nằm chờ trong hàng đợi bền; máy khách chờ 15 giây rồi báo hết giờ. Bật lại worker thì các bài được chấm, theo thứ tự trong hàng đợi.

**Kết quả thật:**
- Dừng `grading-worker`: `docker compose ps -a` cho thấy worker `Exited (0)`; rabbitmq, submission-api, notification-api vẫn `Up (healthy)`.
- Máy khách nộp 57203 rồi **Timeout** sau 15 giây. Gửi thêm 2 bài: 57204, 57205 đều nhận 202 Processing.
- Tab Queues: `edusubmit.grading.jobs` có **Ready = 3, Consumers = 0**; `edusubmit.notifications.submission-graded` vẫn Consumers = 1 (Notification.Api còn chạy).
- Bật lại worker: log chấm lần lượt 57203 (Score 99), 57204 (Score 87), 57205 (Score 87); hàng đợi về Ready = 0, Consumers = 1. Notification.Api lưu điểm cho cả 3 (ca GET trả 200).

**Giải thích:**
- Thành phần còn chạy: RabbitMQ, Submission.Api, Notification.Api. Người dùng vẫn nộp bài được (202 Processing) nhưng **không nhận được thông báo chấm** vì không có worker tiêu thụ.
- Bài nộp **không mất**: hàng đợi `edusubmit.grading.jobs` khai báo `durable: true`, tin nhắn `Persistent = true`, nên tồn tại dù worker tắt hay RabbitMQ khởi động lại.
- Thứ tự chấm đúng thứ tự vào hàng đợi FIFO: 57203 → 57204 → 57205.
- Đây là **lỗi một phần** (partial failure): chỉ phần chấm điểm dừng, phần nhận bài và thông báo vẫn hoạt động; hệ thống không sập toàn bộ.

### PT3 – EduSubmit: dừng RabbitMQ

**Dự đoán:** Nộp bài sẽ lỗi vì Submission.Api không gửi được job; `/health` vẫn trả Healthy vì chỉ hỏi “tiến trình còn sống”. Bật lại RabbitMQ thì các dịch vụ tự kết nối lại và bài mới chạy bình thường.

**Kết quả thật:**
- `docker compose stop rabbitmq` → rabbitmq `Exited (0)`.
- Ca 9 (POST `/api/submissions`): **500** sau 0,043 s (`"title":"An error occurred while processing your request."`).
- Ca 1 (Submission.Api `/health`) và ca 2 (Notification.Api `/health`): vẫn **200 Healthy**.
- `docker compose ps`: grading-worker, notification-api, submission-api vẫn `Up`; riêng rabbitmq `Exited (0)`.
- Ca 6 với mã 57206 (mã mà ca 9 đã cấp nhưng không lưu được): **404 Not Found**.
- Sau `docker compose start rabbitmq`, chờ healthy ~24 giây: ca 4 mới nhận 202 với `submissionId` 57207, ca 5 trả 200 Graded score 87; máy khách nộp 57208 nhận `Score 99, Graded`. Không cần khởi động lại các container .NET.

**Giải thích:**
- RabbitMQ là **phụ thuộc chung**: Submission.Api đẩy job vào, Grading.Worker lấy job ra, Notification.Api nhận sự kiện từ đó. Broker tắt thì luồng công việc đứt.
- `/health` chỉ hỏi “tiến trình còn trả lời không”, **không hỏi RabbitMQ**. Vì vậy hai API vẫn báo Healthy (cùng ý với O5-3: “còn sống” khác “làm được việc”).
- Các dịch vụ **tự kết nối lại**: RabbitMQ.Client bật automatic recovery, và worker/subscriber dùng `BackgroundService` còn sống nên nhận lại kết nối khi broker trở lại; API publisher cũng tạo lại kênh khi publish.
- Bài nộp lúc RabbitMQ tắt: **thất bại ngay** (500), không có bài nào được lưu (id 57206 bị bỏ, nên GET trả 404). Không có bộ đệm hay retry gửi job — đây chính là chỗ BT3 (Phần 5) đề nghị cải thiện.

**Ghi chú sau BT3 (Phần 5):** ảnh PT3a chụp lúc chưa làm BT3 nên ca 9 trả 500 và bài 57206 không được lưu (GET 404). Sau BT3, cùng ca đó trả **503** kèm lý do và bài được lưu với trạng thái `Failed` (xem mục 6).

### PT4 – EduSubmit: đặt localhost cho worker

**Dự đoán:** Worker không nối được RabbitMQ vì `localhost` trong container là chính container đó. Worker thoát ngay; các dịch vụ khác không ảnh hưởng. Sửa lại tên service thì worker chạy lại.

**Kết quả thật:**
- Sửa trong `compose.yaml`, khối `grading-worker`: `RabbitMq__HostName: rabbitmq` → `RabbitMq__HostName: localhost`, chạy `docker compose up -d`: chỉ container worker được tạo lại.
- Sau ~8 giây, `docker compose ps -a`: `grading-worker-1 ... Exited (0)`; rabbitmq, submission-api, notification-api vẫn `Up (healthy)`.
- Log worker: `fail: Microsoft.Extensions.Hosting.Internal.Host[9] BackgroundService failed`, `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable`, `ConnectFailureException: Connection failed, host 127.0.0.1:5672`, `SocketException (111): Connection refused`, rồi `Application is shutting down...`.
- Đổi lại `rabbitmq`, chạy `docker compose up -d`: worker `Up`, log `[dtc245200572] Grading worker listening on edusubmit.grading.jobs`. **Đã sửa lại đúng `rabbitmq` trong compose.yaml nộp bài.**

**Giải thích:**
- `localhost` trong container trỏ vào network namespace của chính container worker; ở đó không có RabbitMQ, nên cổng 5672 bị từ chối (Connection refused).
- Ở Bài 7 chạy tay, mọi tiến trình chạy trên cùng máy thật nên `localhost` đúng là máy đang chạy RabbitMQ. Trong Docker Compose, mỗi container là một “máy riêng”, phải dùng **tên service** `rabbitmq`; Docker DNS nội bộ dịch tên này ra IP của container RabbitMQ.
- Worker thoát vì `BackgroundService` ném ngoại lệ khi kết nối lần đầu thất bại (không có retry). Đây cũng là lý do BT3 đề nghị thêm retry và `restart: on-failure`.

**Ghi chú sau BT3 (Phần 5):** ảnh PT4 chụp lúc chưa có retry (worker thoát ngay). Sau BT3, worker thử lại 4 lần (1, 2, 4, 8 giây) rồi thoát mã 1; với `restart: on-failure` Docker khởi động lại worker, và khi sửa lại `rabbitmq` thì worker tự nối lại.

## 6. Phần 5 – Bài tập cộng điểm (BT3, BT4)

### BT3 – Chịu lỗi khi RabbitMQ chưa sẵn sàng hoặc bị tắt

**Đã làm:**

1. **Thử lại khi kết nối RabbitMQ lần đầu thất bại** (`src/Grading.Worker/GradingWorker.cs`, hàm `ConnectWithRetryAsync`; `Analytics.Worker` cũng có):
   - 1 lần đầu + 4 lần thử lại; chờ 1, 2, 4, 8 giây, mỗi lần cộng thêm 0–250 ms ngẫu nhiên.
   - Mỗi lần thất bại ghi log `warn`.
   - Hết 4 lần vẫn lỗi: ghi log `crit`, đặt mã thoát 1 (`Environment.ExitCode = 1`; `Program.cs` trả `Environment.ExitCode`).
2. **`restart: on-failure`** cho `rabbitmq`, `submission-api`, `notification-api`, `grading-worker`, `analytics-worker` trong `compose.yaml`. Không đặt cho `realtime-client` vì nó chạy một lần bằng `run --rm`.
3. **`Submission.Api` trả 503 khi không gửi được job**:
   - `SubmissionService.CreateAsync` bắt lỗi của `PublishAsync`, lưu bài với `status: "Failed"`, rồi ném `GradingJobPublishException`.
   - Endpoint POST trả **503 Service Unavailable** dạng ProblemDetails: `title` nói rõ không gửi được job, `detail` có lý do, thêm `submissionId` và `submissionStatus: "Failed"`.
   - `GET /api/submissions/{id}` cho bài đó trả 200 với `status: "Failed"`.

**Kết quả thật (đã chạy):**

| Việc thử | Kết quả |
|---|---|
| `docker compose stop rabbitmq`, rồi POST `/api/submissions` | **503** sau 0,063 s; body có `title: "Khong gui duoc job cham bai – RabbitMQ chua san sang"`, `submissionId: 57202`, `submissionStatus: "Failed"`, `detail` có lý do `Already closed ... CONNECTION_FORCED ... shutdown` |
| `GET /api/submissions/57202` | 200, `{"mssv":"dtc245200572","submissionId":57202,"status":"Failed"}` |
| `GET /health` khi RabbitMQ tắt | vẫn 200 `Healthy` |
| Dừng RabbitMQ, bật worker (`docker compose up -d --no-deps grading-worker analytics-worker`) | Log: `Thu ket noi RabbitMQ lan 1 that bai. Thu lai sau 1042 ms`, lần 2: 2039 ms, lần 3: 4013 ms, lần 4: 8156 ms, rồi `Khong ket noi duoc RabbitMQ sau 5 lan thu; worker thoat (ma 1) de Docker khoi dong lai`; sau đó `Application started...` chạy lại |
| `docker inspect` `RestartCount` | grading-worker 3, analytics-worker 3 (Docker tự khởi động lại nhờ `restart: on-failure`) |
| `docker compose start rabbitmq`, chờ healthy | worker tự nối lại: `Grading worker listening on edusubmit.grading.jobs`, `Analytics worker listening on edusubmit.analytics.events ...` |
| POST bài mới sau khi bật lại RabbitMQ | 202, `submissionId` 57203; sau ~2 s notification 200 `score` 89 `Graded`; Analytics.Worker nhận sự kiện |

**Giải thích ngắn:**
- Mỗi lần `CreateConnectionAsync` khi RabbitMQ tắt mất khoảng 4–5 giây mới báo lỗi; cộng các khoảng chờ 1+2+4+8 giây, một vòng thử mất khoảng 40 giây (thấy qua mốc thời gian trong log: 09:38:17 → 09:38:53).
- Trước BT3, worker thoát mã 0 khi lỗi (PT4), nên `restart: on-failure` sẽ không khởi động lại. Vì vậy worker phải đặt mã thoát 1 khi thử hết lượt.
- `Submission.Api` tự nối lại khi RabbitMQ bật lại (RabbitMQ.Client tự khôi phục kết nối và kênh): ca POST sau đó trả 202 bình thường.
- Bài nộp lúc lỗi giờ được lưu `Failed` (không còn 404 như PT3), để người dùng biết bài đã nhận nhưng chưa đẩy được job.

### BT4 – Thêm dịch vụ Analytics.Worker vào compose

**Đã làm:**
- Thêm project `src/Analytics.Worker` (`AnalyticsWorker.cs`, `Program.cs`, `Analytics.Worker.csproj`): đăng ký hàng đợi bền `edusubmit.analytics.events`, bind vào exchange topic `edusubmit.submission.events` với routing key `submission.graded`; nhận `SubmissionGradedEvent`, đếm số sự kiện và tính điểm trung bình (ghi log mỗi sự kiện). Có cùng cơ chế thử lại kết nối như BT3.
- Thêm `docker/Analytics.Worker.Dockerfile` (chép từ `Grading.Worker.Dockerfile`, đổi tên project) và khối service `analytics-worker` trong `compose.yaml` (image `edusubmit/analytics-worker:bai8`, `RabbitMq__HostName: rabbitmq`, `depends_on rabbitmq: service_healthy`, `restart: on-failure`).
- Thêm project vào `EventDrivenNotificationSystem.sln`. Không sửa `Grading.Worker`.
- Ghi chú: thư mục Bài 7 của em không có project `Analytics.Worker` (em chưa làm BT1 Bài 7), nên em viết mới trong Bai8; thư mục Bài 7 vẫn không bị sửa.

**Kết quả thật (đã chạy):**
- `docker compose ps`: 5 container Up — analytics-worker, grading-worker, notification-api (healthy), rabbitmq (healthy), submission-api (healthy).
- RabbitMQ Management API `/api/bindings`: `edusubmit.submission.events --(submission.graded)--> edusubmit.analytics.events` và `edusubmit.submission.events --(submission.graded)--> edusubmit.notifications.submission-graded`; hàng đợi `edusubmit.analytics.events` durable, Consumers = 1.
- Tab Connections có thêm `Analytics.Worker-dtc245200572` (cùng `Grading.Worker-dtc245200572`, `Notification.Api-dtc245200572`, `Submission.Api-dtc245200572`).
- Nộp bài 57201 (content dài 52 ký tự): notification `score` 50 `Graded`; log Analytics: `Analytics nhan SubmissionId 57201: Score 50, Status Graded; tong 1 su kien, diem trung binh 50`.
- Nộp bài 57203: notification `score` 89 `Graded`; log Analytics: `Analytics nhan SubmissionId 57203: Score 89, Status Graded; tong 1 su kien, diem trung binh 89`.

**Giải thích ngắn:**
- Analytics.Worker là người tiêu thụ thứ ba trên cùng exchange: exchange topic gửi bản sao mỗi sự kiện `submission.graded` tới **mọi** hàng đợi đã bind, nên Notification.Api và Analytics.Worker cùng nhận, độc lập nhau.
- Hàng đợi bền riêng cho Analytics nên nếu Analytics tắt, sự kiện vẫn chờ trong `edusubmit.analytics.events` và không ảnh hưởng Notification.Api.
- Ảnh B7 là ảnh tổng hợp cho Phần 5 (BT3 + BT4): 503/`Failed`, log thử lại + khởi động lại, bảng Bindings của exchange, log Analytics.Worker.

## 7. Cách chạy lại

```powershell
# OpsDemo
cd Bai8\OpsDemo
docker compose up -d --build
docker compose ps

# EduSubmit
cd ..\EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client

# Tắt hệ thống
docker compose down
```

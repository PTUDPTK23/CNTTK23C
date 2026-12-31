# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

**Sinh viên:** THAN TUAN LINH – **MSSV:** dtc245200390
**Môn:** Phát triển ứng dụng phân tán – PI 8.2 – 8.3

## 1. Cấu trúc thư mục

```
Bai8/
├── OpsDemo/               # Phần 2 – hai dịch vụ WebApi + BackendWorker (B1, B2, B3, PT1)
├── EduSubmitCompose/      # Phần 3 – EduSubmit trong Docker Compose (B4, B5, B6, PT2–PT4)
├── anh/                   # Ảnh minh chứng (tạo từ kết quả chạy thật): B1..B6, PT1a..PT4
└── README.md
```

MSSV `dtc245200390` có mặt ở: `OpsDemo/src/Shared/StudentInfo.cs`, `OpsDemo/.env`,
`EduSubmitCompose/src/EduSubmit.Contracts/StudentInfo.cs`, `EduSubmitCompose/.env`.
Mã job / mã bài nộp bắt đầu từ `39001` (390 × 100 + 1).

## 2. Cách chạy nhanh

```powershell
# OpsDemo
cd OpsDemo
docker compose up -d --build
docker compose ps

# EduSubmit
cd ..\EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
docker compose down
```

## 3. Kết quả kiểm thử

### Phần 2 – OpsDemo (các bước O1–O11)

| Mã | Nội dung | Kết quả |
|----|----------|---------|
| O1-1 | `dotnet build` | 0 Warning(s), 0 Error(s) |
| O3-1 | Ca 4 `GET /api/status` (chạy tay) | 200, có `student`, `webapi`, `backend` |
| O3-3 | Tắt Backend, gửi lại ca 4 | 503 "Backend khong tra loi" |
| O4-1..3 | Thứ tự ưu tiên cấu hình | `appsettings.json` → `bien-moi-truong` → `dong-lenh` |
| O5-3 | Tắt Backend: `/health` và `/health/ready` | `Healthy [200]`, `Unhealthy [503]` |
| O8-2 | `docker compose ps` | 2 container `opsdemo-dtc245200390-*`, cả hai `(healthy)` |
| O8-3 | Ca 3 trong Docker | `runMode: docker-compose`, `backendUrl: http://backendworker:8080` |
| O9-1 | Ca 5 + ca 6 (fail 2 lần, có retry) | 200, `elapsedMs` > 1000, log có `Thu lai lan 1`, `Thu lai lan 2` |
| O9-4 | Ca 9 + ca 10 (fail 10 lần) | 503 sau ~4–8 giây, đã thử 4 lần |
| O10-1 | Ca 18 tạo job | 201, `jobId: 39001` |
| O11-1 | `docker compose stop backendworker` | Log có dòng `Worker dang dung (SIGTERM)... Tam biet!` |
| O11-2 | `docker compose kill backendworker` | `Exited (137)` |

### Phần 3 – EduSubmit (E1–E7)

| Mã | Nội dung | Kết quả |
|----|----------|---------|
| E1-1 | `dotnet build` | 0 Warning(s), 0 Error(s) |
| E5-2 | `docker compose ps` | 4 container `edusubmit-dtc245200390-*`; 3 cái `(healthy)`, worker chỉ `Up` |
| E6-1 | `docker compose run --rm realtime-client` | Nhận điểm qua SignalR: `score=8` |
| E6-2 | Trang quản trị RabbitMQ | `rabbit@rmq-dtc245200390` |
| E6-3 | Tab Connections | `Grading.Worker-dtc245200390`, `Notification.Api-dtc245200390` |
| E7-3 | Ca 4 nộp bài | 202 `Processing` |
| E7-4 | Ca 5 sau ~2 giây | 200 `Graded`, `score=8` |
| E7-5 | Ca 6 `GET /api/submissions/{id}` | 200 `Processing` (đúng thiết kế Bài 7) |
| E7-6 | Ca 7 mã không tồn tại | 404 |
| E7-7 | Ca 8 JSON hỏng | 400 |

## 4. Phần 4 – Phá thử (PT1–PT4): dự đoán, kết quả, giải thích

> Ghi chú: cột **Dự đoán** là điều sinh viên nghĩ trước khi làm thao tác (ghi trước theo yêu cầu).
> Cột **Kết quả thật** ghi những gì quan sát được khi chạy.

### PT1 – OpsDemo: Backend làm xong nhưng "mất phản hồi"

| | Nội dung |
|---|---|
| **Dự đoán** | Ca 13 (POST không có `Idempotency-Key`): Backend tạo task xong rồi trả 500, WebApi retry POST nên tạo thêm task trùng → 1 job bị tạo nhiều task, cuối cùng WebApi trả 503 cho máy khách. Ca 15 (có `Idempotency-Key`): các lần retry mang cùng khóa nên Backend trả lại kết quả cũ, chỉ có 1 task cho job đó. |
| **Kết quả thật** | Ca 13: jobId 39002, WebApi thử lại 1 lần (`Thu lai lan 1 sau 376 ms. Ly do: HTTP 500`), kết quả cuối 201 `replay=false`, `elapsedMs=381`. `GET /api/tasks` có `count=3`, trong đó **2 task** cùng job 39002: taskNo 2 và taskNo 3 (trùng lặp). Ca 15: jobId 39003, `Idempotency-Key: dtc245200390-bai-01`, WebApi thử lại 1 lần (`Thu lai lan 1 sau 1367 ms. Ly do: HTTP 500`), kết quả 200 `replay=true`, `elapsedMs=1372`. `GET /api/tasks` có `count=4`: job 39003 chỉ có **1 task** (taskNo 4). |
| **Giải thích** | `lose-reply` là bỏ sót khi gửi (send-omission): Backend đã tạo task nhưng phản hồi bị mất (trả 500). `StandardResilienceHandler` mặc định thử lại cả POST, nên một yêu cầu của người dùng biến thành nhiều lần gọi Backend. Ca 13 không có khóa → mỗi lần thử lại tạo thêm một task trùng, sau 3 lần thử lại WebApi trả 503. Ca 15 có `Idempotency-Key` → Backend nhận ra yêu cầu gửi lại (cùng khóa), trả lại kết quả cũ với `replay: true`, không tạo task mới → chỉ 1 task, phản hồi 200/201 thành công. Đây chính là tính **lũy đẳng** (idempotent): gửi một lần hay nhiều lần cho cùng một kết quả. |

### PT2 – EduSubmit: dừng Grading.Worker

| | Nội dung |
|---|---|
| **Dự đoán** | `submission-api`, `notification-api`, `rabbitmq` vẫn chạy. Bài nộp mới được nhận (202 Processing) và nằm chờ trong hàng đợi `edusubmit.grading.jobs` (Ready tăng, Consumers = 0). Máy khách chờ SignalR 15 giây rồi báo quá giờ. Bài nộp không mất. Khi bật lại worker, nó lấy bài trong hàng đợi chấm lần lượt, rồi máy khách nhận điểm. |
| **Kết quả thật** | Máy khách nộp 39003, chờ 15 giây rồi báo `Qua gio: khong nhan duoc ket qua cham cho submission 39003` (exit code 1). `rabbitmqctl list_queues`: `edusubmit.grading.jobs` có messages = **1**, consumers = **0**; `edusubmit.notification.events` messages = 0, consumers = 1. Bật lại worker: log chấm 39003 (09:36:02 → 09:36:04) score=8; máy khách nộp tiếp 39004 nhận điểm sau ~2 giây (score=8). |
| **Giải thích** | Đây là **lỗi một phần**: người dùng vẫn nộp được bài, API vẫn trả lời, nhưng không có ai chấm nên không có kết quả. Hàng đợi RabbitMQ là **bền** (durable, tin nhắn persistent): tin nhắn còn trong hàng đợi cho đến khi có consumer nhận và ack, nên bài nộp không mất khi worker tắt. Worker chấm theo thứ tự trong hàng đợi (FIFO, QoS 1). |

### PT3 – EduSubmit: dừng RabbitMQ

| | Nội dung |
|---|---|
| **Dự đoán** | Ca 9 (nộp bài khi RabbitMQ tắt): `Submission.Api` vẫn sống nhưng không gửi được job → trả 503 "Khong gui duoc job". Ca 1 (`GET /health`): vẫn 200 Healthy vì `/health` chỉ hỏi tiến trình còn trả lời, không hỏi RabbitMQ. Các container API vẫn `Up` nhưng có thể không còn healthy/không nhận được message. Bài nộp lúc đó không vào hàng đợi nên mất. Bật lại RabbitMQ khoảng 25–30 giây thì hàng đợi durable được tạo lại; các dịch vụ tự kết nối lại; nộp bài mới thành công, bài nộp lúc tắt không có điểm. |
| **Kết quả thật** | Ca 9 trả **503** `Khong gui duoc job`, detail `RabbitMQ (rabbitmq) khong san sang: BrokerUnreachableException`. Ca 1 (`GET /health`) vẫn **200 Healthy**. `docker compose ps`: submission-api và notification-api vẫn `Up (healthy)`, worker vẫn `Up` (log liên tục thử kết nối lại). Bật lại RabbitMQ, chờ ~35 giây thấy `(healthy)`; `realtime-client` nộp bài mới 39006 nhận điểm sau ~2 giây (score=8), hàng đợi có consumers = 1 trở lại. Bài nộp lúc RabbitMQ tắt bị từ chối ngay (503) nên không có trong hàng đợi và không bao giờ có điểm. |
| **Giải thích** | RabbitMQ là **phụ thuộc chung** của 3 dịch vụ. `/health` chỉ kiểm tra tiến trình còn sống (MapHealthChecks mặc định không có check nào) nên báo Healthy dù mất phụ thuộc; muốn biết "làm được việc không" phải có `/health/ready` gọi kiểm tra RabbitMQ. Ba dịch vụ dùng `AutomaticRecoveryEnabled` mặc định của RabbitMQ.Client nên tự kết nối lại khi broker trở lại. Bài nộp lúc RabbitMQ tắt bị lỗi ngay khi publish (503), không nằm trong hàng đợi nào nên không thể chấm lại. |

### PT4 – EduSubmit: đặt localhost cho worker

| | Nội dung |
|---|---|
| **Dự đoán** | Trong container, `localhost` là chính container worker, không phải RabbitMQ → worker không kết nối được, log báo lỗi kết nối rồi thoát (không restart vì chưa có `restart:`). `docker compose ps -a` thấy worker `Exited`. Các dịch vụ khác vẫn chạy vì không phụ thuộc worker. Sửa lại `rabbitmq` thì worker `Up` lại. |
| **Kết quả thật** | Đổi `RabbitMq__HostName: localhost` cho grading-worker, `docker compose up -d` tạo lại riêng container worker. Log worker: `Grading.Worker khoi dong. RabbitMQ=localhost, May=e3d225982333` rồi lặp `Mat ket noi RabbitMQ (None of the specified endpoints were reachable), thu lai sau 2 giay...`. Container vẫn `Up` (exit code 0) vì chương trình thử lại mãi, không chấm được bài nào. Ba dịch vụ còn lại vẫn chạy bình thường. Sửa lại `rabbitmq`, `up -d` → worker kết nối lại và chấm bài bình thường. |
| **Giải thích** | Mỗi container có network namespace riêng: `localhost` trỏ vào chính container đó. Ở Bài 7 chạy tay trên máy thật, worker và RabbitMQ cùng một máy nên `localhost` đúng; trong Docker Compose, worker phải gọi **tên service** `rabbitmq` (Docker DNS nội bộ dịch tên service ra IP container RabbitMQ). Cấu hình truyền qua biến môi trường `RabbitMq__HostName`, không sửa code. Sau PT4 đã sửa lại `rabbitmq`. |

## 5. Commit

Lịch sử commit tách theo từng bước (≥ 8 commit): O1, O3, O4, O5, O6, O7, O8, O9, O10, O11, E1, E2, E3, E4, E5, E6, E7, PT, README.

Không đưa `bin/`, `obj/` lên GitHub (đã có `.gitignore`). Có đưa `.env` (chứa MSSV).

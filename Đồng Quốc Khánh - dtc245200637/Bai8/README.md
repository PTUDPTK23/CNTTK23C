# Bài 8 – Báo cáo (Đồng Quốc Khánh – dtc245200637)

Thư mục này chỉ gồm Bài 8 (OpsDemo + EduSubmit Docker Compose), tách riêng khỏi bài kiểm tra Test02.

## 1. Phần 2 – OpsDemo (PI 8.2)

Mã nguồn đầy đủ ở `OpsDemo/` (bản cuối: WebApi = Bước O10, BackendWorker = Bước O6).

Kết quả chạy thật bằng `docker compose up -d --build`:
- `docker compose ps`: 2 container `opsdemo-dtc245200637-backendworker-1` và `opsdemo-dtc245200637-webapi-1`, cả hai **(healthy)**, cổng 5100 và 5000.
- `/health`, `/health/ready`: 200 Healthy.
- `/api/config`: `{"student":"dtc245200637","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"..."}`.
- `/api/status`: 200, `webapi` và `backend` là hai mã container khác nhau.
- Retry: 2 lần 503 → vẫn 200 sau 2440 ms, log có "Thu lai lan 1" và "Thu lai lan 2" (lý do HTTP 503). Slow 3 s → 200 sau 3348 ms, log có "Thu lai lan 1 ... TimeoutRejectedException". 10 lần 503 → 503 "Da thu toi da 4 lan trong 3341 ms. Loi cuoi: HttpRequestException".
- POST job bình thường: 201, `jobId` = 63701.
- JSON hỏng: 400.
- `docker compose stop backendworker`: log có "Worker dang dung (SIGTERM)... xu ly not 4 task, da xu ly 4 task. Tam biet!".

| Ảnh | Nội dung cần chụp | Trạng thái |
|---|---|---|
| B1 | 2 terminal `dotnet run` + phản hồi ca 4 (200, `"student":"dtc245200637"`) | chưa chụp |
| B2 | `docker compose ps` 2 container (healthy) + ca 3 `"runMode":"docker-compose"` | chưa chụp |
| B3 | Ca 6 (200, `elapsedMs > 1000`) + log `Thu lai lan 1`, `Thu lai lan 2` | chưa chụp |

### Tám kỹ thuật vận hành (giải thích ngắn)

1. **Cấu hình phân lớp**: `appsettings.json` → biến môi trường → dòng lệnh; nguồn nạp sau thắng. Tiền tố `DEMO_` cho phép ghi đè `RunMode` mà không sửa code.
2. **Health check**: `/health` hỏi "còn sống?"; `/health/ready` hỏi "làm được việc?" (gọi được Backend). Backend không chạy: `/health` vẫn 200, `/health/ready` trả 503.
3. **Log có cấu trúc**: `{Tag}`, `{Calls}`, `{ElapsedMs}` là cặp khóa–giá trị, có tiền tố `[dtc245200637]`.
4. **Dockerfile 2 giai đoạn**: build bằng SDK, chạy bằng aspnet/runtime (~340 MB). HEALTHCHECK gọi `dotnet <Dll> --health` vì image không có curl.
5. **Docker Compose**: `name: opsdemo-${MSSV}`; WebApi gọi Backend bằng tên service `backendworker:8080`, chờ `backendworker` healthy rồi mới chạy.
6. **Timeout + retry**: mỗi lần thử tối đa 2 s, tối đa 3 lần thử lại, chờ tăng dần ~1/2/4 s + jitter. Lỗi ngắn được che; lỗi dài vẫn trả 503 sau 4 lần thử.
7. **Idempotency-Key**: cùng khóa gửi lại thì Backend trả kết quả cũ (`replay: true`), không tạo task mới.
8. **Dừng êm**: `docker stop` gửi SIGTERM → `StopAsync` xử lý nốt task và log "Tam biet!"; `docker kill` → SIGKILL, mã thoát 137.

## 2. Phần 3 – EduSubmit trong Docker Compose (PI 8.3)

Code Bài 7 được chép vào `EduSubmitCompose/src`; `Submission.Api` và `Notification.Api` đã thêm `/health` (và chế độ `--health` cho Docker), trang chào Notification.Api có thêm `machine`.

Kết quả chạy thật:
- `docker compose --profile client build`: build đủ 4 image `edusubmit/...:bai8`.
- `docker compose up -d`: 4 container `edusubmit-dtc245200637-...`: rabbitmq, submission-api, notification-api (healthy), grading-worker (Up).
- `docker compose run --rm realtime-client`: nộp bài 63701, nhận điểm qua SignalR: `score=8`.
- ca 1, ca 2: 200 Healthy. ca 3: `student=dtc245200637`, `machine` là mã container.
- ca 4: 202 Processing, submissionId 63701. ca 5 (sau ~2 s): `{"submissionId":63701,"studentId":"dtc245200637","score":8,"status":"Graded"}`. ca 6: 200 Processing. ca 7: 404. ca 8: 400.

| Ảnh | Nội dung cần chụp | Trạng thái |
|---|---|---|
| B4 | `docker compose ps` 4 container, 3 (healthy) | chưa chụp |
| B5 | `docker compose run --rm realtime-client` nhận điểm + tab Connections trên RabbitMQ | chưa chụp |
| B6 | `requests.http` + phản hồi ca 5 (200, Graded) | chưa chụp |

## 3. Phần 4 – Phá thử

### PT1 – OpsDemo, Backend "mất phản hồi" (`lose-reply`)

- **Dự đoán (ca 13, không có Idempotency-Key):** WebApi thử lại POST sau 500. Backend đã tạo task ở lần 1 nên mỗi lần thử lại tạo thêm một task trùng. Dạng lỗi: send-omission (việc đã làm, phản hồi mất).
- **Kết quả thật (ca 13):** job 63702 bị tạo **2 task** (#2 và #3) trong `/api/tasks`. Lần đầu Backend trả 500, WebApi thử lại (log "Thu lai lan 1 ... HTTP 500") và lần 2 thành công 201. Tổng task sau ca 13 là 3 (gồm task #1 của job 63701).
- **Dự đoán (ca 15, có Idempotency-Key `dtc245200637-bai-01`):** các lần thử lại gửi cùng key; Backend nhận ra trùng khóa và trả lại task cũ (`replay: true`), nên chỉ có 1 task.
- **Kết quả thật (ca 15):** job 63703 chỉ có **1 task** (#4). Phản hồi 200 với `"replay":true`, log Backend ghi "TRUNG KHOA - tra lai ket qua cu". Tổng task vẫn là 4.
- **Giải thích:** WebApi mặc định thử lại cả POST, nên một thao tác không lũy đẳng bị nhân đôi. Idempotency-Key biến thao tác thành lũy đẳng: gửi lại cùng khóa không tạo thêm task. Vì vậy máy khách nên gửi khóa cho mọi POST tạo dữ liệu.

### PT2 – Dừng Grading.Worker

- **Dự đoán:** Worker dừng → hàng đợi `edusubmit.grading.jobs` giữ bài (Ready tăng, Consumers = 0). Máy khách chờ đến hết thời gian và báo quá giờ. Bài nộp không mất vì nằm bền trong hàng đợi RabbitMQ. Bật lại worker → bài được chấm theo thứ tự.
- **Kết quả thật:** chưa chạy thao tác này (chưa có ảnh PT2a, PT2b).

### PT3 – Dừng RabbitMQ

- **Dự đoán:** `POST /api/submissions` (ca 9) lỗi vì không gửi được job. `/health` của hai API vẫn 200 vì health chỉ hỏi tiến trình, không hỏi RabbitMQ. Bật lại RabbitMQ thì hoạt động lại; bài gửi lúc RabbitMQ tắt không có trong hệ thống.
- **Kết quả thật:** chưa chạy thao tác này (chưa có ảnh PT3a, PT3b).

### PT4 – Đặt `localhost` cho worker

- **Dự đoán:** Trong container, `localhost` là chính container worker, không có RabbitMQ ở đó → worker không kết nối được và thoát. Ở Bài 7 chạy tay, `localhost` đúng vì RabbitMQ chạy cùng máy; trong compose phải dùng tên service `rabbitmq`.
- **Kết quả thật:** chưa chạy thao tác này (chưa có ảnh PT4). `compose.yaml` đang để đúng `RabbitMq__HostName: rabbitmq`.

## 4. Ảnh cần nộp

Thư mục `anh/` cần: `B1.png` … `B6.png`, `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`.
Ghi chú: ảnh phải do bạn tự chụp khi hệ thống chạy trên máy bạn.

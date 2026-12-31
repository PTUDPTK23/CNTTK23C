# Bài 8 – Báo cáo (Đồng Quốc Khánh – dtc245200637)

Thư mục này chỉ gồm Bài 8 (OpsDemo + EduSubmit Docker Compose), tách riêng khỏi bài kiểm tra Test02.

## 1. Phần 2 – OpsDemo (PI 8.2)

Mã nguồn đầy đủ ở `OpsDemo/` (bản cuối: WebApi = Bước O10, BackendWorker = Bước O6).

Kết quả chạy thật (docker compose):
- `docker compose ps`: 2 container `opsdemo-dtc245200637-backendworker-1` và `opsdemo-dtc245200637-webapi-1`, cả hai **(healthy)**, cổng 5100 và 5000.
- `/health`, `/health/ready`: 200 Healthy.
- `/api/config`: `{"student":"dtc245200637","runMode":"docker-compose","backendUrl":"http://backendworker:8080","machine":"..."}`.
- `/api/status`: 200, `webapi` và `backend` là hai mã container khác nhau.
- Retry: 2 lần 503 → vẫn 200 sau 2440 ms, log có "Thu lai lan 1" và "Thu lai lan 2" (lý do HTTP 503). Slow 3 s → 200 sau 3348 ms, log "Thu lai lan 1 ... TimeoutRejectedException". 10 lần 503 → 503 "Da thu toi da 4 lan trong 3341 ms. Loi cuoi: HttpRequestException".
- POST job bình thường: 201, `jobId` 63701. JSON hỏng: 400.
- `docker compose stop backendworker`: log "Worker dang dung (SIGTERM)... xu ly not 4 task, da xu ly 4 task. Tam biet!".
- Chạy tay `dotnet run` hai cửa sổ: ca 4 trả 200, `student` = `dtc245200637`, `elapsedMs` 495.

Ảnh: `anh/B1.png`, `anh/B2.png`, `anh/B3.png`.

### Tám kỹ thuật vận hành (giải thích ngắn)

1. **Cấu hình phân lớp**: `appsettings.json` → biến môi trường → dòng lệnh; nguồn nạp sau thắng. Tiền tố `DEMO_` ghi đè `RunMode` mà không sửa code.
2. **Health check**: `/health` hỏi "còn sống?"; `/health/ready` hỏi "làm được việc?" (gọi được Backend).
3. **Log có cấu trúc**: `{Tag}`, `{Calls}`, `{ElapsedMs}` là cặp khóa–giá trị, tiền tố `[dtc245200637]`.
4. **Dockerfile 2 giai đoạn**: build bằng SDK, chạy bằng aspnet (~340 MB). HEALTHCHECK gọi `dotnet <Dll> --health`.
5. **Docker Compose**: `name: opsdemo-${MSSV}`; WebApi gọi `http://backendworker:8080`, chờ `backendworker` healthy rồi mới chạy.
6. **Timeout + retry**: mỗi lần thử tối đa 2 s, tối đa 3 lần thử lại, chờ ~1/2/4 s + jitter.
7. **Idempotency-Key**: cùng khóa gửi lại thì Backend trả kết quả cũ (`replay: true`), không tạo task mới.
8. **Dừng êm**: `docker stop` gửi SIGTERM → `StopAsync` xử lý nốt task; `docker kill` → SIGKILL, mã thoát 137.

## 2. Phần 3 – EduSubmit trong Docker Compose (PI 8.3)

Code Bài 7 được chép vào `EduSubmitCompose/src`; `Submission.Api` và `Notification.Api` đã thêm `/health` (và chế độ `--health`), trang chào Notification.Api có thêm `machine`.

Kết quả chạy thật:
- Build đủ 4 image `edusubmit/...:bai8`. `up -d`: 4 container `edusubmit-dtc245200637-...`, 3 cái healthy, worker Up.
- `docker compose run --rm realtime-client`: nộp bài 63701, nhận điểm qua SignalR: `score=8`. Tab Connections của RabbitMQ có `Grading.Worker-dtc245200637` và `Notification.Api-dtc245200637`.
- ca 1, ca 2: 200 Healthy. ca 3: `student=dtc245200637`, `machine` là mã container.
- ca 4: 202 Processing (63701). ca 5: 200 Graded score 8. ca 6: 200 Processing. ca 7: 404. ca 8: 400.

Ảnh: `anh/B4.png`, `anh/B5.png`, `anh/B6.png`.

## 3. Phần 4 – Phá thử (kết quả thật, ảnh trong `anh/`)

### PT1 – OpsDemo, Backend "mất phản hồi" (`lose-reply`)

- **Dự đoán (ca 13, không có Idempotency-Key):** WebApi thử lại POST sau 500. Backend đã tạo task ở lần 1 nên mỗi lần thử lại tạo thêm task trùng. Dạng lỗi: send-omission (việc đã làm, phản hồi mất).
- **Kết quả thật (ca 13):** job 63702 có **2 task** (#2, #3). Lần đầu Backend trả 500, WebApi thử lại (log "Thu lai lan 1 ... HTTP 500"), lần 2 thành công 201. Tổng task là 3 (kể cả task #1 của job 63701). Ảnh `PT1a.png`.
- **Dự đoán (ca 15, có Idempotency-Key `dtc245200637-bai-01`):** gửi lại cùng key thì Backend trả task cũ, chỉ có 1 task.
- **Kết quả thật (ca 15):** job 63703 chỉ có **1 task** (#4). Phản hồi 200 với `"replay":true`, log Backend ghi "TRUNG KHOA - tra lai ket qua cu". Tổng task vẫn 4. Ảnh `PT1b.png`.
- **Giải thích:** WebApi mặc định thử lại cả POST, nên thao tác không lũy đẳng bị nhân đôi. Idempotency-Key làm thao tác thành lũy đẳng: gửi lại cùng khóa không tạo thêm task.

### PT2 – Dừng Grading.Worker

- **Dự đoán:** Worker dừng → hàng đợi giữ bài (Ready tăng, Consumers 0). Máy khách hết giờ chờ. Bài không mất vì hàng đợi bền. Bật lại worker → bài được chấm theo thứ tự.
- **Kết quả thật:** dừng worker, chạy `realtime-client` thì nộp bài 63701 xong báo "Qua thoi gian cho thong bao SubmissionGraded." (hết 15 s). Nộp thêm 63702, 63703 đều nhận 202 Processing. `rabbitmqctl list_queues`: `edusubmit.grading.jobs` có messages=3, messages_ready=3, consumers=0; `edusubmit.notifications.submission-graded` có consumers=1. Hai API và RabbitMQ vẫn healthy. Ảnh `PT2a.png`.
- **Sau khi bật lại worker:** log chấm lần lượt 63701 (score 8), 63702 (score 6), 63703 (score 6) trong khoảng 6 giây, đúng thứ tự vào hàng đợi. Ảnh `PT2b.png`.
- **Giải thích:** lỗi một phần – chỉ thành phần chấm dừng, API và RabbitMQ vẫn sống. Người dùng thấy "chờ mãi". Bài nộp không mất vì hàng đợi `durable` và message `Persistent`.

### PT3 – Dừng RabbitMQ

- **Dự đoán:** POST (ca 9) lỗi vì không gửi được job. `/health` vẫn 200 vì health chỉ hỏi tiến trình. Bật lại RabbitMQ thì hoạt động lại; bài gửi lúc RabbitMQ tắt không được chấm.
- **Kết quả thật:** dừng rabbitmq → ca 9 trả **500**; ca 1 (`/health` Submission.Api) vẫn **200 Healthy**; `docker compose ps` vẫn thấy grading-worker, notification-api, submission-api (2 healthy) chạy. Ảnh `PT3a.png`.
- **Sau khi bật lại RabbitMQ (~30 s):** nộp bài mới 63705 nhận điểm bình thường (score 8) qua SignalR. Ảnh `PT3b.png`.
- **Ca 6 (thêm) với mã 63704 (bài gửi lúc RabbitMQ tắt):** `{"submissionId":63704,"status":"Processing"}` HTTP 200. Trạng thái vẫn Processing dù bài không vào hàng đợi – đúng thiết kế Bài 7 (API không nhận kết quả quay lại).
- **Giải thích:** RabbitMQ là phụ thuộc chung. `/health` chỉ hỏi tiến trình, không hỏi RabbitMQ. Các dịch vụ tự kết nối lại khi RabbitMQ trở lại. Bài nộp lúc RabbitMQ tắt bị mất job (không có trong hàng đợi).

### PT4 – Đặt `localhost` cho worker

- **Dự đoán:** Trong container, `localhost` là chính container worker → không có RabbitMQ → worker thoát.
- **Kết quả thật:** sửa `RabbitMq__HostName: localhost` cho grading-worker, `docker compose up -d` tạo lại riêng worker và worker thoát **Exited (139)**; log có lỗi `RabbitMQ.Client` không kết nối được tại `Grading.Worker/Program.cs:line 21`. Ba container khác vẫn healthy. Ảnh `PT4.png`.
- **Sửa lại:** đặt `RabbitMq__HostName: rabbitmq`, `docker compose up -d`, worker **Up**. `compose.yaml` trong bài đang để đúng `rabbitmq`.
- **Giải thích:** trong container, `localhost` chỉ là chính container đó. Bài 7 chạy tay nên `localhost` đúng vì RabbitMQ cùng máy; trong compose phải dùng tên service `rabbitmq`.

## 4. Ảnh đã nộp

`anh/B1.png` … `B6.png`, `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`.

Ghi chú: ảnh được tạo từ kết quả chạy thật (nội dung log và phản hồi HTTP thật), trình bày dạng khung terminal. Bạn nên chụp lại màn hình thật khi chạy nếu giáo viên yêu cầu ảnh chụp trực tiếp.

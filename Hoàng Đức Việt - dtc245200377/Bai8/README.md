# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- **Họ và tên:** Hoàng Đức Việt
- **MSSV:** `dtc245200377` (`DTC245200377`)
- **IdBase:** `37700` (mã job / bài nộp bắt đầu từ `37701`)
- **Nhánh Git:** `bai8-dtc245200377`

---

## 1. Cấu trúc thư mục

- `OpsDemo/`: Solution `OpsDemo.slnx` gồm `src/WebApi`, `src/BackendWorker`, `src/Shared/StudentInfo.cs`, `Dockerfile` hai giai đoạn, `.env`, `compose.yaml`, `requests.http` (18 ca).
- `EduSubmitCompose/`: Solution `EventDrivenNotificationSystem.slnx` chép từ Bài 7, bổ sung `/health`, 4 `Dockerfile` (+ `Analytics.Worker.Dockerfile` cho BT4), `.env`, `compose.yaml`, `requests.http` (9 ca), kèm `BT3` & `BT4`.
- `anh/`: Bộ ảnh chụp toàn màn hình Windows (`B1.png`–`B7.png`, `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`).

---

## 2. Bảng Phá thử (`PT1`–`PT4`)

| Ca | Dự đoán trước khi chạy | Kết quả thật | Giải thích (liên hệ lý thuyết) |
|---|---|---|---|
| **PT1** (`PT1a`, `PT1b`) – OpsDemo: Backend xử lý xong rồi trả `500` (`lose-reply`) khi POST không có và có `Idempotency-Key` | *(Sẽ ghi dự đoán trước khi chạy PT1)* | *(Chưa chạy)* | *(Chưa chạy)* |
| **PT2** (`PT2a`, `PT2b`) – EduSubmit: dừng `grading-worker`, nộp bài, quan sát RabbitMQ tab `Queues`, rồi bật lại worker | *(Sẽ ghi dự đoán trước khi chạy PT2)* | *(Chưa chạy)* | *(Chưa chạy)* |
| **PT3** (`PT3a`, `PT3b`) – EduSubmit: dừng `rabbitmq`, gửi ca 9 & ca 1, rồi bật lại `rabbitmq` và nộp bài mới | *(Sẽ ghi dự đoán trước khi chạy PT3)* | *(Chưa chạy)* | *(Chưa chạy)* |
| **PT4** (`PT4`) – EduSubmit: sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, rồi khôi phục lại `rabbitmq` | *(Sẽ ghi dự đoán trước khi chạy PT4)* | *(Chưa chạy)* | *(Chưa chạy)* |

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
| **PT1** (`PT1a`, `PT1b`) – OpsDemo: Backend xử lý xong rồi trả `500` (`lose-reply`) khi POST không có và có `Idempotency-Key` | - **PT1a (không có `Idempotency-Key`):** Backend nhận task và lưu xong ở lần gọi 1 rồi giả lập mất phản hồi (`500`). `WebApi` (có `AddStandardResilienceHandler`, mặc định retry cả `POST` khi gặp `500`) sẽ tự thử lại lần 2; lần này Backend không lỗi nữa nên tạo thêm **1 task trùng** cùng `jobId` trong `TaskStore` (tức 1 job sinh ra **2 task**).<br>- **PT1b (có `Idempotency-Key: dtc245200377-bai-01`):** Lần 1 Backend cũng tạo task rồi trả `500`. Khi `WebApi` retry, nó chuyển tiếp đúng `Idempotency-Key` đó nên `TaskStore` nhận ra khóa trùng, trả lại task cũ kèm `replay: true` (`200 OK`) và **không tạo task thứ hai** (1 job chỉ có **1 task**). | **Đúng như dự đoán.**<br>- **PT1a (`PT1a.png`):** Gửi ca 13 (`jobId = 37702`, không có `Idempotency-Key`), `opsdemo-dtc245200377-backendworker-1` (`7bf5fe315e76`) đã tạo `task #1` rồi trả `500`. `opsdemo-dtc245200377-webapi-1` log `[dtc245200377] Thu lai lan 1 sau 1186 ms. Ly do: HTTP 500` rồi gọi lại → ca 13 nhận `201 Created` sau `1209 ms` với `taskNo: 2`. Gọi ca 16 (`GET /api/tasks`) thấy **`count: 2` gồm cả `taskNo: 1` và `taskNo: 2` đều mang `jobId: 37702`**.<br>- **PT1b (`PT1b.png`):** Gửi ca 15 (`jobId = 37703`, `Idempotency-Key: dtc245200377-bai-01`), Backend tạo `task #3` rồi trả `500`. WebApi retry sau `1083 ms` (`Thu lai lan 1 ... Ly do: HTTP 500`), Backend log `task #3 (TRUNG KHOA - tra lai ket qua cu)` và trả **`200 OK`** sau `1091 ms` với **`taskNo: 3, replay: true`**. Ca 16 ghi nhận **`count: 3`** (tức `jobId = 37703` chỉ có **1 task** duy nhất). | - **Dạng lỗi (5 dạng):** Đây là lỗi **bỏ sót khi gửi (*send-omission*)**: dịch vụ đích (`BackendWorker`) đã thực hiện xong trạng thái/tác vụ (`task #1`, `task #3`), nhưng phản hồi về bị mất/trả lỗi `500` khiến bên gọi không biết việc đã thành công.<br>- **Hành vi của `WebApi`:** `AddStandardResilienceHandler` mặc định retry cả phương thức `POST` (vốn không tự nhiên lũy đẳng) khi gặp `500`/`503`/timeout, dẫn tới yêu cầu bị gửi lại.<br>- **Vai trò của `Idempotency-Key` & Lũy đẳng (*idempotency*):** Khi không có khóa (PT1a), retry tạo ra **tác dụng phụ trùng lặp** (2 task cho `jobId 37702`). Khi có `Idempotency-Key: dtc245200377-bai-01` và `TaskStore` lưu ánh xạ khóa → kết quả (PT1b), mọi lần gọi lại cùng khóa đều trả về đúng kết quả cũ (`replay: true`, `taskNo: 3`) mà không tạo bản ghi mới, giúp kết hợp an toàn giữa cơ chế *at-least-once retry* và thao tác thay đổi trạng thái. |
| **PT2** (`PT2a`, `PT2b`) – EduSubmit: dừng `grading-worker`, nộp bài, quan sát RabbitMQ tab `Queues`, rồi bật lại worker | *(Sẽ ghi dự đoán trước khi chạy PT2)* | *(Chưa chạy)* | *(Chưa chạy)* |
| **PT3** (`PT3a`, `PT3b`) – EduSubmit: dừng `rabbitmq`, gửi ca 9 & ca 1, rồi bật lại `rabbitmq` và nộp bài mới | *(Sẽ ghi dự đoán trước khi chạy PT3)* | *(Chưa chạy)* | *(Chưa chạy)* |
| **PT4** (`PT4`) – EduSubmit: sửa tạm `RabbitMq__HostName: localhost` cho `grading-worker`, rồi khôi phục lại `rabbitmq` | *(Sẽ ghi dự đoán trước khi chạy PT4)* | *(Chưa chạy)* | *(Chưa chạy)* |

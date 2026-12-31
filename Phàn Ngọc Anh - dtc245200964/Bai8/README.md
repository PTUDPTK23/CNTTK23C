# Bài 8 – Vận hành hệ thống phân tán: Nhiều tiến trình, Docker Compose, Quan sát và Xử lý lỗi

## Thông tin sinh viên
- **Họ và tên:** Phàn Ngọc Anh
- **MSSV:** `dtc245200964`
- **Lớp:** CNTT K23C
- **Học phần:** Phát triển ứng dụng phân tán (PI 8.2 – 8.3)

---

## 1. Cấu trúc thư mục bài nộp

```text
Bai8/
├── OpsDemo/               # Phần 2: WebApi + BackendWorker (8 kỹ thuật vận hành)
├── EduSubmitCompose/      # Phần 3: Hệ thống EduSubmit chạy bằng Docker Compose
├── anh/                   # Ảnh minh chứng B1–B6 và phá thử PT1–PT4
└── README.md              # Báo cáo kết quả và giải thích phá thử
```

---

## 2. Tổng hợp ảnh minh chứng (B1 – B6)

| Ảnh | Bước | Nội dung minh chứng | Tệp ảnh |
| --- | --- | --- | --- |
| **B1** | O3 | Chạy tay 2 tiến trình `dotnet run` (BackendWorker + WebApi), ca 4 trả 200 kèm MSSV | ![B1](anh/B1.png) |
| **B2** | O8 | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-<MSSV>-...`, ca 3 trả `runMode: "docker-compose"` | ![B2](anh/B2.png) |
| **B3** | O9 | Ca 6 trả 200 (`elapsedMs > 1000`), log `webapi` hiện `Thu lai lan 1`, `Thu lai lan 2` mang `[MSSV]` | ![B3](anh/B3.png) |
| **B4** | E5 | `docker compose ps` thấy 4 container `edusubmit-<MSSV>-...` (3 healthy), hiển thị cột `PORTS` | ![B4](anh/B4.png) |
| **B5** | E6 | `docker compose run --rm realtime-client` nhận điểm qua SignalR + RabbitMQ tab `Connections` mang MSSV và `rabbit@rmq-<MSSV>` | ![B5](anh/B5.png) |
| **B6** | E7 | `requests.http` bên trái + phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"<MSSV>"`) bên phải | ![B6](anh/B6.png) |

---

## 3. Kết quả Phá thử (PT1 – PT4)

> **Lưu ý khi hoàn thiện:** Điền **số liệu thật** quan sát được trên máy bạn (mã job, mã bài nộp, thời gian, tên container) vào các mục `<Điền số liệu thực tế>`.

### PT1 – OpsDemo: Backend làm xong nhưng “mất phản hồi” (`lose-reply`)

| Mục | PT1a (Không có `Idempotency-Key` – ca 12, 13, 16) | PT1b (Có `Idempotency-Key` – ca 14, 15, 16) |
| --- | --- | --- |
| **Dự đoán (trước khi chạy)** | Backend xử lý xong task rồi trả HTTP 500; WebApi tự động retry POST thêm lần nữa nên Backend tạo trùng 2 task cho cùng một job. | Backend xử lý xong task lần đầu rồi trả 500; WebApi retry mang cùng header `Idempotency-Key` nên Backend nhận ra khóa trùng và trả lại kết quả cũ, không tạo thêm task mới. |
| **Kết quả thật (điền sau khi chạy)** | - Mã job ca 13: `<Điền jobId>`<br>- Phản hồi ca 13: `<201 Created, elapsedMs=...>`<br>- Ca 16 (`GET /api/tasks`): xuất hiện **2 task** (`taskNo=...` và `taskNo=...`) có cùng `jobId`. | - Mã job ca 15: `<Điền jobId>`, `Idempotency-Key`: `<MSSV>-bai-01`<br>- Phản hồi ca 15: `<200 OK, replay: true, elapsedMs=...>`<br>- Ca 16 (`GET /api/tasks`): chỉ tạo đúng **1 task** (`taskNo=...`) cho `jobId` này. |
| **Ảnh minh chứng** | ![PT1a](anh/PT1a.png) | ![PT1b](anh/PT1b.png) |

**Giải thích PT1:**
- **Dạng lỗi:** Đây là lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán — máy chủ (`BackendWorker`) đã thực hiện xong thao tác nghiệp vụ (lưu task vào `TaskStore`), nhưng phản hồi bị mất/trả lỗi 500 trên đường về khiến máy khách không biết việc đã thành công hay chưa.
- **Hành vi của WebApi:** Bộ chịu lỗi `AddStandardResilienceHandler` mặc định **thử lại cả phương thức `POST`** khi gặp HTTP 500, nên `WebApi` tự động gửi lại yêu cầu `POST /api/tasks` cho cùng `jobId`.
- **Số task & vai trò của `Idempotency-Key` (tính lũy đẳng):**
  - Ở **PT1a** (không có khóa), mỗi lần gửi lại được `BackendWorker` coi là yêu cầu mới nên tạo **2 task trùng nhau** cho 1 job.
  - Ở **PT1b** (có `Idempotency-Key`), `WebApi` chuyển tiếp header sang `BackendWorker`. Nhờ kiểm tra từ điển `_byKey`, thao tác tạo task trở nên **lũy đẳng (idempotent)**: thực hiện lại nhiều lần với cùng khóa chỉ sinh ra **đúng 1 task** và trả lại kết quả cũ (`replay: true`).

---

### PT2 – EduSubmit: Dừng `Grading.Worker`

- **Dự đoán (trước khi chạy):** `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn hoạt động bình thường. Khi nộp bài, API vẫn trả `202 Processing`, nhưng `realtime-client` chờ hết 15 giây vẫn không nhận được điểm vì không có worker chấm; các bài nộp được giữ lại trong hàng đợi `edusubmit.grading.jobs`. Khi bật lại `grading-worker`, các bài tồn đọng sẽ lần lượt được chấm.
- **Kết quả thật (điền sau khi chạy):**
  - Container dừng: `edusubmit-<MSSV>-grading-worker-1`.
  - `realtime-client` (`--no-deps`) nộp submission `<Điền mã>`: nhận `202 Processing`, chờ hết 15 giây báo quá giờ.
  - Gửi thêm ca 4 hai lần tạo thêm 2 bài nộp `<Điền 2 mã>`.
  - Trên RabbitMQ tab `Queues` → `edusubmit.grading.jobs`: cột `Consumers = 0`, cột `Ready = 3`.
  - Sau khi `docker compose start grading-worker`: log worker chấm lần lượt 3 bài `<Điền 3 mã và mốc giờ>` theo đúng thứ tự FIFO.
- **Ảnh minh chứng:**
  - ![PT2a](anh/PT2a.png)
  - ![PT2b](anh/PT2b.png)

**Giải thích PT2:**
- **Lỗi một phần (partial failure):** Chỉ `Grading.Worker` dừng; `Submission.Api`, `Notification.Api` và `RabbitMQ` vẫn sống và tiếp nhận yêu cầu nộp bài của người dùng (`202 Processing`), hệ thống không sập toàn bộ.
- **Bài nộp không bị mất nhờ hàng đợi bền (durable queue):** Hàng đợi `edusubmit.grading.jobs` được khai báo `durable: true` và thông điệp có `Persistent = true`, nên RabbitMQ giữ an toàn các bài nộp chờ sẵn khi chưa có consumer (`Consumers = 0`).
- **Thứ tự chấm:** Ngay khi `grading-worker` khởi động lại, nó kết nối lại hàng đợi và xử lý toàn bộ bài tồn đọng theo thứ tự vào trước ra trước (FIFO), phát sự kiện chấm điểm để `Notification.Api` lưu kết quả.

---

### PT3 – EduSubmit: Dừng `RabbitMQ`

- **Dự đoán (trước khi chạy):** Vì `RabbitMQ` là hạ tầng trung gian dùng chung, khi dừng `rabbitmq`, ca 9 (`POST /api/submissions`) sẽ thất bại (lỗi 500 hoặc không gửi được job). Tuy nhiên ca 1 (`GET /health` của `Submission.Api`) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra tiến trình web còn sống chứ không kiểm tra kết nối RabbitMQ. Sau khi bật lại `rabbitmq`, nộp bài mới sẽ hoạt động trở lại.
- **Kết quả thật (điền sau khi chạy):**
  - Sau `docker compose stop rabbitmq`:
    - Ca 9 (`POST /api/submissions`): trả mã `<Điền mã HTTP, ví dụ 500>`.
    - Ca 1 (`GET /health`): vẫn trả `200 Healthy`.
    - `docker compose ps`: `submission-api` và `notification-api` vẫn hiển thị `Up (healthy)`, `rabbitmq` đã dừng.
  - Sau `docker compose start rabbitmq` (chờ ~25–30s):
    - Nộp bài mới `<Điền submissionId mới>`: `<Điền kết quả: chấm xong score=8 hay cần khởi động lại dịch vụ nào>`.
    - Kiểm tra ca 6 với mã bài nộp ở bước 2 (`<Điền submissionId cũ>`): trạng thái `<Điền trạng thái quan sát được>`.
- **Ảnh minh chứng:**
  - ![PT3a](anh/PT3a.png)
  - ![PT3b](anh/PT3b.png)

**Giải thích PT3:**
- **Phụ thuộc chung (shared dependency / single point of failure):** Cả `Submission.Api`, `Grading.Worker` và `Notification.Api` đều giao tiếp qua `RabbitMQ`. Khi RabbitMQ tắt, luồng gửi job và truyền sự kiện chấm điểm bị gián đoạn.
- **`/health` hỏi gì và không hỏi gì:** Endpoint `/health` chỉ là **liveness check** ("tiến trình còn sống không?"), không kiểm tra phụ thuộc RabbitMQ, nên `Submission.Api` vẫn báo `200 Healthy` dù không thể xuất bản thông điệp. Muốn phát hiện mất RabbitMQ cần readiness check (`/health/ready`).
- **Khả năng tự kết nối lại & bài nộp lúc RabbitMQ tắt:** Nhờ `AutomaticRecoveryEnabled = true` (hoặc tạo lại kết nối khi publish), sau khi RabbitMQ hoạt động trở lại các dịch vụ tự phục hồi kết nối; bài nộp lúc RabbitMQ tắt không đẩy được vào hàng đợi nên sẽ kẹt ở trạng thái `Processing` (hoặc không được tạo nếu lỗi xảy ra trước khi lưu).

---

### PT4 – EduSubmit: Đặt `RabbitMq__HostName: localhost` cho `grading-worker`

- **Dự đoán (trước khi chạy):** Container `grading-worker` khởi động lên sẽ bị lỗi không kết nối được RabbitMQ (`Connection refused` tới `127.0.0.1:5672`) và thoát với mã lỗi khác 0 (`Exited (134)` hoặc `Exited (1)`).
- **Kết quả thật (điền sau khi chạy):**
  - Sửa tạm `RabbitMq__HostName: localhost` trong `EduSubmitCompose/compose.yaml` rồi chạy `docker compose up -d`.
  - `docker compose ps -a`: `edusubmit-<MSSV>-grading-worker-1` ở trạng thái `Exited (<Điền mã thoát>)`.
  - `docker compose logs grading-worker`: xuất hiện ngoại lệ `BrokerUnreachableException` / `SocketException` (`Connection refused`) khi kết nối tới `localhost:5672`.
  - Đã sửa lại `RabbitMq__HostName: rabbitmq`, chạy lại `docker compose up -d` và xác nhận `grading-worker` ở trạng thái `Up`.
- **Ảnh minh chứng:**
  - ![PT4](anh/PT4.png)

**Giải thích PT4:**
- **`localhost` trong container là gì:** Mỗi container có network namespace (card mạng và địa chỉ IP) riêng giống như một máy độc lập. Vì vậy `localhost` bên trong `grading-worker` trỏ vào **chính container `grading-worker`**, nơi không có RabbitMQ nào chạy ở cổng `5672`.
- **Vì sao Bài 7 dùng `localhost` vẫn chạy:** Ở Bài 7, `Grading.Worker` chạy trực tiếp trên máy thật (Windows) còn container RabbitMQ mở cổng `-p 5672:5672` ra máy thật, nên `localhost:5672` trên máy thật đi tới được RabbitMQ.
- **Tên service trong Docker Compose:** Trong mạng nội bộ của Docker Compose, Docker cung cấp DNS nội bộ phân giải theo **tên service**, vì thế `grading-worker` phải dùng `RabbitMq__HostName: rabbitmq` để tìm đúng container `rabbitmq`.

---

## 4. Lệnh chạy nhanh

### OpsDemo
```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps
docker compose logs -f webapi
docker compose down
```

### EduSubmitCompose
```powershell
cd EduSubmitCompose
docker compose --profile client build
docker compose up -d
docker compose ps
docker compose run --rm realtime-client
docker compose down
```

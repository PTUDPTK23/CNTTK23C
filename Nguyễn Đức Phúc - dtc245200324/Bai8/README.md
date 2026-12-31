# Bài 8 – Vận hành hệ thống phân tán với Docker Compose

- **Sinh viên:** Nguyễn Đức Phúc
- **MSSV:** `dtc245200324`
- **Mã job / bài nộp bắt đầu:** `32401`

---

## 1. Bảng ảnh từng bước (B1–B6)

| Ảnh | Bước | Nội dung cần thấy | Ảnh chụp |
|---|---|---|---|
| B1 | O3 – Chạy tay `OpsDemo` | 2 terminal `dotnet run` (`BackendWorker`, `WebApi`) và phản hồi ca 4 (`200`, `"student":"dtc245200324"`) | ![B1](anh/B1.png) |
| B2 | O8 – `OpsDemo` trên Compose | `docker compose ps` thấy 2 container `(healthy)` tên `opsdemo-dtc245200324-...` và phản hồi ca 3 có `"runMode":"docker-compose"` | ![B2](anh/B2.png) |
| B3 | O9 – Timeout + Retry | Phản hồi ca 6 (`200`, `elapsedMs > 1000`) và log `docker compose logs -f webapi` có `Thu lai lan 1`, `Thu lai lan 2` mang `[dtc245200324]` | ![B3](anh/B3.png) |
| B4 | E5 – `EduSubmitCompose` | `docker compose ps` thấy 4 container `edusubmit-dtc245200324-...`, 3 `(healthy)`, cột `PORTS` | ![B4](anh/B4.png) |
| B5 | E6 – Máy khách container | `docker compose run --rm realtime-client` nhận điểm `32401` và tab Connections có `Grading.Worker-dtc245200324`, `Notification.Api-dtc245200324`, góc phải `rabbit@rmq-dtc245200324` | ![B5](anh/B5.png) |
| B6 | E7 – `requests.http` | VS Code: `requests.http` bên trái, phản hồi ca 5 (`200`, `"status":"Graded"`, `"studentId":"dtc245200324"`) bên phải | ![B6](anh/B6.png) |

---

## 2. Bảng phá thử (PT1–PT4)

| # | Thao tác | Dự đoán (TRƯỚC khi chạy) | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1a | `OpsDemo`: bật `lose-reply` (ca 12) rồi gửi `POST /api/jobs` **không có** `Idempotency-Key` (ca 13), xem ca 16 | `BackendWorker` xử lý tạo task rồi mới trả 500; `WebApi` thấy lỗi 500 nên tự retry thêm, làm tạo **nhiều task trùng** cho cùng 1 job | Ca 13 trả `201` với `jobId: 32401`, `taskNo: 2`, `replay: false` sau `950 ms`. Log `webapi-1` ghi `Thu lai lan 1 sau 690 ms. Ly do: HTTP 500`. Ca 16 (`GET /api/tasks`) thấy `count: 2` với **2 task trùng nhau** (`taskNo: 1` và `taskNo: 2`) cùng `jobId: 32401` | Đây là lỗi *send-omission* (xử lý xong nhưng mất phản hồi). `StandardResilienceHandler` mặc định retry cả `POST`; vì không có `Idempotency-Key` nên lần thử lại tạo thêm 1 task mới giống hệt trong `TaskStore`. | ![PT1a](anh/PT1a.png) |
| PT1b | Bật `lose-reply` (ca 14) rồi gửi `POST /api/jobs` **có** `Idempotency-Key: dtc245200324-bai-01` (ca 15), xem ca 16 | Lần đầu tạo task và trả 500; khi `WebApi` retry với cùng `Idempotency-Key`, Backend nhận ra khóa trùng và **trả kết quả cũ (`replay: true`), không tạo task mới** | Ca 15 trả `200` với `jobId: 32402`, `taskNo: 3`, `replay: true` sau `960 ms`. Log `webapi-1` ghi `Thu lai lan 1 sau 949 ms. Ly do: HTTP 500`. Ca 16 thấy `count: 3`, chỉ có **1 task duy nhất** (`taskNo: 3`) cho `jobId: 32402` | Nhờ header `Idempotency-Key` lưu trong `TaskStore._byKey`, thao tác tạo task trở nên **lũy đẳng** (*idempotent*): `WebApi` retry an toàn khi mất phản hồi mà không sinh dữ liệu trùng. | ![PT1b](anh/PT1b.png) |
| PT2 | Dừng `grading-worker`, chạy `realtime-client --no-deps` (`32403`) và gửi ca 4 thêm 2 lần (`32404`, `32405`); kiểm tra hàng đợi rồi `start` lại worker | `Submission.Api` vẫn nhận bài `202 Processing`, bài nằm chờ trong hàng đợi bền `edusubmit.grading.jobs`, không mất. Khi bật lại worker, các bài được chấm lần lượt | `realtime-client` nộp `32403` (`Processing`) rồi quá giờ 15s; ca 4 nộp `32404`, `32405` đều `202 Processing`. Hàng đợi `edusubmit.grading.jobs` có `Ready = 3, Consumers = 0`. Sau `docker compose start grading-worker`, log worker chấm đủ cả 3 bài theo đúng thứ tự: `32403` (`score=8`, `09:12:23`), `32404` (`score=3`, `09:12:25`), `32405` (`score=3`, `09:12:27`) | Minh họa **lỗi một phần** (*partial failure*): khi worker chết, `Submission.Api` vẫn sống và nhận bài bình thường; hàng đợi bền (`durable: true`) giữ nguyên 3 job đến khi worker sống lại và xử lý tuần tự. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Dừng `rabbitmq`, gửi ca 9 rồi ca 1, xem `docker compose ps`; sau đó `start` lại `rabbitmq`, chờ ~25s và nộp bài mới | Ca 9 (`POST /api/submissions`) lỗi 500 vì không kết nối được RabbitMQ, nhưng ca 1 (`/health`) vẫn `200 Healthy`. Khi bật lại RabbitMQ, bài mới nộp và chấm bình thường | Ca 9 trả `500 Internal Server Error`, nhưng ca 1 (`/health`) vẫn trả `200 Healthy`; `docker compose ps` chỉ còn 3 container `.NET` đang `Up`. Sau khi `start rabbitmq` và chờ 25s, `realtime-client` nộp `32407` và nhận `score=8` qua SignalR sau 3s | RabbitMQ là phụ thuộc chung; `/health` chỉ kiểm tra tiến trình `Submission.Api` còn sống nên vẫn trả `200` dù không gửi được job. Khi RabbitMQ lên lại, kết nối phục hồi và hệ thống chạy bình thường. | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| PT4 | Sửa `RabbitMq__HostName: localhost` cho `grading-worker` trong `compose.yaml`, `up -d`, xem `ps -a` & log rồi sửa lại `rabbitmq` | `grading-worker` lỗi kết nối và thoát (`Exited`) vì trong container, `localhost` là chính container đó chứ không phải container `rabbitmq` | `edusubmit-dtc245200324-grading-worker-1` thoát với trạng thái `Exited (139)` sau 4 giây; log báo lỗi kết nối RabbitMQ tại `Program.cs:line 20`. Sau khi sửa lại `rabbitmq` và `up -d`, worker trở lại `Up` bình thường | Trong mạng Docker Compose, mỗi container là một máy riêng nên `localhost` chỉ chính nó; muốn gọi sang RabbitMQ phải dùng **tên service** (`rabbitmq`), khác với khi chạy tay trên cùng máy thật ở Bài 7. | ![PT4](anh/PT4.png) |

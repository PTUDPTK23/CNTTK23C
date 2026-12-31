# Bài 8 – Vận hành hệ thống phân tán: nhiều tiến trình, Docker Compose, quan sát và xử lý lỗi

- Họ tên: Đinh Bách Hợp
- MSSV: `dtc245201006`

---

## Phần 4 – Phá thử (PT1 – PT4)

### PT1 – OpsDemo: Backend làm xong nhưng "mất phản hồi" (`lose-reply`)

- **Dự đoán:**
  - **PT1a (không có `Idempotency-Key`):** Khi bật `lose-reply` 1 lần, `BackendWorker` sẽ xử lý và tạo task rồi mới trả HTTP `500`. `WebApi` đang gắn `AddStandardResilienceHandler` (mặc định retry cả phương thức `POST` khi gặp `5xx`), nên `WebApi` sẽ tự gửi lại yêu cầu lần nữa. Vì không có khóa chống trùng, `BackendWorker` sẽ tạo thêm một task mới giống hệt cho cùng một job (bị trùng thành 2 task).
  - **PT1b (có `Idempotency-Key`):** `WebApi` vẫn retry khi nhận `500` ở lần đầu, nhưng nhờ header `Idempotency-Key` được chuyển tiếp sang `BackendWorker`, `TaskStore` nhận ra khóa đã tồn tại nên trả lại kết quả cũ (`replay: true`, HTTP `200 OK`) chứ không tạo thêm task thứ hai.

- **Kết quả thật:**
  - **PT1a (`jobId = 100602`, không có `Idempotency-Key`):**
    - Sau khi bật `lose-reply x 1` (`POST /admin/fault`), gửi `POST /api/jobs` (`"title": "Nop bai khong co khoa"`): phản hồi trả về `HTTP/1.1 201 Created` sau `607 ms` với `taskNo: 2`, `replay: false`, `backend: "eac8d4d1fcd4"`.
    - Log container `opsdemo-dtc245201006-webapi-1` ghi: `[dtc245201006] Thu lai lan 1 sau 550 ms. Ly do: HTTP 500`, sau đó `POST /api/jobs job=100602 key=(khong co) -> Backend 201 sau 607 ms`.
    - Gọi `GET /api/tasks` cho thấy `"count": 2` với **2 task trùng nhau** (`taskNo: 1` và `taskNo: 2`) đều thuộc cùng `jobId: 100602`.
  - **PT1b (`jobId = 100603`, có `Idempotency-Key: dtc245201006-bai-01`):**
    - Bật lại `lose-reply x 1`, gửi `POST /api/jobs` kèm `Idempotency-Key: dtc245201006-bai-01` (`"title": "Nop bai co khoa"`): phản hồi trả về `HTTP/1.1 200 OK` sau `659 ms` với `taskNo: 3`, `replay: true`.
    - Log `webapi-1` ghi: `[dtc245201006] Thu lai lan 1 sau 652 ms. Ly do: HTTP 500`, sau đó `POST /api/jobs job=100603 key=dtc245201006-bai-01 -> Backend 200 sau 658 ms`.
    - Gọi `GET /api/tasks` cho thấy `"count": 3`: `jobId: 100603` chỉ có **đúng 1 task** (`taskNo: 3`), không bị tạo trùng.

- **Giải thích:**
  - Đây là dạng lỗi **bỏ sót khi gửi (send-omission)** trong 5 dạng lỗi phân tán: máy chủ (`BackendWorker`) đã thực hiện xong thao tác ghi/tạo task nhưng phản hồi bị mất trên đường về (mô phỏng bằng HTTP `500`), khiến bên gọi (`WebApi`) không biết việc đã xong hay chưa.
  - Do `AddStandardResilienceHandler` mặc định retry mọi lỗi tạm thời (`5xx`) kể cả với `POST`, `WebApi` đã tự gửi lại đúng request đó sau thời gian backoff (~550–652 ms).
  - Với `jobId = 100602` không có khóa, mỗi lần gọi đều tạo một bản ghi mới → sinh ra 2 task trùng. Khi gắn `Idempotency-Key` (`dtc245201006-bai-01`), máy chủ tra cứu trong `ConcurrentDictionary _byKey` thấy khóa đã được xử lý rồi nên trả lại kết quả cũ (`replay: true`, `200 OK`) thay vì tạo mới. Nhờ đó thao tác `POST` đạt tính **lũy đẳng (idempotency)**: gửi 1 lần hay retry nhiều lần đều cho cùng một trạng thái dữ liệu.

![PT1a – POST không có Idempotency-Key khi bật lose-reply tạo trùng 2 task cho jobId 100602](anh/PT1a.png)

![PT1b – POST có Idempotency-Key dtc245201006-bai-01 chỉ tạo 1 task (replay: true) cho jobId 100603](anh/PT1b.png)

---

### PT2 – EduSubmit: dừng `Grading.Worker`

- **Dự đoán:** Khi dừng `grading-worker`, các dịch vụ còn lại (`submission-api`, `notification-api`, `rabbitmq`) vẫn sống nên người dùng vẫn nộp bài nhận `202 Processing` bình thường. Máy khách `realtime-client` (chạy với `--no-deps` để Compose không tự bật lại worker) sẽ không nhận được điểm và báo quá thời gian chờ sau 15 giây. Các job nộp bài sẽ nằm chờ an toàn trong hàng đợi bền `edusubmit.grading.jobs` trên RabbitMQ; khi bật lại `grading-worker`, worker sẽ tự lấy và chấm bù hết theo đúng thứ tự nộp.

- **Kết quả thật:**
  - Sau lệnh `docker compose stop grading-worker` (dừng `edusubmit-dtc245201006-grading-worker-1`), chạy `docker compose run --rm --no-deps realtime-client`: máy khách vẫn kết nối SignalR, nộp thành công `submission 100619` (`status=Processing`), chờ 15 giây rồi in `Qua thoi gian cho thong bao SubmissionGraded.`.
  - Tiếp tục gửi thêm 2 lần `POST /api/submissions` đều thành công với `202 Accepted` (`submissionId: 100620` và `100621`, `status: "Processing"`).
  - Trên RabbitMQ Management (`rabbit@rmq-dtc245201006`, tab **Queues**), hàng đợi `edusubmit.grading.jobs` có biểu tượng `D` (durable) đang tích lũy các job chưa có consumer xử lý.
  - Khi chạy `docker compose start grading-worker`, sau vài giây xem `docker compose logs grading-worker`: worker khởi động lại và tự động chấm bù đủ cả 3 bài theo đúng thứ tự:
    - `[11:31:02] Da cham submission 100619: score=8. Da phat event submission.graded.`
    - `[11:31:04] Da cham submission 100620: score=6. Da phat event submission.graded.`
    - `[11:31:06] Da cham submission 100621: score=6. Da phat event submission.graded.`

- **Giải thích:**
  - Đây là ví dụ rõ ràng của **lỗi một phần (partial failure)**: một thành phần (`grading-worker`) dừng nhưng phần tiếp nhận bài (`submission-api`), hàng đợi (`rabbitmq`) và kênh thông báo (`notification-api`) vẫn hoạt động độc lập; người dùng chỉ thấy chậm có điểm chứ không bị lỗi khi nộp bài.
  - Phải thêm cờ `--no-deps` khi chạy `realtime-client` vì trong `compose.yaml` service này khai báo `depends_on: grading-worker`; nếu thiếu `--no-deps`, Docker Compose sẽ tự khởi động lại worker ngay lập tức.
  - Bài nộp **không bị mất** vì hàng đợi `edusubmit.grading.jobs` khai báo `durable: true` và mỗi message đều đặt `Persistent = true`. Khi worker chạy lại, RabbitMQ giao lần lượt các job đang tồn theo đúng thứ tự **FIFO** (`100619 → 100620 → 100621`, mỗi bài cách nhau 2 giây theo `Task.Delay` chấm bài).

![PT2a – Dừng grading-worker, realtime-client timeout với bài 100619, nộp thêm 100620 và 100621, tab Queues trên RabbitMQ](anh/PT2a.png)

![PT2b – Bật lại grading-worker, log chấm bù đủ 3 bài 100619, 100620, 100621 theo thứ tự FIFO](anh/PT2b.png)

---

### PT3 – EduSubmit: dừng RabbitMQ

- **Dự đoán:** RabbitMQ là phụ thuộc chung của cả hệ thống. Khi dừng RabbitMQ, `POST /api/submissions` (ca 9) sẽ gặp lỗi `500 Internal Server Error` vì `Submission.Api` không kết nối được tới broker để đẩy job. Tuy nhiên `GET /health` (ca 1) vẫn trả `200 Healthy` vì `/health` chỉ kiểm tra tiến trình API còn sống. Khi bật lại RabbitMQ và chờ khoảng 25–30 giây, thư viện `RabbitMQ.Client` sẽ tự khôi phục kết nối nên bài nộp mới sẽ chấm được bình thường, còn bài nộp lúc RabbitMQ tắt có thể bị kẹt ở trạng thái `Processing`.

- **Kết quả thật:**
  - Sau `docker compose stop rabbitmq` (`edusubmit-dtc245201006-rabbitmq-1` dừng):
    - Gửi ca 9 (`POST /api/submissions`, `"Nop luc RabbitMQ tat"`) trả về **`HTTP/1.1 500 Internal Server Error`**.
    - Gửi ca 1 (`GET http://localhost:5200/health`) vẫn trả **`HTTP/1.1 200 OK` – `Healthy`**.
    - Bảng `docker compose ps` chỉ còn 3 container đang chạy (`grading-worker-1`, `notification-api-1`, `submission-api-1`), trong đó 2 API vẫn ghi `(healthy)`.
  - Chạy `docker compose start rabbitmq`, chờ ~28 giây rồi chạy `docker compose run --rm realtime-client`: nộp bài mới `submission 100623` lúc `11:33:06` và nhận điểm **`score=8`** qua SignalR lúc `11:33:08` mà không cần khởi động lại bất kỳ dịch vụ .NET nào.
  - Kiểm tra thêm ca 6 (`GET /api/submissions/100622` – mã bài được tạo ở ca 9 khi RabbitMQ tắt): API vẫn trả về `200 OK` với `{"submissionId":100622,"status":"Processing"}`.

- **Giải thích:**
  - RabbitMQ là **phụ thuộc chung** (điểm nghẽn trung tâm) nối `Submission.Api`, `Grading.Worker` và `Notification.Api`: khi broker tắt, toàn bộ luồng nộp và chấm bài bị gián đoạn.
  - Endpoint `/health` ở `Submission.Api` và `Notification.Api` chỉ làm nhiệm vụ *liveness check* ("tiến trình còn sống không?"), không kiểm tra kết nối tới RabbitMQ nên vẫn báo `200 Healthy` dù API không thể nhận bài. Muốn phản ánh đúng khả năng làm việc cần có *readiness check* kiểm tra thêm phụ thuộc (giống `/health/ready` ở OpsDemo).
  - Sau khi RabbitMQ bật lại, `Grading.Worker` và `Notification.Api` **tự kết nối lại được** nhờ cơ chế *automatic recovery* mặc định của `RabbitMQ.Client`, còn `Submission.Api` tạo kết nối mới cho từng request nên hoạt động lại ngay.
  - Riêng bài `100622` ở bước 2 bị **"treo" vĩnh viễn ở trạng thái `Processing`** vì trong `Submission.Api`, `store.CreateProcessingSubmission()` lưu trạng thái vào bộ nhớ *trước* khi gọi `publisher.PublishAsync(job)`; khi publish ném ngoại lệ `500`, trạng thái `Processing` đã lưu không được hoàn tác hay đánh dấu `Failed`, trong khi job chưa từng vào hàng đợi.

![PT3a – Dừng RabbitMQ: ca 9 trả 500, ca 1 vẫn 200 Healthy, docker compose ps còn 3 container](anh/PT3a.png)

![PT3b – Bật lại RabbitMQ: bài nộp mới 100623 chấm thành công score=8, bài 100622 cũ vẫn kẹt Processing](anh/PT3b.png)

---

### PT4 – EduSubmit: đặt `localhost` cho `grading-worker`

- **Dự đoán:** Khi đổi `RabbitMq__HostName: rabbitmq` thành `localhost` trong khối `grading-worker` của `compose.yaml` rồi `docker compose up -d`, Compose sẽ chỉ tạo lại container `grading-worker`. Bên trong container này không có RabbitMQ nào nghe cổng `5672` nên worker sẽ kết nối thất bại và thoát ngay (`Exited`), còn 3 container kia vẫn chạy bình thường.

- **Kết quả thật:**
  - Sửa tạm dòng 52 trong `EduSubmitCompose/compose.yaml` thành `RabbitMq__HostName: localhost`, chạy `docker compose up -d`: Compose chỉ tạo lại `edusubmit-dtc245201006-grading-worker-1`.
  - Sau 5 giây, `docker compose ps -a` cho thấy `edusubmit-dtc245201006-grading-worker-1` ở trạng thái **`Exited (139)`**, còn `rabbitmq-1`, `submission-api-1`, `notification-api-1` vẫn `Up (healthy)`.
  - `docker compose logs grading-worker` in stack trace ngoại lệ kết nối thất bại (`SocketFactory.ConnectUsingAddressFamilyAsync` → `ConnectionFactory.CreateConnectionAsync` tại `/src/Grading.Worker/Program.cs:line 17`).
  - *(Đã sửa lại `RabbitMq__HostName: rabbitmq`, lưu, chạy `docker compose up -d` kiểm tra `edusubmit-dtc245201006-grading-worker-1` trở lại `Up`, rồi tắt sạch hệ thống bằng `docker compose down`.)*

- **Giải thích:**
  - Mỗi container trong Docker có không gian mạng (network namespace) và địa chỉ IP riêng, nên **`localhost` (`127.0.0.1`) bên trong container `grading-worker` là chính container `grading-worker`**, hoàn toàn không có RabbitMQ đang chạy ở cổng `5672` bên trong nó.
  - Ở Bài 7 dùng `localhost` vẫn chạy được vì khi đó `Grading.Worker` chạy trực tiếp trên máy thật Windows, còn container RabbitMQ đã mở ánh xạ cổng `5672:5672` ra máy thật (`localhost:5672`).
  - Khi đưa cả hệ thống vào Docker Compose, các container giao tiếp với nhau qua mạng nội bộ bằng **tên service** (`rabbitmq`), được DNS nội bộ của Docker tự động phân giải sang địa chỉ IP của container `edusubmit-dtc245201006-rabbitmq-1`.

![PT4 – Sửa RabbitMq__HostName thành localhost khiến grading-worker Exited (139) với lỗi kết nối tại Program.cs:line 17](anh/PT4.png)

---

## Ảnh chạy đúng (B1 – B6)

| Ảnh | Nội dung |
| :--- | :--- |
| **B1** | ![B1 – OpsDemo chạy tay 2 terminal dotnet run và phản hồi ca 4](anh/B1.png) |
| **B2** | ![B2 – OpsDemo chạy bằng Docker Compose: 2 container healthy và ca 3 runMode docker-compose](anh/B2.png) |
| **B3** | ![B3 – OpsDemo retry + timeout: ca 6 trả 200 với elapsedMs > 1000 và log thử lại 2 lần](anh/B3.png) |
| **B4** | ![B4 – EduSubmitCompose docker compose ps: 4 container Up, 3 healthy, đủ cột PORTS](anh/B4.png) |
| **B5** | ![B5 – realtime-client trong container nhận điểm score=8 và RabbitMQ tab Connections](anh/B5.png) |
| **B6** | ![B6 – VS Code EduSubmitCompose/requests.http và phản hồi ca 5 200 Graded](anh/B6.png) |

# Bài 8: Vận hành hệ thống phân tán với Docker Compose, quan sát và xử lý lỗi

- **Sinh viên:** Nguyễn Thành Long
- **MSSV:** `dtc245200171`
- **Nhánh Git:** `bai8`
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục
- `OpsDemo/`: Solution Phần 2 (`WebApi`, `BackendWorker`, `Shared/StudentInfo.cs`, `Dockerfile` hai giai đoạn, `compose.yaml`, `.env`, `.dockerignore`, `.gitignore`, `requests.http` 18 ca). Mã job bắt đầu từ `17101` (`0171 * 100 + 1`).
- `EduSubmitCompose/`: Solution Phần 3 kế thừa từ Bài 7 (`EduSubmit.Contracts`, `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient`, `Analytics.Worker` cho BT4, `docker/` 5 Dockerfile, `compose.yaml`, `.env`, `.dockerignore`, `.gitignore`, `requests.http` 9 ca). Mã bài nộp bắt đầu từ `17101`.
- `anh/`: 14 ảnh minh chứng chạy thật (`B1.png`–`B7.png`, `PT1a.png`, `PT1b.png`, `PT2a.png`, `PT2b.png`, `PT3a.png`, `PT3b.png`, `PT4.png`), ghi nhận đầy đủ dấu hiệu chính chủ (`dtc245200171`, `opsdemo-dtc245200171-*`, `edusubmit-dtc245200171-*`, `rabbit@rmq-dtc245200171`, mã `17101`–`17107`).

---

## 2. Ảnh minh chứng từng bước (B1–B7)

| Bước | Nội dung | Dấu hiệu chính chủ & kết quả thật | Ảnh |
|---|---|---|---|
| **B1** | Chạy tay `OpsDemo` (`dotnet run` `BackendWorker` `:5100` và `WebApi` `:5000`) và gửi ca 4 `GET /api/status` | Cả 2 tiến trình chạy trên cùng máy thật, ca 4 trả `200 OK`, `"student":"dtc245200171"` | ![B1](anh/B1.png) |
| **B2** | Chạy `OpsDemo` bằng `docker compose up -d --build`, kiểm tra `docker compose ps` và ca 3 `/api/config` | 2 container `opsdemo-dtc245200171-backendworker-1` và `opsdemo-dtc245200171-webapi-1` đều `(healthy)`; ca 3 trả `"runMode":"docker-compose"`, `"backendUrl":"http://backendworker:8080"` | ![B2](anh/B2.png) |
| **B3** | Bật lỗi `fail x 2` (ca 5), gửi `GET /api/status` (ca 6) và xem `docker compose logs -f webapi` | Người dùng vẫn nhận `200 OK` (`elapsedMs: 3226`), log `WebApi` ghi `[dtc245200171] Thu lai lan 1 sau 1178 ms. Ly do: HTTP 503` và `Thu lai lan 2 sau 1598 ms. Ly do: HTTP 503` | ![B3](anh/B3.png) |
| **B4** | Khởi chạy toàn bộ `EduSubmitCompose` bằng `docker compose up -d` và kiểm tra `docker compose ps` | 4 container `edusubmit-dtc245200171-*` đều `Up`, 3 container (`rabbitmq`, `submission-api`, `notification-api`) báo `(healthy)` cùng cột `PORTS` `5200`, `5300`, `5672`, `15672` | ![B4](anh/B4.png) |
| **B5** | Chạy `docker compose run --rm realtime-client` và kiểm tra RabbitMQ `Connections` | Client kết nối `http://notification-api:8080/hubs/submissions`, nộp `17101`, nhận `SignalR: submission 17101 da cham xong, score=8`; RabbitMQ node `rabbit@rmq-dtc245200171` hiện `Notification.Api-dtc245200171` và `Grading.Worker-dtc245200171` | ![B5](anh/B5.png) |
| **B6** | Kiểm thử `requests.http` của `EduSubmitCompose` (ca 1–6) | Ca 1–2 `200 Healthy`, Ca 3 `machine: "18003ad37196"`, Ca 4 `202` (`17102`), Ca 5 `200 Graded score=8`, Ca 6 `200 Processing` | ![B6](anh/B6.png) |
| **B7 (BT3 & BT4)** | Mở rộng `BT3` (retry + `restart: on-failure` + `503 Failed`) và `BT4` (thêm container `analytics-worker`) | `Analytics.Worker` nhận đủ `submission.received` (`17101`) → `da nhan 1 bai, da cham 0 bai` và `submission.graded` → `da nhan 1 bai, da cham 1 bai`; khi tắt RabbitMQ, `Submission.Api` trả `503` và đánh dấu `17102` là `Failed` | ![B7](anh/B7.png) |

---

## 3. Bảng Phá thử (PT1–PT4)

| Ca | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1** | **PT1a:** Gửi ca 12 (`lose-reply x 1`), ca 13 (`POST /api/jobs` **không** có `Idempotency-Key`), rồi ca 16 (`GET /api/tasks`).<br>**PT1b:** Gửi ca 14 (`lose-reply x 1`), ca 15 (`POST /api/jobs` **có** `Idempotency-Key: dtc245200171-bai-01`), rồi ca 16 | `lose-reply` là lỗi bỏ sót khi gửi (*send-omission*): Backend đã tạo task nhưng trả `500`, nên `WebApi` sẽ retry `POST`. Ở PT1a không có khóa nên Backend tạo 2 task trùng cho cùng 1 job; ở PT1b có `Idempotency-Key` nên lần retry chỉ trả lại task cũ, không tạo thêm | **PT1a:** `jobId=17101` bị `WebApi` retry 1 lần (`Thu lai lan 1 sau 775 ms. Ly do: HTTP 500`), `GET /api/tasks` có **2 task** (`taskNo: 1` và `taskNo: 2`, cùng `jobId: 17101`, `replay: false`).<br>**PT1b:** `jobId=17102` có khóa `dtc245200171-bai-01`, `WebApi` retry (`Thu lai lan 1 sau 68 ms. Ly do: HTTP 500`) nhưng Backend trả `200 OK` với `replay: true` (`taskNo: 3`); `GET /api/tasks` chỉ tăng thêm **1 task** (tổng `count: 3`) | Đây là **dạng lỗi bỏ sót khi gửi** (*send-omission*): công việc đã thực hiện xong phía Backend nhưng phản hồi bị hỏng (`500`). Vì `StandardResilienceHandler` mặc định retry mọi phương thức kể cả `POST`, nếu không có `Idempotency-Key` sẽ phát sinh **xử lý trùng**. Cơ chế kiểm tra `Idempotency-Key` trong `TaskStore` đảm bảo tính **lũy đẳng** (*idempotency*): dù client gửi lại nhiều lần vì mất phản hồi, trạng thái hệ thống chỉ thay đổi đúng 1 lần | ![PT1a](anh/PT1a.png)<br>![PT1b](anh/PT1b.png) |
| **PT2** | `docker compose stop grading-worker`, chạy `docker compose run --rm --no-deps realtime-client`, gửi ca 4 thêm 2 lần, kiểm tra hàng đợi `edusubmit.grading.jobs` (`PT2a`), rồi `docker compose start grading-worker` và xem log (`PT2b`) | `Submission.Api` và `Notification.Api` vẫn sống nên vẫn nhận bài nộp (`202`), client sẽ chờ hết 15 giây vì không có worker chấm; các bài nộp không mất mà tích trong hàng đợi bền `edusubmit.grading.jobs` (`Ready = 3, Consumers = 0`); bật lại worker sẽ chấm bù đủ 3 bài | **PT2a:** Client nộp `17103` (`status=Processing`) rồi hết 15 giây báo `Qua thoi gian cho thong bao SubmissionGraded.`; 2 lần ca 4 tiếp nhận `17104`, `17105`; hàng đợi `edusubmit.grading.jobs` (`durable=True`) hiện `Ready=3, Unacked=0, Consumers=0`.<br>**PT2b:** Sau khi `start grading-worker`, worker chấm lần lượt `17103` (`score=8` lúc `08:29:43`), `17104` (`score=6` lúc `08:29:45`), `17105` (`score=6` lúc `08:29:47`); hàng đợi về `Ready=0, Consumers=1` | Đây là **lỗi một phần** (*partial failure*): worker dừng nhưng API nhận bài và RabbitMQ vẫn hoạt động nên người dùng vẫn nhận được phản hồi `202 Processing` ngay lập tức. Nhờ hàng đợi bền (`durable=True`) lưu thông điệp trên đĩa của RabbitMQ, bài nộp **không bị mất** và được chấm bù đúng thứ tự FIFO khi `grading-worker` chạy lại | ![PT2a](anh/PT2a.png)<br>![PT2b](anh/PT2b.png) |
| **PT3** | `docker compose stop rabbitmq`, gửi ca 9 (`POST /api/submissions`) và ca 1 (`GET /health`), xem `docker compose ps -a` (`PT3a`), sau đó `docker compose start rabbitmq`, chờ ~25–30s và chạy `realtime-client` (`PT3b`) | `rabbitmq` là phụ thuộc chung: khi RabbitMQ dừng, `POST /api/submissions` (ca 9) sẽ lỗi `500`, còn `/health` (ca 1) vẫn trả `200 Healthy` vì chỉ kiểm tra tiến trình còn sống; bật lại RabbitMQ và khởi động lại dịch vụ thì nộp bài mới bình thường | **PT3a:** Ca 9 trả `500 Internal Server Error`, còn ca 1 `GET /health` vẫn trả `HTTP 200 Healthy`; `docker compose ps -a` hiện `rabbitmq` `Exited (0)`, các container API vẫn `Up (healthy)`.<br>**PT3b:** Sau khi bật lại RabbitMQ (`Up ... (healthy)`), `realtime-client` nộp bài `17107` và nhận `SignalR: submission 17107 da cham xong, score=8` | RabbitMQ là **điểm phụ thuộc chung** của hệ thống. `/health` chỉ kiểm tra tiến trình (`liveness`), **không** kiểm tra kết nối RabbitMQ nên vẫn báo `200 Healthy` khi broker tắt (khác với `/health/ready` kiểm tra phụ thuộc). Bài nộp gửi lúc RabbitMQ tắt (chưa có BT3) sẽ lỗi `500` không đẩy được vào hàng đợi | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | Sửa tạm `RabbitMq__HostName: rabbitmq` thành `localhost` trong khối `grading-worker` của `compose.yaml`, chạy `docker compose up -d`, chờ 5s, chụp `ps -a` và log (`PT4`), rồi **sửa lại `rabbitmq`** | Trong container Linux, `localhost` là chính container `grading-worker` (không phải máy thật và không phải container `rabbitmq`), nên worker sẽ không kết nối được tới `127.0.0.1:5672` và thoát với mã lỗi | `docker compose ps -a` hiện `edusubmit-dtc245200171-grading-worker-1` ở trạng thái `Exited (139)`; log báo lỗi tại `ConnectionFactory.CreateConnectionAsync` ở `Grading.Worker/Program.cs:line 17`. Đã sửa lại `RabbitMq__HostName: rabbitmq` và `up -d` cho worker `Up` trở lại | Trong Docker Compose, mỗi container có network namespace riêng nên `localhost` chỉ trỏ về chính container đó. Bài 7 chạy tay trên máy thật dùng `localhost` vẫn được vì cả worker và cổng ánh xạ `5672` nằm chung trên host; trong Compose bắt buộc dùng **tên service** (`rabbitmq`) để DNS nội bộ phân giải đúng địa chỉ container | ![PT4](anh/PT4.png) |

---

## 4. Giải thích ngắn gọn các kỹ thuật vận hành đã áp dụng
1. **Cấu hình phân lớp:** `WebApi` nạp theo thứ tự `appsettings.json` → biến môi trường (kể cả tiền tố `DEMO_`) → `AddCommandLine(args)`. Nhờ đó giữ nguyên mã nguồn C# mà vẫn đổi được `BackendUrl=http://backendworker:8080` và `RunMode=docker-compose` trong `compose.yaml`.
2. **`/health` vs `/health/ready`:** `/health` (`Predicate = _ => false`) chỉ kiểm tra tiến trình còn sống cho Docker `HEALTHCHECK` (chạy bằng cơ chế tự khám `--health` vì image `aspnet:10.0` không có `curl`); `/health/ready` dùng `BackendReachableCheck` với `HttpClient` `"BackendNoRetry"` để hỏi 1 lần xem `BackendWorker` có sẵn sàng không.
3. **Dockerfile hai giai đoạn & `.dockerignore`:** Giai đoạn `build` dùng `sdk:10.0` (~1,3 GB), tách `COPY .csproj` + `dotnet restore` trước để tận dụng layer cache; giai đoạn chạy dùng `aspnet:10.0` (~340 MB) hoặc `runtime:10.0` (~301 MB) nên image gọn nhẹ, không chứa mã nguồn `.cs` hay SDK.
4. **Timeout, Backoff + Jitter & Dừng êm (`O9`, `O11`):** Đặt `AttemptTimeout = 2s` và `TotalRequestTimeout = 15s` (bỏ `client.Timeout = 5s` để không cắt ngang chuỗi retry), retry tối đa 3 lần với `DelayBackoffType.Exponential` + `UseJitter = true`. Khi `docker stop` gửi `SIGTERM`, `BackendWorker` chạy `StopAsync` xử lý nốt task còn lại (`ShutdownTimeout = 8s`, nhỏ hơn `stop_grace_period: 10s`) rồi mới thoát (`0`), khác với `docker kill` (`SIGKILL`, mã thoát `137`).

---

## 5. Bài tập mở rộng BT3 & BT4 (`anh/B7.png`)
- **BT3 (Chịu lỗi RabbitMQ):**
  - `Grading.Worker` và `Analytics.Worker` bổ sung `ConnectWithRetryAsync` thử lại theo cấp số nhân (`1s, 2s, 4s, 8s` + jitter ngẫu nhiên).
  - Các service `.NET` trong `compose.yaml` thêm `restart: on-failure`.
  - `Submission.Api` bắt ngoại lệ khi publish sang RabbitMQ, gọi `store.MarkFailed(submissionId)` và trả `503 Service Unavailable` kèm chi tiết lỗi (đã kiểm chứng trên mã `17102` → `status: "Failed"`).
- **BT4 (Thêm dịch vụ `Analytics.Worker` vào Compose):**
  - Tạo `docker/Analytics.Worker.Dockerfile` và service `analytics-worker` trong `compose.yaml` mà **không sửa code `Grading.Worker`**.
  - Kiểm tra binding trên exchange `edusubmit.submission.events` có đủ `edusubmit.analytics.submission-events` và `edusubmit.notifications.submission-graded`; với bài `17101`, `analytics-worker` thống kê `da nhan 1 bai, da cham 0 bai` → `da nhan 1 bai, da cham 1 bai`.

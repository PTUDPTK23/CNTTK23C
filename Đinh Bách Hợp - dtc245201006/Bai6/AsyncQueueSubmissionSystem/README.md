# Bài 6 – Phần 3: AsyncQueueSubmissionSystem (EduSubmit)

> **Báo cáo tổng hợp toàn bộ Bài 6:** [Mở `Bai6/README.md`](../README.md)

- **Sinh viên:** Đinh Bách Hợp
- **MSSV:** dtc245201006
- **Lớp:** CNTTK23C
- **Môi trường:** .NET 11.0 (SDK `11.0.100`), `RabbitMQ.Client 7.2.2`, RabbitMQ `3.13.7` / Erlang `26.2.5.16` (Docker)
- **Hàng đợi chính:** `edusubmit.grading.jobs` (`classic`, `durable: true`)
- **Cổng API:** `http://localhost:5000` (profile `http` mặc định)

## 1. Cấu trúc solution

- `EduSubmit.Contracts` (`classlib`): Nguồn hợp đồng dùng chung (`MessagingNames.GradingQueue` và 4 `record`: `SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse`).
- `Submission.Api` (`web` – Producer): Nhận bài nộp qua `POST /api/submissions`, kiểm tra dữ liệu đầu vào (hỗ trợ `$env:PHA_THU="1"` để tái hiện ca phá thử `PT1`), giữ một `IConnection` dùng chung khởi tạo lười (`lazy`), mở `IChannel` ngắn hạn mỗi lần đẩy job (`Persistent = true`) vào `edusubmit.grading.jobs` rồi trả ngay `202 Accepted`; cung cấp `GET /` và `GET /api/submissions/{id}` để hỏi trạng thái.
- `Grading.Worker` (`console` – Consumer): Kết nối RabbitMQ với `prefetchCount: 1` và `autoAck: false`, giả lập chấm bài theo đối số dòng lệnh (`args[0]` tên worker, `args[1]` số giây chấm) và xử lý 3 nhánh `ack` / `nack`.

## 2. Kiến trúc, luồng xử lý 5 bước và giải thích

```text
Client ──(1) POST /api/submissions──▶ Submission.Api
                                           │
                               (2) validate + cấp ID (Processing)
                               (3) BasicPublishAsync (Persistent=true)
                                           ▼
Client ◀─(4) 202 Accepted + StatusUrl── RabbitMQ [edusubmit.grading.jobs]
                                           │
                               (5) BasicConsumeAsync (prefetch=1, autoAck=false)
                                           ▼
                                    Grading.Worker (W1 / W2 / W3)
                                           └─ chấm xong → BasicAckAsync
                                           └─ lỗi tạm thời → BasicNackAsync(requeue: true)
                                           └─ dữ liệu hỏng → BasicNackAsync(requeue: false)
```

### Trả lời 3 câu hỏi chính

1. **Chấm 1 bài mất 2 giây – Bài 5 (đồng bộ) vs Bài 6 (hàng đợi) chờ bao lâu?**
   - Bài 5 phải chờ chấm xong nên trả `200 OK` sau khoảng `~2.000 ms`.
   - Bài 6 chỉ tiếp nhận và đẩy job vào RabbitMQ nên trả `202 Accepted` sau khoảng `~10 ms`. Hàng đợi **không** làm chấm bài nhanh hơn (vẫn 2 giây), mà dời phần chờ ra khỏi kết nối HTTP sang `Grading.Worker`; `202 Accepted` báo trạng thái `"Processing"` kèm `Location` và `statusUrl` (`/api/submissions/{id}`).
2. **Dịch vụ chấm bài tắt 10 phút lúc 300 sinh viên nộp bài – bài đi đâu, có mất không?**
   - `Submission.Api` vẫn trả `202 Accepted`; cả 300 bài nằm trong hàng đợi `edusubmit.grading.jobs` (`Ready` tăng dần), **không mất** nhờ `durable: true` và `Persistent = true`. Khi `Grading.Worker` bật lại sẽ chấm tiếp (minh chứng ca **PT4**). Nếu tắt **RabbitMQ (broker)** thì API trả `500 BrokerUnreachableException` (ca **PT2**).
3. **Chạy 3 worker cùng lúc và gửi 10 bài – mỗi bài chấm mấy lần, ai chấm bài nào?**
   - Theo mẫu **competing consumers** (`prefetchCount = 1`, `autoAck: false`), mỗi bài chỉ giao cho **đúng 1 worker** (3 worker chia `4 / 3 / 3`, không trùng). Nếu worker sập trước `ack`, broker đưa thông điệp từ `Unacked` về `Ready` và giao lại cho worker khác kèm `GIAO LAI` (ca **PT3**, đảm bảo _at-least-once_).

### Ý nghĩa `Ready` và `Unacked` trên RabbitMQ

- **`Ready`**: Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào.
- **`Unacked`**: Số thông điệp broker đã giao cho worker nhưng chưa nhận được `ack` hoặc `nack`. Khi `autoAck: false`, nếu kết nối TCP của worker đứt ngang thì broker tự thu hồi thông điệp ở `Unacked` quay về `Ready` để giao lại.
- **`durable: true` + `Persistent = true`**: Hàng đợi và thông điệp có cờ bền vững (ghi xuống đĩa); mọi nơi khai báo cùng tên hàng đợi phải khớp tham số `durable` nếu không sẽ gặp `406 PRECONDITION_FAILED`.

---

## 3. Ảnh chạy đúng (`CD1`, `CD2`) và kết quả từng bước (E1 – E5)

| Minh chứng | Mô tả | Ảnh |
| :--- | :--- | :--- |
| **CD1** | Terminal API + Worker chạy đúng: `POST` trả `202 Accepted`, `GET` trả `200 Processing`, `Grading.Worker` in `Da cham submission ...` | ![CD1](../anh/CD1.png) |
| **CD2** | Trang quản trị RabbitMQ (`http://localhost:15672` tab `Queues`) hiển thị `edusubmit.grading.jobs` có `Ready = 2`, `Unacked = 1` khi đang chấm | ![CD2](../anh/CD2.png) |

### E1 – Khởi tạo solution (`b036852`)

Tạo `AsyncQueueSubmissionSystem.slnx` gồm 3 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`), tham chiếu `EduSubmit.Contracts` và cài gói `RabbitMQ.Client 7.2.2`. Dùng chung `Bai6/.gitignore` để loại trừ `bin/` và `obj/`.

### E2 – Hợp đồng dùng chung `EduSubmit.Contracts` (`bd362e5`)

Xóa file mẫu `Class1.cs`, tạo `Messages.cs` định nghĩa `MessagingNames.GradingQueue = "edusubmit.grading.jobs"` và 4 `record` cho các chặng dữ liệu.

![EduSubmit.Contracts - minh chứng 1](anh/b1.png)
![EduSubmit.Contracts - minh chứng 2](anh/b1-1.png)

### E3 – `Submission.Api` trả `202 Accepted` (`1a081ac`)

- `POST /api/submissions` với `answerText` hợp lệ → trả `202 Accepted`, header `Location: /api/submissions/1`, body `{"submissionId":1,"status":"Processing","statusUrl":"/api/submissions/1"}`.
- `GET /api/submissions/1` → trả `200 OK` với `status: "Processing"`.
- `POST /api/submissions` thiếu `answerText` (`""`) ở chế độ thường → trả `400 Bad Request` (chặn sớm, không đẩy rác vào hàng đợi).
- Trên RabbitMQ Management, hàng đợi `edusubmit.grading.jobs` (`durable: true`) hiển thị `Ready = 1`, `Unacked = 0`, `Total = 1`.

![Submission.Api trả 202 Accepted](anh/b2-api-202.png)
![GET trạng thái và POST lỗi 400 Bad Request](anh/b2-api-status-400.png)
![RabbitMQ UI: Ready = 1](anh/b2-queues-ready1.png)

### E4 – `Grading.Worker` xử lý `ack` / `nack` (`b8adad7`)

Worker `W1` (`delay=3s`, `prefetchCount=1`, `autoAck=false`) kết nối `edusubmit.grading.jobs`, nhận bài `#1`, chấm xong và gọi `ack`. Hàng đợi trở về `Ready = 0`, `Unacked = 0`, `Total = 0`.

![W1 nhận và chấm xong bài #1](anh/b4-worker-cham-bai1.png)
![RabbitMQ UI sạch về 0 sau khi ack](anh/b4-queues-sach.png)

### E5 – Kiểm thử toàn luồng (`9f87ca2`)

#### 5a. Gửi liền 10 bài khi không có worker (tách rời thời gian)

Gửi 10 bài (`#1`–`#10`) qua `Submission.Api` trong lúc chưa bật worker: cả 10 request đều trả `202 Accepted` tức thì; hàng đợi giữ `Ready = 10`, `Unacked = 0`, `Total = 10`.

![Gửi 10 bài nhận 202 tức thì](anh/b5-gui-10-bai.png)
![RabbitMQ UI: Ready = 10](anh/b5-queues-ready10.png)

#### 5b. Tắt API và bật 3 worker chia 10 bài (`W1`, `W2`, `W3`, `delay=3s`)

Tắt `Submission.Api` rồi chạy song song 3 tiến trình `Grading.Worker` (`--no-build`) với `prefetchCount = 1` và `autoAck = false`. Cả 10 bài vẫn được chấm hết không trùng lặp nhờ mẫu **Competing Consumers** và **tách rời thời gian**:

| Worker   | Các bài đã chấm                | Số bài | Điểm từng bài              |
| :------- | :----------------------------- | :----: | :------------------------- |
| `W1`     | `#1`, `#4`, `#7`, `#10`        |   4    | `6.0`, `6.0`, `6.0`, `7.0` |
| `W2`     | `#2`, `#5`, `#8`               |   3    | `6.0`, `6.0`, `6.0`        |
| `W3`     | `#3`, `#6`, `#9`               |   3    | `6.0`, `6.0`, `6.0`        |
| **Tổng** | **`#1` – `#10` (không trùng)** | **10** | —                          |

![3 worker chia đều 10 bài](anh/b5-ba-worker-chia-bai.png)

#### 5c. Kiểm thử `nack` và tắt ngang worker

- **Ca `tam-thoi` → `nack (requeue=true)`:** Thông điệp chứa `tam-thoi` được trả lại hàng đợi lần đầu, broker giao lại với cờ `Redelivered` (`GIAO LAI`), sau đó chấm xong và gửi `ack`.
- **Ca JSON hỏng `{ hong` → `nack (requeue=false)`:** `W2` phát hiện lỗi deserialize và gọi `nack(requeue: false)` để bỏ thông điệp lỗi, tránh lặp vô hạn.
- **Ca tắt ngang worker:** Nhấn `Ctrl+C` lúc đang chấm dở → worker dừng không gửi `ack`; trên RabbitMQ thông điệp quay lại `Ready = 1`, `Unacked = 0`. Khi bật lại worker, thông điệp được giao lại kèm nhãn `GIAO LAI` và chấm xong.

![Log W2 đủ 3 ca: tam-thoi, { hong, tắt ngang và GIAO LAI](anh/b5-nack-va-tat-ngang.png)
![Biểu đồ RabbitMQ có đỉnh Redelivered](anh/b5-queues-redelivered.png)
![Bài quay về Ready = 1 sau khi tắt ngang W2](anh/b5-queues-ready1-tatngang.png)

---

## 4. Bảng phá thử (4 ca bắt buộc, có ảnh)

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | Chạy API và worker với `$env:PHA_THU="1"`, gửi `POST /api/submissions` thiếu trường `answerText` | API không kiểm tra đầu vào vẫn trả `202`; worker đọc `answerText` bị `null` gây lỗi trước `ack`, thông điệp kẹt ở `Unacked` | `HTTP/1.1 202 Accepted`; worker in `LOI khi cham ... NullReferenceException -> KHONG ack (thong diep ket o Unacked)`; RabbitMQ `Ready 0`, `Unacked 1` | API bỏ kiểm tra đầu vào nên lỗi bị dời sang worker; lỗi xảy ra trước `BasicAckAsync`; kết hợp `prefetchCount = 1` nên worker bị chặn. Cách sửa: kiểm tra đầu vào ở cửa vào (`400 Bad Request` ở chế độ thường, BT1) và dùng `nack(requeue: false)` / DLQ khi dữ liệu hỏng | ![PT1](../anh/PT1.png) |
| **PT2** | Chạy `docker stop edusubmit-rabbitmq` khi API đang mở rồi gửi POST hợp lệ | Mất broker nên API không đẩy được thông điệp vào hàng đợi, ném lỗi `500` | `HTTP/1.1 500 Internal Server Error`, `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` | Tách rời bằng hàng đợi chuyển sự phụ thuộc từ worker sang broker; nếu RabbitMQ dừng thì không nhận bài mới được nên phải vận hành broker cẩn thận (cluster, retry, outbox) | ![PT2](../anh/PT2.png) |
| **PT3** | Bật `W1` chấm `25s`, gửi POST, nhấn `Ctrl+C` tắt `W1` giữa lúc đang chấm, rồi bật `W2` | Khi `W1` đang chấm thì `Unacked = 1`; tắt `W1` trước `ack` thì thông điệp quay về `Ready = 1`; `W2` nhận lại kèm cờ `GIAO LAI` | Lúc đang chấm: `Ready 0 / Unacked 1`; sau khi tắt `W1`: `Ready 1 / Unacked 0`; `W2` in `Nhan #... GIAO LAI` rồi `Da cham` | Nhờ `autoAck: false`, broker chỉ xóa thông điệp khi nhận `ack`; kênh TCP của `W1` đóng đột ngột nên broker thu hồi về `Ready` và bật `Redelivered = true` khi giao cho `W2` | ![PT3a](../anh/PT3a.png) ![PT3b](../anh/PT3b.png) |
| **PT4** | Tắt worker, gửi liên tiếp 3 request `POST /api/submissions`, kiểm tra RabbitMQ rồi bật lại worker | API vẫn trả `202` cho cả 3 bài và xếp vào queue `Ready = 3`; bật worker sẽ chấm hết và đưa `Ready` về `0` | 3 lần `202 Accepted`, RabbitMQ `Ready 3 / Unacked 0`; bật lại worker thì in 3 dòng `Da cham submission ...`, hàng đợi về `Ready 0 / Unacked 0` | Minh họa **tách rời thời gian**: hai bên không cần chạy cùng lúc; `durable: true` + `Persistent = true` giữ nguyên bài nộp trong hàng đợi khi worker tắt | ![PT4a](../anh/PT4a.png) ![PT4b](../anh/PT4b.png) |

### Phá thử bổ sung

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Gửi bài chứa `tam-thoi` | Bị trả lại hàng đợi rồi giao lại và chấm xong | `nack (requeue=true)` → hiện `GIAO LAI` (đỉnh `Redelivered`) → `ack` | `ea.Redelivered` phân biệt lần đầu và lần giao lại để tránh lặp vô hạn |
| Publish JSON hỏng `{ hong` từ RabbitMQ UI | Worker loại bỏ thông điệp, không treo vòng lặp | `nack (requeue=false): { hong`, queue sạch `0 / 0 / 0` | `requeue=false` xóa bỏ thông điệp hỏng khi chưa cấu hình DLQ |
| Build toàn solution khi `Submission.Api` đang chạy | Dễ bị khóa file `.dll` trên Windows | Lỗi `MSB3027` / `MSB3021` tại `EduSubmit.Contracts.dll` | Tiến trình đang chạy giữ file `.dll`; cần tắt API hoặc dùng `--no-build` |

### Kiểm thử `requests.http` (11 ca đầy đủ, mỗi ca có `# Mong đợi: ...`)

Xem chi tiết 11 ca tại [`requests.http`](requests.http) (đủ `GET /`, `POST 202`, `POST priority=3`, `GET status 200`, `GET 404`, `POST 400` thiếu `answerText`, `POST 400` `priority=9`, `POST 400` JSON hỏng `{ abc`, cùng `PT1`, `PT2`, `PT4`).

![Ca 1: GET / trả 200 OK](anh/b7-1-get-root-200.png)
![Ca 2: POST hợp lệ trả 202 Accepted](anh/b7-2-post-202.png)
![Ca 3: POST priority=3 trả 202 Accepted](anh/b7-3-post-priority3-202.png)
![Ca 4: GET trạng thái trả 200 Processing](anh/b7-4-get-status-200.png)
![Ca 5: GET ID không tồn tại trả 404 Not Found](anh/b7-5-get-notfound-404.png)
![Ca 6: POST thiếu answerText trả 400 Bad Request](anh/b7-6-post-empty-answer-400.png)
![Ca 7: POST priority=9 trả 400 Bad Request](anh/b7-7-post-priority9-400.png)
![Ca 8: POST JSON hỏng trả 400 Bad Request](anh/b7-8-post-bad-json-400.png)

## 5. Bài tập cuối chương (BT1 – BT4)

### BT1 (bắt buộc) – Thêm trường `Priority` (1..3)

- **Hợp đồng (`EduSubmit.Contracts/Messages.cs`):** Bổ sung `int Priority = 1` vào **cuối** `SubmitAssignmentRequest` và `GradingJobMessage` để giữ tương thích ngược với các request cũ không truyền `priority`.
- **Kiểm tra đầu vào (`Submission.Api`, cổng `http://localhost:5000`):** Bổ sung `GET /`, trả trạng thái `"Processing"`, kiểm tra `request.Priority is < 1 or > 3` → trả `400 Bad Request` (`"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."`).
- **Worker (`Grading.Worker`):** In `priority` khi nhận và chấm xong (`Da cham submission ... priority=...`), áp dụng thang điểm theo độ dài câu trả lời (`>= 80 → 10`, `>= 40 → 8`, `>= 12 → 6`, ngắn hơn → `3`).

![Kiểm thử BT1: cổng 5000, priority=3 (Da cham) và priority=9 (400 Bad Request)](anh/b6-bt1-priority.png)

### BT2 – 3 `Grading.Worker` chia 10 bài

Đã thực hiện ở mục **E5 (5b)**: 3 worker `W1`, `W2`, `W3` cùng nghe `edusubmit.grading.jobs` (`prefetchCount = 1`, `autoAck = false`), chia đều 10 bài không trùng lặp theo tỷ lệ **4 – 3 – 3** (`W1: #1, #4, #7, #10`; `W2: #2, #5, #8`; `W3: #3, #6, #9`).

### BT3 – Tắt worker trước khi `ack` và quan sát giao lại

Đã thực hiện ở ca **PT3** mục 4 và mục **E5 (5c)**: ngắt ngang worker bằng `Ctrl+C` khi đang chấm dở (chưa `ack`) → trên RabbitMQ thông điệp quay về `Ready = 1`, `Unacked = 0`; bật worker khác (`W2`) thì bài được giao lại kèm nhãn `GIAO LAI` và chấm xong bình thường (đảm bảo _at-least-once_).

### BT4 – `Notification.Worker` nghe chung hàng đợi và đề xuất `fanout`

- **Hiện tượng nếu `Notification.Worker` nghe CÙNG hàng đợi `edusubmit.grading.jobs` với `Grading.Worker`:**
  Hai bên sẽ **không cùng nhận** một thông điệp. Do RabbitMQ áp dụng mô hình _competing consumers_ trên cùng một hàng đợi (mỗi thông điệp chỉ giao cho duy nhất **một** consumer), `Notification.Worker` sẽ lấy mất một phần bài nộp. Những bài bị `Notification.Worker` nhận mất sẽ không bao giờ tới tay `Grading.Worker` và bị kẹt mãi ở trạng thái `Processing`.
- **Đề xuất cách sửa (chuyển sang `fanout` exchange – mô hình Pub/Sub):**
  Không dùng chung một hàng đợi cho hai dịch vụ có nhiệm vụ khác nhau. Tạo một **`fanout` exchange** (ví dụ cho sự kiện `SubmissionGraded` sau khi `Grading.Worker` chấm xong) và tạo **mỗi dịch vụ một hàng đợi riêng** (`queue.notification`, `queue.audit-log`) gắn vào `fanout` exchange đó. Khi có thông điệp mới, `fanout` exchange sao chép thông điệp tới mọi hàng đợi đã gắn kết để các dịch vụ nhận đủ mà không tranh giành nhau.

```text
                                 ┌──▶ [queue.notification] ──▶ Notification.Worker
Grading.Worker ──▶ [fanout] ─────┤
                (SubmissionGraded)
                                 └──▶ [queue.audit-log]    ──▶ Audit.Worker
```

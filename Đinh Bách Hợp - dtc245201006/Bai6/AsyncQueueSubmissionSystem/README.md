# Bài 6 – Phần 3: AsyncQueueSubmissionSystem (EduSubmit)

- **Sinh viên:** Đinh Bách Hợp
- **MSSV:** dtc245201006
- **Lớp:** CNTTK23C
- **Môi trường:** .NET 11.0 (SDK `11.0.100`), `RabbitMQ.Client 7.2.2`, RabbitMQ `3.13.7` / Erlang `26.2.5.16` (Docker)
- **Hàng đợi chính:** `edusubmit.grading.jobs` (`classic`, `durable: true`)
- **Cổng API (máy chạy thực tế):** `http://localhost:5296`

## 1. Cấu trúc solution

- `EduSubmit.Contracts` (`classlib`): Nguồn hợp đồng dùng chung (`MessagingNames.GradingQueue` và 4 `record`: `SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse`).
- `Submission.Api` (`web` – Producer): Nhận bài nộp qua `POST /api/submissions`, kiểm tra dữ liệu đầu vào, đẩy job (`Persistent = true`) vào `edusubmit.grading.jobs` rồi trả ngay `202 Accepted`; cung cấp `GET /api/submissions/{id}` để hỏi trạng thái.
- `Grading.Worker` (`console` – Consumer): Kết nối RabbitMQ với `prefetchCount: 1` và `autoAck: false`, giả lập chấm bài theo đối số dòng lệnh (`args[0]` tên worker, `args[1]` số giây chấm) và xử lý 3 nhánh `ack` / `nack`.

## 2. Kiến trúc và luồng xử lý 5 bước

```text
Client ──(1) POST /api/submissions──▶ Submission.Api
                                           │
                               (2) validate + cấp ID (Pending)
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

### Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?

- `200 OK` thể hiện yêu cầu đã xử lý xong hoàn toàn. Với tác vụ tốn thời gian như chấm bài, nếu API giữ kết nối chờ chấm xong thì client dễ bị treo/timeout và API nghẽn khi nhiều sinh viên nộp cùng lúc.
- `202 Accepted` báo đúng bản chất **đã tiếp nhận hợp lệ và đưa vào xử lý bất đồng bộ** (`status: "Pending"`), kèm header `Location` và trường `statusUrl` (`/api/submissions/{id}`) để client chủ động hỏi lại trạng thái.

### Ý nghĩa của `Ready` và `Unacked` trên RabbitMQ

- **`Ready`**: Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào.
- **`Unacked`**: Số thông điệp broker đã giao cho worker nhưng chưa nhận được `ack` hoặc `nack`. Nếu kết nối TCP của worker đứt ngang khi đang dùng `autoAck: false`, broker tự thu hồi các thông điệp ở `Unacked` quay về `Ready` để giao lại.
- **`durable: true` + `Persistent = true`**: Hàng đợi và thông điệp được đánh dấu bền vững để giảm nguy cơ mất dữ liệu khi broker khởi động lại (với hàng đợi classic bền vững); mọi nơi khai báo cùng tên hàng đợi phải trùng khớp tham số `durable` nếu không sẽ gặp lỗi `406 PRECONDITION_FAILED`.

---

## 3. Kết quả thực hiện từng bước (E1 – E5)

### E1 – Khởi tạo solution (`b036852`)

Tạo `AsyncQueueSubmissionSystem.slnx` gồm 3 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`), tham chiếu `EduSubmit.Contracts` và cài gói `RabbitMQ.Client 7.2.2`. Dùng chung `Bai6/.gitignore` để loại trừ `bin/` và `obj/`.

### E2 – Hợp đồng dùng chung `EduSubmit.Contracts` (`bd362e5`)

Xóa file mẫu `Class1.cs`, tạo `Messages.cs` định nghĩa `MessagingNames.GradingQueue = "edusubmit.grading.jobs"` và 4 `record` cho các chặng dữ liệu.

![EduSubmit.Contracts - minh chứng 1](anh/b1.png)
![EduSubmit.Contracts - minh chứng 2](anh/b1-1.png)

### E3 – `Submission.Api` trả `202 Accepted` (`1a081ac`)

- `POST /api/submissions` với `answerText: "Bai lam mau"` → trả `StatusCode: 202` (`Accepted`), header `Location: /api/submissions/1`, body `{"submissionId":1,"status":"Pending","statusUrl":"/api/submissions/1"}`.
- `GET /api/submissions/1` → trả `submissionId: 1`, `status: Pending`.
- `POST /api/submissions` thiếu `answerText` (`""`) → trả `(400) Bad Request` (chặn sớm, không đẩy rác vào hàng đợi).
- Trên RabbitMQ Management, hàng đợi `edusubmit.grading.jobs` (`durable: true`) xuất hiện với `Ready = 1`, `Unacked = 0`, `Total = 1`.

![Submission.Api trả 202 Accepted](anh/b2-api-202.png)
![GET trạng thái Pending và POST lỗi 400 Bad Request](anh/b2-api-status-400.png)
![RabbitMQ UI: Ready = 1](anh/b2-queues-ready1.png)

### E4 – `Grading.Worker` xử lý `ack` / `nack` (`b8adad7`)

Worker `W1` (`delay=3s`, `prefetchCount=1`, `autoAck=false`) kết nối `edusubmit.grading.jobs`, nhận bài `#1`, chấm xong `diem 10.0` và gọi `ack`. Hàng đợi trở về `Ready = 0`, `Unacked = 0`, `Total = 0`.
_(Ghi chú kỹ thuật: trên Windows, chạy `dotnet build` toàn solution khi `Submission.Api` đang mở gây lỗi khóa `.dll` `MSB3027`/`MSB3021`; khắc phục bằng cách tạm dừng API trước khi build hoặc chỉ build riêng project vừa sửa, và thêm `--no-build` khi bật nhiều worker cùng lúc.)_

![W1 nhận và chấm xong bài #1](anh/b4-worker-cham-bai1.png)
![RabbitMQ UI sạch về 0 sau khi ack](anh/b4-queues-sach.png)

### E5 – Kiểm thử toàn luồng (`9487ca7`)

#### 5a. Gửi liền 10 bài khi không có worker (tách rời thời gian)

Gửi 10 bài (`#1`–`#10`) qua `Submission.Api` trong lúc chưa bật worker: cả 10 request đều trả `Pending` tức thì; hàng đợi giữ `Ready = 10`, `Unacked = 0`, `Total = 10`.

![Gửi 10 bài nhận Pending tức thì](anh/b5-gui-10-bai.png)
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

- **Ca 1 (`tam-thoi` → `nack, requeue=true`):** Bài `#1` (còn tồn từ lượt thử trước) và bài `#3` (`"Bai test tam-thoi"`) được trả lại hàng đợi lần đầu, broker giao lại với cờ `Redelivered` (nhãn `(GIAO LAI)`), sau đó chấm xong `diem 10.0 -> ack`.
- **Ca 2 (JSON hỏng `{ hong` → `nack, requeue=false`):** Đẩy payload `{ hong` từ RabbitMQ UI; `W2` phát hiện lỗi deserialize và gọi `nack(requeue: false)` để bỏ thông điệp lỗi, tránh lặp vô hạn.
- **Ca 3 (tắt ngang khi đang chấm bài `#4` – `"Bai test tat ngang"`):** Nhấn `Ctrl+C` lúc `W2` đang chấm dở → log ghi `Dung dot ngot khi dang cham bai #4, khong ack.`; trên RabbitMQ bài `#4` (`146 B`, `Persistent: 1`) quay lại `Ready = 1`, `Unacked = 0`. Khi bật lại `W2`, bài `#4` được nhận lại với nhãn `(GIAO LAI)` và chấm xong `diem 5.0 -> ack`.

![Log W2 đủ 3 ca: tam-thoi, { hong, tắt ngang và GIAO LAI](anh/b5-nack-va-tat-ngang.png)
![Biểu đồ RabbitMQ có đỉnh Redelivered](anh/b5-queues-redelivered.png)
![Bài #4 quay về Ready = 1 (146 B, Persistent) sau khi tắt ngang W2](anh/b5-queues-ready1-tatngang.png)

---

## 4. Bảng phá thử (`AsyncQueueSubmissionSystem`)

| Thao tác                                              | Dự đoán                                        | Kết quả thật                                                                        | Giải thích                                                              |
| :---------------------------------------------------- | :--------------------------------------------- | :---------------------------------------------------------------------------------- | :---------------------------------------------------------------------- |
| Gửi `POST /api/submissions` thiếu `answerText` (`""`) | API từ chối sớm, không đẩy vào RabbitMQ        | Trả `(400) Bad Request`, queue giữ nguyên số lượng                                  | Kiểm tra đầu vào ngay ở `Submission.Api` để tránh đẩy thông điệp rác    |
| Gửi bài chứa `tam-thoi`                               | Bị trả lại hàng đợi rồi giao lại và chấm xong  | `nack (requeue=true)` → hiện `(GIAO LAI)` (đỉnh `Redelivered`) → `ack`              | `ea.Redelivered` phân biệt lần đầu và lần giao lại để tránh lặp vô hạn  |
| Publish JSON hỏng `{ hong` từ RabbitMQ UI             | Worker loại bỏ thông điệp, không treo vòng lặp | `nack (requeue=false): { hong`, queue sạch `0 / 0 / 0`                              | `requeue=false` xóa bỏ thông điệp hỏng khi chưa cấu hình DLQ            |
| Nhấn `Ctrl+C` tắt `W2` khi đang chấm dở bài `#4`      | Bài không bị mất, quay lại `Ready`             | `khong ack` → queue nhảy `Ready = 1` (`146 B`); bật lại `W2` → `(GIAO LAI)` → `ack` | Với `autoAck: false`, broker chỉ xóa thông điệp sau khi nhận `ack`      |
| Build toàn solution khi `Submission.Api` đang chạy    | Dễ bị khóa file `.dll` trên Windows            | Lỗi `MSB3027` / `MSB3021` tại `EduSubmit.Contracts.dll`                             | Tiến trình đang chạy giữ file `.dll`; cần tắt API hoặc dùng `--no-build |

### Kiểm thử `requests.http` (8 ca đầy đủ)

![Ca 1: GET / trả 200 OK](anh/b7-1-get-root-200.jpg)
![Ca 2: POST hợp lệ trả 202 Accepted](anh/b7-2-post-202.jpg)
![Ca 3: POST priority=3 trả 202 Accepted](anh/b7-3-post-priority3-202.jpg)
![Ca 4: GET trạng thái trả 200 Processing](anh/b7-4-get-status-200.jpg)
![Ca 5: GET ID không tồn tại trả 404 Not Found](anh/b7-5-get-notfound-404.jpg)
![Ca 6: POST thiếu answerText trả 400 Bad Request](anh/b7-6-post-empty-answer-400.jpg)
![Ca 7: POST priority=9 trả 400 Bad Request](anh/b7-7-post-priority9-400.jpg)
![Ca 8: POST JSON hỏng trả 400 Bad Request](anh/b7-8-post-bad-json-400.jpg)

## 5. Bài tập cuối chương (BT1 – BT4)

### BT1 (bắt buộc) – Thêm trường `Priority` (1..3)

- **Hợp đồng (`EduSubmit.Contracts/Messages.cs`):** Bổ sung `int Priority = 1` vào **cuối** `SubmitAssignmentRequest` và `GradingJobMessage` để giữ tương thích ngược với các request cũ không truyền `priority`.
- **Kiểm tra đầu vào (`Submission.Api`, cổng `http://localhost:5000`):** Bổ sung `GET /`, đổi trạng thái sang `"Processing"`, kiểm tra `request.Priority is < 1 or > 3` → trả `400 Bad Request` (`"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."`).
- **Worker (`Grading.Worker`):** In `priority` khi nhận và chấm xong (`Da cham submission ... priority=...`), áp dụng thang điểm theo độ dài câu trả lời (`>= 80 → 10`, `>= 40 → 8`, `>= 12 → 6`, ngắn hơn → `3`).
- **Minh chứng:** Kiểm thử qua PowerShell và `requests.http` (`priority = 3` trả `202 Processing`, `W1` in `Da cham submission 1: score=8, student=dtc245201006, priority=3 (tong 1)`; `priority = 9` trả `400 Bad Request`, không đẩy vào queue).

![Kiểm thử BT1: cổng 5000, priority=3 (Da cham) và priority=9 (400 Bad Request)](anh/b6-bt1-priority.png)

### BT2 – 3 `Grading.Worker` chia 10 bài

Đã thực hiện ở mục **E5 (5b)**: 3 worker `W1`, `W2`, `W3` cùng nghe `edusubmit.grading.jobs` (`prefetchCount = 1`, `autoAck = false`), chia đều 10 bài không trùng lặp theo tỷ lệ **4 – 3 – 3** (`W1: #1, #4, #7, #10`; `W2: #2, #5, #8`; `W3: #3, #6, #9`).

### BT3 – Tắt worker trước khi `ack` và quan sát giao lại

Đã thực hiện ở mục **E5 (5c – Ca 3)**: ngắt ngang `W2` bằng `Ctrl+C` khi đang chấm dở bài `#4` (chưa `ack`) → trên RabbitMQ bài quay về `Ready = 1`, `Unacked = 0`; bật lại `W2` thì bài được giao lại kèm nhãn `(GIAO LAI)` và chấm xong bình thường (đảm bảo _at-least-once_).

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

# Bài 6 – Hàng đợi thông điệp với RabbitMQ & .NET

- **Sinh viên:** Đinh Bách Hợp
- **MSSV:** dtc245201006
- **Lớp:** CNTTK23C
- **Nhánh Git:** `bai6-dtc245201006`
- **Môi trường:** .NET 11.0 (SDK `11.0.100`), `RabbitMQ.Client 7.2.2`, RabbitMQ `3.13.7` / Erlang `26.2.5.16` (Docker)

## Cấu trúc thư mục `Bai6`

```text
Bai6/
├── .gitignore
├── README.md
├── TaskQueueDemo/
│   ├── TaskQueueDemo.slnx
│   ├── README.md
│   ├── src/
│   └── anh/
└── AsyncQueueSubmissionSystem/
    ├── AsyncQueueSubmissionSystem.slnx
    ├── src/
    │   ├── EduSubmit.Contracts/
    │   ├── Submission.Api/
    │   └── Grading.Worker/
    └── anh/
```

---

## 1. Phần 2 – `TaskQueueDemo`

- **Báo cáo chi tiết, ảnh minh chứng và bảng 4 ca phá thử:** [Mở `TaskQueueDemo/README.md`](TaskQueueDemo/README.md)
- **Solution:** `TaskQueueDemo.slnx`
- **Hàng đợi:** `demo.task.queue` (`classic`, `durable: true`)
- **Thành phần chính:** `TaskMessage.cs`, Producer (`MessageSender`), Worker Service (`TaskProcessor`, `QueueWorker.cs`) và cấu hình `appsettings.json`.
- **Cơ chế đã thực hành:** Cấu hình `prefetchCount = 1`, `autoAck: false` để phân phối tác vụ qua hàng đợi bền vững và kiểm thử ngoại lệ `BrokerUnreachableException` khi dừng RabbitMQ.
- **Mốc commit:** `c2eb160` (`Bai6 - B8: bo sung README va bang pha thu TaskQueueDemo`).

---

## 2. Phần 3 – `AsyncQueueSubmissionSystem` (EduSubmit)

- **Hàng đợi chính:** `edusubmit.grading.jobs` (`classic`, `durable: true`)
- **Cổng API (chạy thực tế):** `http://localhost:5296`

### 2.1. Cấu trúc solution

- `EduSubmit.Contracts` (`classlib`): Nguồn hợp đồng dùng chung (`MessagingNames.GradingQueue` và 4 `record`: `SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse`).
- `Submission.Api` (`web` – Producer): Nhận bài nộp qua `POST /api/submissions`, kiểm tra dữ liệu đầu vào, giữ một `IConnection` dùng chung (`AutomaticRecoveryEnabled = true`), mở `IChannel` ngắn hạn mỗi lần đẩy job (`Persistent = true`) vào `edusubmit.grading.jobs` rồi trả ngay `202 Accepted`; cung cấp `GET /api/submissions/{id}` để hỏi trạng thái.
- `Grading.Worker` (`console` – Consumer): Kết nối RabbitMQ với `prefetchCount: 1` và `autoAck: false`, giả lập chấm bài theo tham số dòng lệnh (`args[0]` tên worker, `args[1]` số giây chấm) và xử lý 3 nhánh `ack` / `nack`.

### 2.2. Kiến trúc và luồng xử lý 5 bước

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

- **Vì sao trả `202 Accepted` thay vì `200 OK`?** `200 OK` biểu thị yêu cầu đã xử lý xong. Với tác vụ chấm bài mất thời gian, giữ kết nối chờ dễ gây treo/timeout khi nhiều sinh viên nộp đồng thời; `202 Accepted` báo đúng trạng thái đã tiếp nhận và đưa vào hàng đợi bất đồng bộ (`status: "Pending"`), kèm header `Location` và trường `statusUrl` (`/api/submissions/{id}`) để client tự hỏi lại.
- **Ý nghĩa `Ready` và `Unacked`:** `Ready` là số thông điệp nằm chờ chưa giao; `Unacked` là số thông điệp đã giao cho worker nhưng chưa nhận `ack`/`nack`. Khi bật `autoAck: false`, nếu worker ngắt kết nối TCP giữa chừng thì broker tự thu hồi thông điệp ở `Unacked` quay về `Ready`.
- **`durable: true` + `Persistent = true`:** Giúp hàng đợi và thông điệp có cờ bền vững trên broker (mọi nơi khai báo cùng tên queue phải khớp `durable` để tránh lỗi `406 PRECONDITION_FAILED`).

### 2.3. Kết quả thực hiện từng bước (E1 – E5)

#### E1 – Khởi tạo solution (`b036852`)

Tạo `AsyncQueueSubmissionSystem.slnx` gồm 3 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`), tham chiếu `EduSubmit.Contracts` và cài `RabbitMQ.Client 7.2.2`. Dùng chung `Bai6/.gitignore` để loại trừ `bin/` và `obj/`.

#### E2 – Hợp đồng dùng chung `EduSubmit.Contracts` (`bd362e5`)

Xóa `Class1.cs`, tạo `Messages.cs` định nghĩa `MessagingNames.GradingQueue = "edusubmit.grading.jobs"` và 4 `record` cho các chặng dữ liệu.

![EduSubmit.Contracts – minh chứng 1](AsyncQueueSubmissionSystem/anh/b1.png)
![EduSubmit.Contracts – minh chứng 2](AsyncQueueSubmissionSystem/anh/b1-1.png)

#### E3 – `Submission.Api` trả `202 Accepted` (`1a081ac`)

- `POST /api/submissions` với `answerText: "Bai lam mau"` → trả `StatusCode: 202` (`Accepted`), header `Location: /api/submissions/1`, JSON `{"submissionId":1,"status":"Pending","statusUrl":"/api/submissions/1"}`.
- `GET /api/submissions/1` → trả `submissionId: 1`, `status: Pending`.
- `POST /api/submissions` thiếu `answerText` (`""`) → trả `(400) Bad Request` (chặn sớm, không đẩy rác vào queue).
- RabbitMQ UI hiển thị hàng đợi `edusubmit.grading.jobs` (`durable: true`) với `Ready = 1`, `Unacked = 0`, `Total = 1`.

![Submission.Api trả 202 Accepted](AsyncQueueSubmissionSystem/anh/b2-api-202.png)
![GET trạng thái Pending và POST lỗi 400 Bad Request](AsyncQueueSubmissionSystem/anh/b2-api-status-400.png)
![RabbitMQ UI: Ready = 1](AsyncQueueSubmissionSystem/anh/b2-queues-ready1.png)

#### E4 – `Grading.Worker` xử lý `ack` / `nack` (`b8adad7`)

Worker `W1` (`delay=3s`, `prefetchCount=1`, `autoAck=false`) nhận bài `#1`, chấm xong `diem 10.0` và gọi `ack`. Hàng đợi trở về `Ready = 0`, `Unacked = 0`, `Total = 0`. _(Trên Windows, chạy `dotnet build` toàn solution khi `Submission.Api` đang mở gây lỗi khóa `.dll` `MSB3027`/`MSB3021`; khắc phục bằng cách dừng API trước khi build hoặc chỉ build riêng project cần chạy.)_

![W1 nhận và chấm xong bài #1](AsyncQueueSubmissionSystem/anh/b4-worker-cham-bai1.png)
![RabbitMQ UI sạch về 0 sau khi ack](AsyncQueueSubmissionSystem/anh/b4-queues-sach.png)

#### E5 – Kiểm thử toàn luồng (`9487ca7`)

**5a. Gửi liền 10 bài khi không có worker (tách rời thời gian)**  
Cả 10 request `POST /api/submissions` (`#1`–`#10`) đều nhận `Pending` tức thì trong lúc chưa chạy worker; hàng đợi giữ `Ready = 10`, `Unacked = 0`, `Total = 10`.

![Gửi 10 bài nhận Pending tức thì](AsyncQueueSubmissionSystem/anh/b5-gui-10-bai.png)
![RabbitMQ UI: Ready = 10](AsyncQueueSubmissionSystem/anh/b5-queues-ready10.png)

**5b. Tắt API và bật 3 worker chia 10 bài (`W1`, `W2`, `W3`, `delay=3s`, `--no-build`)**  
Áp dụng mẫu **Competing Consumers** với `prefetchCount = 1`, `autoAck = false`. Cả 10 bài vẫn được xử lý đủ và không trùng dù `Submission.Api` đã tắt:

| Worker   | Các bài đã chấm                | Số bài | Điểm từng bài              |
| :------- | :----------------------------- | :----: | :------------------------- |
| `W1`     | `#1`, `#4`, `#7`, `#10`        |   4    | `6.0`, `6.0`, `6.0`, `7.0` |
| `W2`     | `#2`, `#5`, `#8`               |   3    | `6.0`, `6.0`, `6.0`        |
| `W3`     | `#3`, `#6`, `#9`               |   3    | `6.0`, `6.0`, `6.0`        |
| **Tổng** | **`#1` – `#10` (không trùng)** | **10** | —                          |

![3 worker chia đều 10 bài](AsyncQueueSubmissionSystem/anh/b5-ba-worker-chia-bai.png)

**5c. Kiểm thử `nack` và tắt ngang worker**

- **Ca 1 (`tam-thoi` → `nack, requeue=true`):** Bài `#1` (còn tồn từ lượt thử trước) và bài `#3` (`"Bai test tam-thoi"`) được trả lại hàng đợi lần đầu, broker giao lại với cờ `Redelivered` (nhãn `(GIAO LAI)`), sau đó chấm xong `diem 10.0 -> ack`.
- **Ca 2 (JSON hỏng `{ hong` → `nack, requeue=false`):** Đẩy payload `{ hong` từ RabbitMQ UI; `W2` bắt lỗi deserialize và gọi `nack(requeue: false)` để bỏ thông điệp lỗi, tránh lặp vô hạn.
- **Ca 3 (tắt ngang khi đang chấm bài `#4` – `"Bai test tat ngang"`):** Nhấn `Ctrl+C` giữa chừng → log ghi `Dung dot ngot khi dang cham bai #4, khong ack.`; RabbitMQ đưa bài `#4` (`146 B`, `Persistent: 1`) về `Ready = 1`, `Unacked = 0`. Khi bật lại `W2`, bài `#4` được nhận với nhãn `(GIAO LAI)` và chấm xong `diem 5.0 -> ack`.

![Log W2 đủ 3 ca: tam-thoi, { hong, tắt ngang và GIAO LAI](AsyncQueueSubmissionSystem/anh/b5-nack-va-tat-ngang.png)
![Biểu đồ RabbitMQ có đỉnh Redelivered](AsyncQueueSubmissionSystem/anh/b5-queues-redelivered.png)
![Bài #4 quay về Ready = 1 (146 B, Persistent) sau khi tắt ngang W2](AsyncQueueSubmissionSystem/anh/b5-queues-ready1-tatngang.png)

### 2.4. Bảng phá thử (`AsyncQueueSubmissionSystem`)

| Thao tác                                              | Dự đoán                                        | Kết quả thật                                                                        | Giải thích                                                                               |
| :---------------------------------------------------- | :--------------------------------------------- | :---------------------------------------------------------------------------------- | :--------------------------------------------------------------------------------------- |
| Gửi `POST /api/submissions` thiếu `answerText` (`""`) | API từ chối sớm, không đẩy vào RabbitMQ        | Trả `(400) Bad Request`, queue giữ nguyên số lượng                                  | Kiểm tra đầu vào ngay ở `Submission.Api` để tránh đẩy thông điệp rác                     |
| Gửi bài chứa `tam-thoi`                               | Trả lại hàng đợi rồi giao lại và chấm xong     | `nack (requeue=true)` → `(GIAO LAI)` (đỉnh `Redelivered`) → `ack`                   | Cờ `ea.Redelivered` phân biệt lần đầu và lần giao lại, tránh lặp vô hạn                  |
| Publish JSON hỏng `{ hong` từ RabbitMQ UI             | Worker loại bỏ thông điệp, không treo vòng lặp | `nack (requeue=false): { hong`, queue sạch `0 / 0 / 0`                              | `requeue=false` xóa bỏ thông điệp hỏng khi chưa cấu hình DLQ                             |
| Nhấn `Ctrl+C` tắt `W2` khi đang chấm dở bài `#4`      | Bài không bị mất, quay lại `Ready`             | `khong ack` → queue nhảy `Ready = 1` (`146 B`); bật lại `W2` → `(GIAO LAI)` → `ack` | Với `autoAck: false`, broker chỉ xóa thông điệp sau khi nhận `ack`                       |
| Build toàn solution khi `Submission.Api` đang chạy    | Có thể bị khóa file `.dll` trên Windows        | Lỗi `MSB3027` / `MSB3021` tại `EduSubmit.Contracts.dll`                             | Tiến trình đang chạy giữ `.dll`; cần tắt API, build riêng project hoặc dùng `--no-build` |

_(Ghi chú phạm vi: `SubmissionStore` đang lưu trong RAM nên khởi động lại API sẽ đặt lại bộ đếm `submissionId` và chưa có callback đổi trạng thái `Pending` → `Graded` từ Worker về API. Ở Phần 3, code đã bắt lỗi publish trả `503 Service Unavailable` nhưng chưa thực nghiệm riêng ca tắt RabbitMQ lúc gửi `POST /api/submissions`.)_

---

### 2.5. Kiểm thử `requests.http` (8 ca đầy đủ)

![Ca 1: GET / trả 200 OK](AsyncQueueSubmissionSystem/anh/b7-1-get-root-200.png)
![Ca 2: POST hợp lệ trả 202 Accepted](AsyncQueueSubmissionSystem/anh/b7-2-post-202.png)
![Ca 3: POST priority=3 trả 202 Accepted](AsyncQueueSubmissionSystem/anh/b7-3-post-priority3-202.png)
![Ca 4: GET trạng thái trả 200 Processing](AsyncQueueSubmissionSystem/anh/b7-4-get-status-200.png)
![Ca 5: GET ID không tồn tại trả 404 Not Found](AsyncQueueSubmissionSystem/anh/b7-5-get-notfound-404.png)
![Ca 6: POST thiếu answerText trả 400 Bad Request](AsyncQueueSubmissionSystem/anh/b7-6-post-empty-answer-400.png)
![Ca 7: POST priority=9 trả 400 Bad Request](AsyncQueueSubmissionSystem/anh/b7-7-post-priority9-400.png)
![Ca 8: POST JSON hỏng trả 400 Bad Request](AsyncQueueSubmissionSystem/anh/b7-8-post-bad-json-400.png)

### 2.6. Bài tập cuối chương (BT1 – BT4)

- **BT1 (bắt buộc) – `Priority` (1..3):** Đã thêm `int Priority = 1` ở cuối `SubmitAssignmentRequest` và `GradingJobMessage`; `Submission.Api` (`http://localhost:5000`) bổ sung `GET /`, đổi trạng thái thành `"Processing"`, kiểm tra `Priority` ngoài `1..3` trả `400 Bad Request`; `Grading.Worker` in `Da cham submission ... priority=...`.

![Kiểm thử BT1: cổng 5000, priority=3 (Da cham) và priority=9 (400 Bad Request)](AsyncQueueSubmissionSystem/anh/b6-bt1-priority.png)

- **BT2 (3 worker chia 10 bài):** Xem bảng chia bài `4 – 3 – 3` của `W1`, `W2`, `W3` ở mục **2.3 (E5 – 5b)**.
- **BT3 (tắt worker trước khi `ack`):** Xem Ca 3 mục **2.3 (E5 – 5c)** (bài `#4` quay về `Ready = 1` rồi được giao lại với nhãn `(GIAO LAI)`).
- **BT4 (`Notification.Worker` nghe chung queue & đề xuất `fanout`):** Nếu hai dịch vụ nghe chung `edusubmit.grading.jobs`, cơ chế _competing consumers_ khiến mỗi thông điệp chỉ tới 1 bên nên `Notification.Worker` sẽ lấy mất một phần bài nộp, làm các bài đó không được chấm và kẹt `Processing` mãi. Cách sửa: dùng **`fanout` exchange** (ví dụ sự kiện `SubmissionGraded`) gắn với **mỗi dịch vụ một hàng đợi riêng** (`queue.notification`, `queue.audit-log`) để broker sao chép thông điệp tới mọi bên cùng nhận.

```text
                                 ┌──▶ [queue.notification] ──▶ Notification.Worker
Grading.Worker ──▶ [fanout] ─────┤
                (SubmissionGraded)
                                 └──▶ [queue.audit-log]    ──▶ Audit.Worker
```

## 3. Tổng hợp các mốc commit (`bai6-dtc245201006`)

| Commit    | Nội dung                                                   |
| :-------- | :--------------------------------------------------------- |
| `c2eb160` | `Bai6 - B8: bo sung README va bang pha thu TaskQueueDemo`  |
| `b036852` | `Bai6 - E1: tao solution`                                  |
| `bd362e5` | `Bai6 - E2: tao EduSubmit.Contracts va Messages.cs`        |
| `1a081ac` | `Bai6 - E3: hoan thanh Submission.Api tra 202 Accepted`    |
| `b8adad7` | `Bai6 - E4: hoan thanh Grading.Worker xu ly ack nack`      |
| `9487ca7` | `Bai6 - E5: kiem thu 3 worker chia bai, nack va tat ngang` |

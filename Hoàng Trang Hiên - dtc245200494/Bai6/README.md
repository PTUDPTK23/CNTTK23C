# Bài 6 – Xử lý bất đồng bộ với hàng đợi RabbitMQ và Worker Service

- **Sinh viên:** Hoàng Trang Hiên
- **MSSV:** `dtc245200494`
- **Lớp:** CNTT K23C – Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục

```text
Bai6/
├── README.md
├── .gitignore
├── images/                                  # 15 ảnh minh chứng chạy thật TaskQueueDemo (Bước 1–8)
├── TaskQueueDemo/                           # Phần 2 – Demo kỹ thuật RabbitMQ & Worker Service
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/             # QueueNames + TaskMessage (Mã nguồn 6.3)
│       ├── MessageSender/                   # Producer console (Mã nguồn 6.1, 6.2, 6.4)
│       └── TaskProcessor/                   # Consumer Worker Service (Mã nguồn 6.5–6.9)
└── AsyncQueueSubmissionSystem/              # Phần 3 – EduSubmit chấm bài nền (có BT1–BT4)
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http                        # 8 request kiểm thử + ghi chú ca tắt RabbitMQ
    └── src/
        ├── EduSubmit.Contracts/             # MessagingNames + 4 record (kèm BT1 Priority = 1)
        ├── Submission.Api/                  # Minimal API cổng 5000, trả 202 Accepted & validate BT1
        └── Grading.Worker/                  # Console consumer chấm bài nền 2s, ack thủ công, in priority
```

---

## 2. Hướng dẫn chạy hệ thống

### Cửa sổ 1 – RabbitMQ (chạy xuyên suốt)
```bash
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
Trang quản trị: `http://localhost:15672` (tài khoản `guest` / `guest`).

### 2.1. Chạy `TaskQueueDemo` (Phần 2)
```bash
cd TaskQueueDemo
dotnet build TaskQueueDemo.slnx

# Cửa sổ 2 (W1) & Cửa sổ 3 (W2)
dotnet run --project src/TaskProcessor
dotnet run --project src/TaskProcessor -- --Worker:Name=W2 --Worker:DelaySeconds=1

# Cửa sổ 4 (Gửi việc: 5 việc thường, 1 lỗi tạm, 1 JSON hỏng)
dotnet run --project src/MessageSender -- 5
dotnet run --project src/MessageSender -- 1 tam-thoi
dotnet run --project src/MessageSender -- hong
```

### 2.2. Chạy `AsyncQueueSubmissionSystem` – EduSubmit (Phần 3)
```bash
cd AsyncQueueSubmissionSystem
dotnet build AsyncQueueSubmissionSystem.slnx

# Cửa sổ 2 – Submission.Api (cổng 5000)
dotnet run --project src/Submission.Api

# Cửa sổ 3 – Grading.Worker (có thể bật nhiều cửa sổ W1, W2, W3)
WORKER_NAME=W1 dotnet run --project src/Grading.Worker
WORKER_NAME=W2 dotnet run --project src/Grading.Worker
WORKER_NAME=W3 dotnet run --project src/Grading.Worker
```
Sau đó mở file [AsyncQueueSubmissionSystem/requests.http](./AsyncQueueSubmissionSystem/requests.http) để gửi lần lượt các yêu cầu kiểm thử.

---

## 3. Giải thích kiến trúc EduSubmit bất đồng bộ

### 3.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- Ở **Bài 5 (gRPC đồng bộ)**, `Submission.GrpcApi` gọi `Grading.GrpcService` và **chờ chấm xong** (≈ 2 giây) mới trả `200 OK` kèm điểm. Nếu 300 sinh viên nộp cùng lúc hoặc dịch vụ chấm tắt, kết nối HTTP bị giữ lâu, nghẽn luồng, hoặc thất bại `503`.
- Ở **Bài 6 (hàng đợi bất đồng bộ)**, `Submission.Api` chỉ làm 3 việc nhẹ: cấp `submissionId`, gửi `GradingJobMessage` vào hàng đợi `edusubmit.grading.jobs`, rồi trả ngay **`202 Accepted`** (≈ 10 ms) kèm header `Location` và `statusUrl` với trạng thái `"Processing"`.
- Mã `202 Accepted` theo chuẩn HTTP có nghĩa: *"máy chủ đã tiếp nhận yêu cầu hợp lệ, nhưng việc xử lý chưa hoàn tất và đang diễn ra ở nền; máy khách có thể kiểm tra lại sau qua `statusUrl`"*. Hàng đợi **không làm việc chấm bài nhanh hơn** (vẫn 2 giây), mà **tách thời gian chờ ra khỏi kết nối HTTP** để tách rời thời gian (*temporal decoupling*) và chịu tải đột biến.

### 3.2. Sơ đồ luồng 5 bước

```mermaid
sequenceDiagram
    participant C as Sinh viên (Client)
    participant API as Submission.Api (:5000)
    participant MQ as RabbitMQ (edusubmit.grading.jobs)
    participant W as Grading.Worker

    C->>API: 1. POST /api/submissions (JSON bài nộp)
    API->>API: Kiểm tra đầu vào (studentId, answerText, priority 1..3) & cấp submissionId
    API->>MQ: 2. BasicPublishAsync (GradingJobMessage JSON, Persistent=true)
    API-->>C: 3. HTTP 202 Accepted + Location + status="Processing" (~10 ms)
    MQ->>W: 4. Deliver thông điệp cho 1 worker rảnh (autoAck: false, prefetch=1)
    W->>W: Chấm điểm theo độ dài câu trả lời (giả lập 2 giây)
    W->>MQ: 5. BasicAckAsync sau khi chấm xong -> Broker xóa thông điệp
```

1. **Bước 1:** Máy khách gửi `POST /api/submissions` tới `Submission.Api` (cổng `5000`).
2. **Bước 2:** API kiểm tra đầu vào hợp lệ, cấp `submissionId`, đóng gói `GradingJobMessage` (tự đủ dữ liệu chấm, không cần worker gọi ngược API) và publish vào hàng đợi bền `edusubmit.grading.jobs` (`Persistent = true`).
3. **Bước 3:** API trả ngay `HTTP 202 Accepted` kèm `submissionId`, `status: "Processing"` và `statusUrl` mà không chờ worker.
4. **Bước 4:** RabbitMQ đẩy thông điệp tới một `Grading.Worker` đang rảnh (`autoAck: false`, `prefetchCount: 1`).
5. **Bước 5:** `Grading.Worker` chấm xong (2 giây), in kết quả `"Da cham submission ..."` rồi mới gọi `BasicAckAsync` để broker xóa thông điệp khỏi hàng đợi.

### 3.3. Giải thích `Ready` và `Unacked`
- **`Ready`:** số thông điệp đang xếp hàng trong RabbitMQ, chưa có worker nào lấy ra xử lý (ví dụ khi tắt worker rồi nộp bài thì `Ready` tăng lên đúng bằng số bài nộp, không bị mất).
- **`Unacked`:** số thông điệp RabbitMQ đã giao cho worker xử lý nhưng chưa nhận được `BasicAckAsync`. Nếu worker sập giữa chừng trước khi `ack`, RabbitMQ tự động chuyển thông điệp từ `Unacked` quay về `Ready` và giao lại cho worker khác kèm cờ `ea.Redelivered = true` (bảo đảm ngữ nghĩa *at-least-once*).
- Kết hợp **`durable: true`** (hàng đợi bền) + **`Persistent = true`** (thông điệp ghi đĩa) + **`autoAck: false`** (ack thủ công sau khi làm xong) + **`prefetchCount: 1`** giúp hệ thống vừa không mất việc khi sự cố, vừa chia đều việc giữa nhiều worker.

---

## 4. Kết quả thực nghiệm Phần 3 (EduSubmit & BT1–BT4)

### 4.1. Kiểm thử `requests.http` và BT1 (`Priority` 1–3, sai → `400`)
Kết quả chạy thật trên `http://localhost:5000`:
- `GET /` → `200 OK`: `{"service":"Submission.Api","queue":"edusubmit.grading.jobs","status":"Running"}`
- `POST /api/submissions` (mặc định `priority=1`) → `202 Accepted`, `Location: /api/submissions/1001`
- `POST /api/submissions` (`priority=3`) → `202 Accepted`, `Location: /api/submissions/1002`
- `POST /api/submissions` (`priority=9`) → `400 Bad Request`: `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`
- `GET /api/submissions/1001` → `200 OK`: `{"submissionId":1001,"status":"Processing"}`
- `GET /api/submissions/9999` → `404 Not Found`
- `POST /api/submissions` (thiếu `answerText`) → `400 Bad Request`: `{"error":"studentId va answerText la bat buoc."}`
- `POST /api/submissions` (JSON hỏng `{ abc`) → `400 Bad Request` (bị chặn ngay ở Minimal API, không vào hàng đợi)
- Log thật tại `Grading.Worker` (in đúng `priority` và `"Da cham"`):
  ```text
  [16:37:25] [W1] Da cham submission 1001: score=10, student=dtc245200494, priority=1 (tong 1)
  [16:37:27] [W1] Da cham submission 1002: score=8, student=dtc245200494, priority=3 (tong 2)
  ```

### 4.2. BT2 – Ba `Grading.Worker` cùng lúc, gửi 10 bài (`1003` → `1012`)
Khởi chạy đồng thời 3 tiến trình `W1`, `W2`, `W3` và gửi liên tiếp 10 bài nộp (`16:38:28` → `16:38:36`, tổng thời gian ≈ **8 giây** so với ≈ 20 giây khi chạy 1 worker). Lúc đang chấm, `rabbitmqctl list_queues` ghi nhận `edusubmit.grading.jobs: Ready = 7, Unacked = 3, Consumers = 3`.

| Worker | Các mã bài đã chấm (`submissionId`) | Số bài | Ghi chú |
|---|---|---|---|
| **W1** | `1003 · 1006 · 1009 · 1012` | 4 | Không trùng |
| **W2** | `1004 · 1007 · 1010` | 3 | Không trùng |
| **W3** | `1005 · 1008 · 1011` | 3 | Không trùng |
| **Tổng** | `1003` → `1012` | **10** | **0 bài trùng**, hàng đợi về `Ready = 0, Unacked = 0` |

**Giải thích:** Nhiều worker cùng lắng nghe một hàng đợi hoạt động theo mẫu **competing consumers** (các bên tiêu thụ cạnh tranh). RabbitMQ giao mỗi thông điệp cho **đúng một** worker; nhờ `prefetchCount = 1`, worker nào chấm xong và `ack` thì lấy ngay bài kế tiếp, cho phép mở rộng ngang độc lập mà không cần sửa `Submission.Api`.

### 4.3. BT3 – Tắt worker trước khi `ack`, bật lại quan sát giao lại (`GIAO LAI`)
1. Chạy `W1` với `GRADING_DELAY_SECONDS=30` và nộp bài `#1014`.
2. Khi `W1` đang cầm bài (chưa `ack`): `edusubmit.grading.jobs` → **`Ready = 0`, `Unacked = 1`, `Consumers = 1`**.
3. Tắt đột ngột `W1` trước khi hết 30 giây: `edusubmit.grading.jobs` lập tức chuyển sang **`Ready = 1`, `Unacked = 0`, `Consumers = 0`** (broker trả thông điệp về hàng đợi).
4. Bật `W2` (`GRADING_DELAY_SECONDS=2`) → `W2` nhận lại ngay với cờ `ea.Redelivered = true`:
   ```text
   [16:43:35] [W2] Nhan #1014 (priority=1) GIAO LAI, cham 2s...
   [16:43:37] [W2] Da cham submission 1014: score=8, student=SV777, priority=1 (tong 1)
   ```

### 4.4. Trả lời BT4 – `Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`
- **Cả hai có cùng nhận không?** **Không.** Khi `Grading.Worker` và `Notification.Worker` cùng lắng nghe chung **một hàng đợi** `edusubmit.grading.jobs`, RabbitMQ áp dụng cơ chế *competing consumers* (chia tải): mỗi thông điệp chỉ giao cho **1 trong 2** worker. Kết quả là `Notification.Worker` sẽ lấy mất một phần bài nộp (chỉ ghi log thông báo rồi `ack`), khiến các bài đó **không bao giờ tới được `Grading.Worker`** và bị kẹt trạng thái `Processing` mãi mãi.
- **Đề xuất cách sửa:** Chuyển sang mô hình **Pub/Sub với Fanout Exchange** (hoặc Topic Exchange):
  - Bên phát sự kiện (ví dụ `Submission.Api` khi có bài nộp mới, hoặc `Grading.Worker` khi phát sự kiện `SubmissionGraded`) gửi thông điệp tới một **`fanout exchange`**.
  - Mỗi dịch vụ làm một nhiệm vụ khác nhau sẽ khai báo **một hàng đợi riêng** và bind vào exchange đó (ví dụ: `edusubmit.grading.jobs` cho `Grading.Worker`, `edusubmit.notifications` cho `Notification.Worker`, `edusubmit.audit` cho `AuditLog.Worker`).
  - Khi đó fanout exchange sẽ **sao chép** thông điệp sang mọi hàng đợi đã bind để cả hai dịch vụ đều nhận đủ 100% thông điệp, trong khi nhiều bản sao của *cùng một dịch vụ* (như 3 `Grading.Worker`) vẫn chia việc trên hàng đợi riêng của dịch vụ đó.

---

## 5. Minh chứng thực hiện từng bước `TaskQueueDemo` (Bước 1 → Bước 8)

### Bước 1: Bật RabbitMQ bằng Docker và mở trang quản trị (`15672`)
![Bước 1 – Khởi động RabbitMQ bằng Docker](./images/b1-rabbitmq-docker.png)
![Bước 1 – Giao diện quản trị RabbitMQ Management](./images/b1-rabbitmq-ui.png)

### Bước 2: Tạo solution ba project và cài gói `RabbitMQ.Client 7.2.2`
![Bước 2 – Tạo solution và build 3 project](./images/b2-tao-solution.png)

### Bước 3: Hợp đồng dùng chung – `QueueNames` và `TaskMessage` (Mã nguồn 6.3)
![Bước 3 – Hợp đồng dùng chung TaskMessage.cs và build thành công](./images/b3-hop-dong.png)

### Bước 4a: Mở Connection và Channel trong `MessageSender` (Mã nguồn 6.1)
![Bước 4a – Kết nối RabbitMQ và mở Channel thành công](./images/b4a-connection-channel.png)

### Bước 4b: Khai báo hàng đợi bền vững `QueueDeclareAsync` (Mã nguồn 6.2)
![Bước 4b – Khai báo hàng đợi demo.task.queue](./images/b4b-khai-bao-queue.png)

### Bước 4c: Tuần tự hóa JSON → UTF-8 byte và `BasicPublishAsync` (Mã nguồn 6.4)
![Bước 4c – MessageSender gửi 5 công việc khi chưa có worker](./images/b4c-publish-5-viec.png)
![Kiểm tra Bước 4 – Tab Queues hiển thị Ready = 5, Unacked = 0](./images/b4c-queues-ready-5.png)

### Bước 5: Worker Service – Host quản lý vòng đời & Connection Singleton (Mã nguồn 6.8, 6.9)
![Bước 5 – Cấu hình Worker Service và khung QueueWorker](./images/b5-worker-service.png)

### Bước 6: Consumer trong `BackgroundService` – cơ chế `notify` (Mã nguồn 6.5)
![Bước 6 – Consumer nhận 5 thông điệp từ hàng đợi](./images/b6-consumer-backgroundservice.png)

### Bước 7: Xử lý `ack / nack` 3 tình huống và `Prefetch` (Mã nguồn 6.6)
![Bước 7 – Gửi đủ 3 ca kiểm thử (bình thường, lỗi tạm, JSON hỏng)](./images/b7-gui-3-ca-test.png)
![Bước 7 – Tab Queues về Ready = 0, Unacked = 0 sau khi ack/nack](./images/b7-queues-ready-0.png)
![Kiểm tra Prefetch – Tab Channels hiển thị 2 kênh với Prefetch = 1](./images/b7-channels-prefetch-1.png)

### Bước 8: Cấu hình ngoài (`appsettings.json`, biến môi trường, CLI) & tự kết nối lại
![Bước 8 – Cấu hình appsettings.json, biến môi trường và đối số dòng lệnh](./images/b8-cau-hinh-env-cli.png)
![Bước 8 – Restart RabbitMQ và gửi lại công việc kiểm chứng phục hồi](./images/b8-restart-rabbitmq-recovery.png)

---

## 6. Phá thử (Bảng 4 cột – đã chạy thực tế)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| **POST thiếu `answerText` (bắt buộc)** vào `/api/submissions` | Nếu không kiểm tra đầu vào thì API vẫn nhận và làm worker lỗi; khi có kiểm tra ở cửa vào thì API phải chặn trả `400` | Trước khi thêm kiểm tra đầu vào: API trả `202` và đẩy tin thiếu `answerText` vào queue khiến worker lỗi trước khi `ack` (`Unacked` kẹt). Sau khi thêm kiểm tra BT1 ở `Submission.Api`: trả ngay **`400 Bad Request`** (`{"error":"studentId va answerText la bat buoc."}`), không đưa vào hàng đợi | Phải validate dữ liệu ngay ở cửa vào API; đồng thời ở worker cũng nên kiểm tra `null`/rỗng và `nack(requeue: false)` để không kẹt `Unacked` |
| **POST JSON hỏng `{ abc`** vào `/api/submissions` | Minimal API không parse được JSON và từ chối ngay | Trả **`400 Bad Request`** (`BadHttpRequestException` / `JsonReaderException`), `edusubmit.grading.jobs` không tăng thêm thông điệp nào | ASP.NET Core Minimal API giải mã body trước khi vào handler nên chặn ngay tin hỏng, không đẩy rác vào hàng đợi |
| **Khai báo lại `durable: false`** trên `demo.task.queue` | Broker từ chối vì hàng đợi cũ đang là `durable: true` | Ném lỗi **`406 PRECONDITION_FAILED`** (`inequivalent arg 'durable' for queue 'demo.task.queue': received 'false' but current is 'true'`) | Cùng tên hàng đợi bắt buộc phải khai báo cùng tham số; muốn đổi phải xóa hàng đợi cũ trước |
| **Bên nhận gõ sai tên hàng đợi** (`demo.task.que` thay vì `demo.task.queue`) | Không báo lỗi nhưng worker chờ mãi không nhận được việc | Worker chạy bình thường không lỗi; `rabbitmqctl list_queues` xuất hiện **2 hàng đợi** (`demo.task.que` và `demo.task.queue`) | `QueueDeclareAsync` tự tạo hàng đợi mới theo tên gõ sai, nên producer và consumer nói chuyện ở hai hàng đợi khác nhau |
| **Quên gọi `BasicAckAsync`** trong `TaskProcessor` | Xử lý xong nhưng thông điệp vẫn bị giữ ở `Unacked` | `W-NO-ACK` xử lý xong `TASK-0004` nhưng `demo.task.queue` kẹt mãi **`Unacked = 1`** (không nhận tin mới vì `prefetch = 1`); tắt worker thì tin quay về hàng đợi | Với `autoAck: false`, broker giữ thông điệp ở `Unacked` đến khi nhận `ack`; đóng kết nối mà chưa `ack` thì broker trả lại `Ready` |
| **Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`)** rồi gửi tin | Producer không kết nối được tới cổng `5672` và văng lỗi | Ném **`BrokerUnreachableException`** (`Connection failed, host 127.0.0.1:5672`, `Connection refused`; ở `Submission.Api` trả HTTP `500`) | Khi dùng hàng đợi, sự phụ thuộc thời gian chuyển từ worker sang message broker — broker phải được vận hành ổn định |

# Bài 6: Xử lý bất đồng bộ với hàng đợi (RabbitMQ) và Worker Service

- **Sinh viên:** Nguyễn Trọng Nhuận
- **MSSV:** dtc245200568
- **Lớp:** CNTTK23C

---

## 1. Cấu trúc thư mục `Bai6`

```text
Bai6/
├── .gitignore
├── README.md
├── anh/                                    # Ảnh minh chứng căn cứ chấm điểm (PNG/JPG ≤ 1 MB)
│   ├── CD1.png                             # Chạy đúng: terminal Submission.Api & Grading.Worker
│   ├── CD2.png                             # Chạy đúng: RabbitMQ http://localhost:15672 tab Queues (Ready, Unacked)
│   ├── PT1.png                             # Phá thử 1: gửi thiếu answerText (API 202, worker lỗi, Unacked 1)
│   ├── PT2.png                             # Phá thử 2: tắt RabbitMQ rồi POST (500 BrokerUnreachableException)
│   ├── PT3a.png                            # Phá thử 3a: Grading.Worker đang chấm (Ready 0, Unacked 1)
│   ├── PT3b.png                            # Phá thử 3b: tắt worker giữa lúc chấm -> Ready 1, bật worker khác in GIAO LAI
│   ├── PT4a.png                            # Phá thử 4a: tắt worker, nộp 3 bài (Ready = 3)
│   └── PT4b.png                            # Phá thử 4b: bật lại worker chấm đủ 3 bài (Ready = 0)
├── docs/                                   # Ảnh chụp bổ sung Phần 2 (TaskQueueDemo)
│   ├── 01_taskqueue_ready5.png             # Phần 2 (B4): demo.task.queue Ready = 5
│   ├── p2_02_channels_unacked.png          # Phần 2 (B6–B7): Tab Channels (2 worker, Prefetch=1, Unacked=1)
│   ├── p2_03_queues_empty.png              # Phần 2 (B7): Tab Queues về Ready = 0, Unacked = 0
│   ├── p2_04_taskqueue_logs.png            # Phần 2 (B4–B8 + PI 6.2): Log chạy thật MessageSender & 2 TaskProcessor
│   ├── 02_edusubmit_ready3.png             # Phần 3 (TN1): edusubmit.grading.jobs Ready = 3
│   ├── 03_bt3_unacked1.png                 # Phần 3 (BT3 trước kill W1): Ready = 0, Unacked = 1
│   └── 04_bt3_ready1_after_kill.png        # Phần 3 (BT3 sau kill W1): Ready = 1, Unacked = 0
├── TaskQueueDemo/                          # Phần 2 (Slide 26–45)
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/            # QueueNames + TaskMessage
│       ├── MessageSender/                  # Producer console (gửi N việc, tam-thoi, hong, ưu tiên 1–3)
│       └── TaskProcessor/                  # Worker Service (BackgroundService, ack/nack, prefetch, đếm done/nack)
└── AsyncQueueSubmissionSystem/             # Phần 3 (Slide 46–65)
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http                       # 10 ca kiểm thử HTTP (REST Client)
    └── src/
        ├── EduSubmit.Contracts/            # MessagingNames + 4 records (kèm BT1: Priority = 1)
        ├── Submission.Api/                 # Producer Web API (cổng 5000, trả 202 Accepted, validate BT1)
        ├── Grading.Worker/                 # Consumer chấm bài nền (2s/bài, in priority, autoAck: false)
        └── Notification.Worker/            # Consumer thử nghiệm BT4 (nghe cùng hàng đợi)
```

---

## 2. Hướng dẫn chạy

### Bước 1: Bật RabbitMQ bằng Docker (Cửa sổ 1)
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
Mở trang quản trị tại `http://localhost:15672` (tài khoản `guest` / `guest`).

### Bước 2: Chạy `TaskQueueDemo`
```powershell
# Build
dotnet build TaskQueueDemo/TaskQueueDemo.slnx

# Gửi 5 việc khi chưa có worker (Ready = 5)
dotnet run --project TaskQueueDemo/src/MessageSender -- 5

# Bật 2 worker chia việc
dotnet run --project TaskQueueDemo/src/TaskProcessor
dotnet run --project TaskQueueDemo/src/TaskProcessor -- --Worker:Name=W2

# Thử 3 trường hợp ack/nack và luyện tập ưu tiên (PI 6.2)
dotnet run --project TaskQueueDemo/src/MessageSender -- 1 tam-thoi
dotnet run --project TaskQueueDemo/src/MessageSender -- hong
dotnet run --project TaskQueueDemo/src/MessageSender -- 3 gap 3
```

### Bước 3: Chạy `AsyncQueueSubmissionSystem` (EduSubmit)
```powershell
# Build
dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx

# Cửa sổ 2: API (cổng 5000)
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api

# Cửa sổ 3: Worker chấm bài
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```
Sau đó mở `AsyncQueueSubmissionSystem/requests.http` để gửi các request kiểm thử.

---

## 3. Giải thích kiến trúc

### 3.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- **`200 OK`** mang ý nghĩa *"yêu cầu đã hoàn tất và kết quả cuối cùng nằm ngay trong phản hồi"* (như ở Bài 5 gRPC đồng bộ hoặc endpoint `POST /api/submissions/sync-demo`, máy khách phải chờ trọn 2 giây chấm bài).
- **`202 Accepted`** mang ý nghĩa *"máy chủ đã tiếp nhận yêu cầu hợp lệ, nhưng việc xử lý chưa xong và sẽ diễn ra ở tiến trình nền"*.
- Khi dùng hàng đợi RabbitMQ, `Submission.Api` chỉ làm 3 việc nhanh (~10 ms): kiểm tra đầu vào + cấp `submissionId`, đẩy `GradingJobMessage` vào hàng đợi `edusubmit.grading.jobs`, rồi trả ngay `202 Accepted` kèm header `Location` và `statusUrl` (`"status": "Processing"`).
- Việc chấm bài không nhanh hơn (vẫn mất 2 giây), nhưng **thời gian chờ được tách khỏi kết nối HTTP**, giúp API không bị nghẽn khi có tải đột biến (ví dụ 300 sinh viên cùng nộp bài lúc 23:59) và vẫn tiếp nhận được bài ngay cả khi `Grading.Worker` đang tắt.

### 3.2. Luồng 5 bước của EduSubmit bất đồng bộ

```mermaid
flowchart LR
    C["Sinh viên (Client)"] -->|"① POST /api/submissions"| A["Submission.Api (:5000)"]
    A -->|"② 202 Accepted + statusUrl"| C
    A -->|"③ Publish GradingJobMessage (JSON)"| Q["RabbitMQ: edusubmit.grading.jobs"]
    Q -->|"④ Deliver (autoAck: false)"| W["Grading.Worker"]
    W -->|"⑤ Chấm 2s -> BasicAckAsync"| Q
```

1. **Bước 1 (Đồng bộ):** Máy khách gửi `POST /api/submissions` chứa `assignmentId`, `studentId`, `answerText`, `priority`.
2. **Bước 2 (Đồng bộ):** `Submission.Api` kiểm tra hợp lệ (nếu sai trả `400`), cấp `submissionId`, lưu trạng thái `"Processing"` vào `SubmissionStore`, rồi sau khi đưa việc vào hàng đợi thì trả ngay `202 Accepted` kèm `Location: /api/submissions/{id}`.
3. **Bước 3 (Bất đồng bộ – Put):** `RabbitMqPublisher` tuần tự hóa `GradingJobMessage` thành JSON UTF-8 byte với `Persistent = true` và publish qua default exchange (`""`) với `routingKey = "edusubmit.grading.jobs"`.
4. **Bước 4 (Bất đồng bộ – Notify/Deliver):** RabbitMQ đẩy thông điệp tới một `Grading.Worker` đang rảnh (`autoAck: false`, `prefetchCount: 1`).
5. **Bước 5 (Xác nhận – ACK):** `Grading.Worker` chấm điểm (giả lập 2 giây), in kết quả `"Da cham submission ..."`, rồi mới gửi `BasicAckAsync` để broker xóa thông điệp khỏi hàng đợi.

### 3.3. Ý nghĩa `Ready` và `Unacked` trong RabbitMQ Management (`localhost:15672`)
- **`Ready`:** Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho bất kỳ consumer nào.
- **`Unacked` (Unacknowledged):** Số thông điệp broker **đã giao** cho worker nhưng **chưa nhận được ACK/NACK**. Trong lúc 1 worker có `prefetchCount = 1` đang chấm bài (2 giây), `Unacked = 1`.
- Khi worker xử lý xong và gọi `BasicAckAsync`, thông điệp bị xóa khỏi broker (`Unacked` giảm về 0). Nếu worker sập hoặc bị tắt trước khi ACK, kết nối TCP đóng lại và broker tự động chuyển thông điệp từ `Unacked` quay về `Ready` để giao lại cho worker khác.

#### Minh chứng Phần 2 – `TaskQueueDemo` (Slide 35, 40, 43)

1. **Bước 4 – Gửi 5 việc khi chưa có worker (`Ready = 5, Unacked = 0`):**

   ![TaskQueueDemo Ready = 5](docs/01_taskqueue_ready5.png)

2. **Bước 6–7 – Tab Channels khi 2 worker (W1, W2) đang xử lý song song (`Prefetch = 1, Unacked = 1` trên mỗi kênh):**

   ![TaskQueueDemo Channels Unacked = 1](docs/p2_02_channels_unacked.png)

3. **Bước 7 – Tab Queues sau khi 2 worker xử lý xong (`Ready = 0, Unacked = 0`):**

   ![TaskQueueDemo Queues Ready = 0](docs/p2_03_queues_empty.png)

4. **Log chạy thật `MessageSender` & 2 `TaskProcessor` (W1, W2) – chia 5 việc, lỗi tạm `requeue=true` (`GIAO LAI`), JSON hỏng `requeue=false`, và luyện tập PI 6.2 (`3 gap 3` xử lý 1 giây):**

   ![TaskQueueDemo Terminal Logs](docs/p2_04_taskqueue_logs.png)

#### Ảnh minh chứng Thí nghiệm 1 (EduSubmit) – Tắt worker, nộp 3 bài (`Ready = 3, Unacked = 0`)
![EduSubmit Ready = 3](docs/02_edusubmit_ready3.png)

Log chạy thật khi bật lại `Grading.Worker` chấm 3 bài tồn:
```text
[15:48:42] [W1] Nhan #1001 (priority=1), cham 2s...
[15:48:44] [W1] Da cham submission 1001: score=8, student=SV001, priority=1 (tong 1)
[15:48:44] [W1] Nhan #1002 (priority=2), cham 2s...
[15:48:46] [W1] Da cham submission 1002: score=8, student=SV002, priority=2 (tong 2)
[15:48:46] [W1] Nhan #1003 (priority=3), cham 2s...
[15:48:48] [W1] Da cham submission 1003: score=8, student=SV003, priority=3 (tong 3)
```

### 3.4. Ảnh minh chứng chạy đúng (`anh/CD1.png`, `anh/CD2.png`)

- **CD1 – Terminal `Submission.Api` (202 Accepted) và `Grading.Worker` (in `Da cham submission ...`):**

  ![CD1](anh/CD1.png)

- **CD2 – Trang quản trị RabbitMQ `http://localhost:15672` tab Queues (`Ready`, `Unacked`):**

  ![CD2](anh/CD2.png)

---

## 4. Kết quả bài tập cuối chương (BT1 – BT4)

### BT1 (Bắt buộc): Thêm `Priority` (1–3) và kiểm tra đầu vào trả `400`
- Đã thêm tham số `int Priority = 1` vào **cuối** hai record `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts/Messages.cs` để giữ tương thích ngược với client/worker cũ.
- Trong `Submission.Api/Program.cs`:
  - Kiểm tra `StudentId` và `AnswerText` không rỗng -> sai trả `400 Bad Request` (`{"error":"studentId va answerText la bat buoc."}`).
  - Kiểm tra `Priority` trong khoảng `1..3` -> sai trả `400 Bad Request` (`{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`).
- Trong `Grading.Worker/Program.cs`: in mức ưu tiên khi nhận và khi chấm xong (`Nhan #1002 (priority=3), cham 2s...`).
- Đã chạy kiểm thử thật với `Submission.Api`:
  - `POST` với `priority = 9` -> `400 {"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`
  - `POST` thiếu `answerText` -> `400 {"error":"studentId va answerText la bat buoc."}`

### BT2: Chạy 3 `Grading.Worker` cùng lúc với 10 bài nộp (Competing Consumers)
Chạy thật 3 tiến trình worker ở 3 cửa sổ (`WORKER_NAME=W1`, `W2`, `W3`, mỗi worker đặt `BasicQosAsync(0, 1, false)`), sau đó gửi 10 bài liên tiếp (`1008` → `1017`, chạy từ `15:51:07` đến `15:51:15`, tổng ~8 giây):

| Worker | Bài đã chấm (số đo thật) | Số bài |
| :--- | :--- | :---: |
| **W1** | `1009`, `1012`, `1015` | 3 |
| **W2** | `1008`, `1011`, `1014`, `1017` | 4 |
| **W3** | `1010`, `1013`, `1016` | 3 |
| **Tổng** | **Không bài nào bị trùng** | **10** |

**Giải thích:**
- Khi nhiều worker cùng lắng nghe **một hàng đợi** (`edusubmit.grading.jobs`), RabbitMQ áp dụng mô hình **Competing Consumers**: mỗi thông điệp chỉ được giao cho **đúng một** worker.
- Nhờ `prefetchCount = 1`, mỗi worker chỉ giữ tối đa 1 việc chưa ACK; ai chấm xong sớm thì nhận tiếp việc mới, giúp chia tải công bằng theo tốc độ thực tế. Tổng thời gian chấm 10 bài giảm từ ~20 giây (1 worker) xuống ~8 giây (3 worker) mà **không cần sửa bất kỳ dòng code nào của `Submission.Api`**.

### BT3: Tắt worker trước khi ACK và quan sát giao lại
1. Đặt `$env:GRADING_DELAY_SECONDS="25"; $env:WORKER_NAME="W1"` rồi chạy `Grading.Worker`, gửi 1 bài `#1007`.
2. **Trước khi tắt W1:** W1 in `[15:50:10] [W1] Nhan #1007 (priority=1), cham 25s...`. Trang `15672` hiển thị `Ready = 0, Unacked = 1`:

   ![BT3 trước khi kill W1 - Ready 0 Unacked 1](docs/03_bt3_unacked1.png)

3. **Tắt đột ngột W1 (kill trước khi ACK):** Kênh/kết nối đóng trước khi `BasicAckAsync` được gọi. RabbitMQ lập tức đưa thông điệp quay lại hàng đợi: `Ready = 1, Unacked = 0`:

   ![BT3 sau khi kill W1 - Ready 1 Unacked 0](docs/04_bt3_ready1_after_kill.png)

4. **Bật W2 (`$env:WORKER_NAME="W2"`):** W2 nhận lại bài `#1007` với cờ `ea.Redelivered == true`, chấm xong rồi ACK:
   ```text
   [15:50:34] [W2] Nhan #1007 (priority=1) GIAO LAI, cham 2s...
   [15:50:36] [W2] Da cham submission 1007: score=8, student=SV777, priority=1 (tong 1)
   ```
- **Kết luận:** Cơ chế `autoAck: false` đảm bảo ngữ nghĩa **at-least-once** (không mất việc khi worker sập, nhưng có thể giao lại nên ứng dụng cần xử lý chống trùng / idempotent ở hệ thống thật).

### BT4: `Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`
- **Kết quả chạy thật (gửi 4 bài `1018` → `1021`):**
  ```text
  [15:51:20] [W1] Da cham submission 1018: score=8, student=SV101, priority=1 (tong 1)
  [Notification] Ghi nhat ky: submission 1019 cua SV102 (priority=1)
  [Notification] Ghi nhat ky: submission 1020 cua SV103 (priority=1)
  [Notification] Ghi nhat ky: submission 1021 cua SV104 (priority=1)
  ```
- **Hiện tượng:** **Cả hai KHÔNG cùng nhận mỗi bài.** Vì RabbitMQ chia đều thông điệp cho các consumer trên cùng một queue (competing consumers), `Notification.Worker` (không có delay 2s nên lấy rất nhanh) đã "cướp" mất **3/4 bài** (`1019`, `1020`, `1021`), ghi log rồi gửi `BasicAckAsync` làm xóa luôn thông điệp. Những bài đó **không bao giờ được `Grading.Worker` chấm** và kẹt mãi ở trạng thái `Processing`.
- **Đề xuất cách sửa (Fanout Exchange – Bài 7):**
  - Không để hai dịch vụ có vai trò khác nhau nghe chung một queue.
  - Thay vào đó, giữ hàng đợi `edusubmit.grading.jobs` chỉ cho các bản sao của `Grading.Worker`. Khi chấm xong (hoặc khi có sự kiện bài nộp mới), producer phát sự kiện vào một **`fanout` exchange** (ví dụ `edusubmit.events`).
  - Mỗi dịch vụ tạo **một hàng đợi riêng** (`edusubmit.notification.queue`, `edusubmit.audit.queue`) và bind vào `fanout` exchange đó. Khi có sự kiện, exchange sẽ **sao chép** thông điệp sang tất cả các hàng đợi đã bind để mọi dịch vụ liên quan đều nhận đủ mà không tranh giành nhau.

---

## 5. Phá thử

### 5.1. Bảng phá thử EduSubmit (`AsyncQueueSubmissionSystem`)

| Mã | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| :---: | :--- | :--- | :--- | :--- | :---: |
| **PT1** | **POST thiếu `answerText`** *(bắt buộc)* | Trước khi thêm validation BT1: API vẫn nhận và trả 202, nhưng worker gặp lỗi khi chấm. Sau BT1: API chặn trả 400. | Trước BT1: API trả `202 Accepted`; `Grading.Worker` lỗi `NullReferenceException` trước `BasicAckAsync` làm `Unacked = 1` kẹt mãi. Sau BT1: API trả `400 Bad Request` `{"error":"studentId va answerText la bat buoc."}`, không đẩy vào queue. | Phải kiểm tra đầu vào ngay ở cửa API để tránh thông điệp lỗi (poison message) lọt vào hàng đợi gây kẹt `Unacked`. | ![PT1](anh/PT1.png) |
| **PT2** | **Tắt RabbitMQ rồi POST hợp lệ** | API không kết nối được broker cổng 5672 và trả lỗi 500. | API trả `HTTP 500 Internal Server Error` kèm `RabbitMQ.Client.Exceptions.BrokerUnreachableException` (`Connection failed, host 127.0.0.1:5672`). | Hàng đợi tách rời sự phụ thuộc vào worker nhưng chuyển điểm phụ thuộc sang broker (RabbitMQ phải luôn sẵn sàng). | ![PT2](anh/PT2.png) |
| **PT3** | **Tắt `Grading.Worker` giữa lúc chấm, bật worker khác** | Thông điệp chưa ACK sẽ quay lại hàng đợi (`Unacked 1` → `Ready 1`), worker khác nhận lại kèm cờ `GIAO LAI`. | Lúc W1 đang chấm `#1007`: `Ready = 0, Unacked = 1`. Tắt W1 trước ACK → `Ready = 1, Unacked = 0`. Bật W2 → in `[W2] Nhan #1007 (priority=1) GIAO LAI, cham 2s...` và chấm xong. | Nhờ `autoAck: false`, broker giữ thông điệp đến khi nhận `BasicAckAsync`; kết nối đóng sớm thì giao lại (*at-least-once*). | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | **Tắt worker, nộp 3 bài, bật lại worker** | API vẫn trả `202 Accepted` cho cả 3 bài; queue giữ `Ready = 3`; bật lại worker sẽ tự chấm hết về `Ready = 0`. | Cả 3 lần POST trả `202 Accepted` (19–31 ms), tab Queues hiện `Ready = 3, Unacked = 0`. Bật lại `Grading.Worker` → chấm lần lượt 3 bài (mỗi bài 2s), tab Queues về `Ready = 0, Unacked = 0`. | Hàng đợi đóng vai trò bộ đệm tách rời thời gian (*temporal decoupling*), không mất bài khi worker tạm tắt. | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |
| **PT5** | **POST JSON hỏng `{ abc`** | Minimal API không parse được JSON và trả `400 Bad Request`. | `HTTP 400 Bad Request` (`BadHttpRequestException`), không có thông điệp nào vào hàng đợi. | ASP.NET Core Minimal API từ chối ngay khi đọc body không hợp lệ. | — |
| **PT6** | **`Notification.Worker` nghe chung queue `edusubmit.grading.jobs`** | Hai worker chia nhau thông điệp khiến nhiều bài không được chấm. | `Notification.Worker` lấy mất 3/4 bài (`1019`, `1020`, `1021`), `Grading.Worker` chỉ chấm 1 bài (`1018`). | Một hàng đợi = competing consumers (chia việc); muốn nhiều dịch vụ cùng nhận phải dùng `fanout` exchange + queue riêng (BT4). | — |

### 5.2. Phá thử `TaskQueueDemo`

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| **Đặt `autoAck: true`, tắt worker khi đang xử lý** | Thông điệp đang làm dở sẽ bị mất. | Thông điệp MẤT (ví dụ gửi 3 việc chỉ xong 2), không quay lại hàng đợi. | Với `autoAck: true`, broker xóa ngay thông điệp ngay khi vừa giao cho worker mà không chờ xử lý xong. |
| **Quên gọi `BasicAckAsync`** | Hàng đợi giữ thông điệp ở trạng thái chưa xác nhận. | Cột `Unacked` tăng mãi (đến giới hạn prefetch thì worker đứng yên); tắt worker thì toàn bộ quay về `Ready`. | Broker chờ xác nhận từ worker; khi kết nối đóng mà chưa ACK, broker trả thông điệp về `Ready`. |
| **Khai báo lại `demo.task.queue` với `durable: false`** | Broker báo lỗi xung đột cấu hình hàng đợi. | Lỗi `406 PRECONDITION_FAILED - inequivalent arg 'durable' for queue ...: received 'false' but current is 'true'`. | Cùng một tên hàng đợi phải khai báo cùng bộ tham số ở cả producer và consumer. |
| **Gửi thông điệp hỏng (`MessageSender -- hong`)** | Worker không parse được JSON và loại bỏ thông điệp. | Worker log `Thong diep hong, tu choi (nack, requeue=false)` và tăng biến đếm `_nacks`; queue không bị kẹt vòng lặp vô hạn. | Lỗi định dạng không thể tự hết khi thử lại nên phải dùng `BasicNackAsync(..., requeue: false)`. |

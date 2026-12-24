# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service (RabbitMQ)

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai6/`

```text
Bai6/
├─ README.md                                  # Báo cáo thiết kế, giải thích kỹ thuật, log thật, ảnh minh chứng, bảng BT2/BT4 & phá thử
├─ requests.http                              # 10 ca kiểm thử REST cổng 5000 (đủ 6+ ca bắt buộc, BT1 priority 3/9 & ghi chú tắt RabbitMQ)
├─ images/                                    # 34 ảnh chụp thật từ VS Code, terminal và RabbitMQ Management UI (http://localhost:15672)
├─ anh/                                       # 8 ảnh chuẩn theo thông báo 17/12/2026 (CD1, CD2, PT1, PT2, PT3a/b, PT4a/b)
├─ TaskQueueDemo/                             # Phần 2 + Luyện tập PI 6.2 (hàng đợi demo.task.queue)
│  ├─ TaskQueueDemo.slnx
│  ├─ .gitignore
│  └─ src/
│     ├─ Messaging.Contracts/
│     │  ├─ Messaging.Contracts.csproj
│     │  └─ TaskMessage.cs                    # QueueNames.TaskQueue ("demo.task.queue") + TaskMessage
│     ├─ MessageSender/                       # Console producer (đối số: <so_luong> [ten] [priority 1-3] | hong | --transient)
│     │  ├─ MessageSender.csproj              # RabbitMQ.Client 7.2.2
│     │  └─ Program.cs
│     └─ TaskProcessor/                       # .NET Worker Service (BackgroundService, IConnection singleton, autoAck=false, qos=1)
│        ├─ TaskProcessor.csproj              # Microsoft.Extensions.Hosting, RabbitMQ.Client 7.2.2
│        ├─ appsettings.json                  # RabbitMQ:HostName, Worker:Name/DelaySeconds/PrefetchCount
│        ├─ Program.cs                        # AutomaticRecoveryEnabled = true
│        └─ QueueWorker.cs                    # Ack, Nack (requeue true/false), priority 3 xử lý 1s, đếm done/nacks khi dừng
└─ AsyncQueueSubmissionSystem/                # Phần 3 + BT1 + BT2 + BT3 + BT4 (API cổng 5000, queue edusubmit.grading.jobs)
   ├─ AsyncQueueSubmissionSystem.slnx
   ├─ .gitignore
   └─ src/
      ├─ EduSubmit.Contracts/
      │  ├─ EduSubmit.Contracts.csproj
      │  └─ Messages.cs                       # MessagingNames.GradingQueue + 4 record (có Priority = 1 ở cuối theo BT1)
      ├─ Submission.Api/                      # Web API producer (cổng 5000, singleton IConnection, trả 202 Accepted)
      │  ├─ Submission.Api.csproj             # RabbitMQ.Client 7.2.2
      │  ├─ appsettings.json                  # RabbitMq:HostName = "localhost"
      │  ├─ Properties/launchSettings.json    # http://localhost:5000
      │  └─ Program.cs                        # GET /, POST /api/submissions (BT1 validate -> 400), GET /api/submissions/{id}
      ├─ Grading.Worker/                      # Console consumer (WORKER_NAME, GRADING_DELAY_SECONDS, autoAck=false, qos=1)
      │  ├─ Grading.Worker.csproj             # RabbitMQ.Client 7.2.2
      │  └─ Program.cs
      └─ Notification.Worker/                 # BT4: Console consumer nghe thử cùng queue edusubmit.grading.jobs
         ├─ Notification.Worker.csproj        # RabbitMQ.Client 7.2.2
         └─ Program.cs
```

### Hướng dẫn build và chạy

**1. Khởi động RabbitMQ (Docker — cửa sổ 1):**
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
- Cổng `5672`: AMQP (ứng dụng .NET kết nối vào).
- Cổng `15672`: RabbitMQ Management UI (`http://localhost:15672`, tài khoản mặc định `guest` / `guest`).

**2. `TaskQueueDemo`:**
```powershell
cd TaskQueueDemo
dotnet build TaskQueueDemo.slnx

# Gửi 5 việc khi chưa bật worker (kiểm tra Ready = 5)
dotnet run --project src/MessageSender -- 5

# Bật 2 worker (mỗi lệnh một cửa sổ)
dotnet run --project src/TaskProcessor
dotnet run --project src/TaskProcessor -- --Worker:Name=W2

# Thử lỗi tạm thời (requeue=true), JSON hỏng (requeue=false) và ưu tiên 3 (xử lý 1s)
dotnet run --project src/MessageSender -- 1 tam-thoi
dotnet run --project src/MessageSender -- hong
dotnet run --project src/MessageSender -- 3 gap 3
```

**3. `AsyncQueueSubmissionSystem` (EduSubmit):**
```powershell
cd AsyncQueueSubmissionSystem
dotnet build AsyncQueueSubmissionSystem.slnx

# Cửa sổ 2 - API nhận bài (cổng 5000)
dotnet run --project src/Submission.Api --urls http://localhost:5000

# Cửa sổ 3 - Worker chấm bài
dotnet run --project src/Grading.Worker

# Chạy 3 worker cho BT2 (mỗi lệnh một cửa sổ)
$env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker
$env:WORKER_NAME="W2"; dotnet run --project src/Grading.Worker
$env:WORKER_NAME="W3"; dotnet run --project src/Grading.Worker

# Thử BT3 (tắt worker giữa chừng khi đang chấm 10 giây)
$env:GRADING_DELAY_SECONDS="10"; $env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker

# Thử BT4 (Notification.Worker nghe cùng hàng đợi)
dotnet run --project src/Notification.Worker
```

---

## 2. Giải thích kiến trúc và kỹ thuật

### 2.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- **`200 OK`** mang nghĩa thao tác đã hoàn thành và thân phản hồi chứa kết quả cuối cùng (ví dụ `score` ở Bài 5 gRPC đồng bộ, nơi máy khách phải chờ trọn `~2 giây` chấm bài trong kết nối HTTP).
- **`202 Accepted`** mang nghĩa hệ thống **đã tiếp nhận trách nhiệm xử lý**, công việc đã được đưa an toàn vào hàng đợi RabbitMQ nhưng **chưa chấm xong**. Kèm theo đó, API trả header `Location: /api/submissions/{submissionId}` và JSON chứa `status: "Processing"` cùng `statusUrl` để máy khách biết đường tra cứu lại.
- Hàng đợi **không** làm việc chấm bài nhanh hơn (mỗi bài vẫn mất 2 giây ở worker); nó chỉ **dời thời gian chờ** ra khỏi kết nối HTTP sang tiến trình nền, giúp giải phóng API, tránh timeout khi chấm lâu, và hấp thụ tải đột biến trước hạn chót.
- Theo đúng phạm vi Bài 6 (một chiều API → RabbitMQ → Worker), `GET /api/submissions/{submissionId}` giữ nguyên trạng thái `"Processing"` trong `SubmissionStore`; vòng phản hồi ngược (`SubmissionGraded` qua `fanout exchange` + SignalR) sẽ hoàn thiện ở Bài 7.

### 2.2. Luồng xử lý 5 bước của EduSubmit (bất đồng bộ)

```mermaid
flowchart LR
    C["Sinh viên (Máy khách)"] -->|"1. POST /api/submissions"| A["Submission.Api (Producer, :5000)"]
    A -->|"2. 202 Accepted + statusUrl"| C
    A -->|"3. BasicPublishAsync (JSON, Persistent)"| Q["RabbitMQ (:5672) / edusubmit.grading.jobs"]
    Q -->|"4. BasicConsumeAsync (autoAck=false, qos=1)"| W["Grading.Worker (Consumer, không mở cổng)"]
    W -->|"5. Chấm 2s -> BasicAckAsync"| Q
```

```text
[1] Máy khách gửi POST /api/submissions tới Submission.Api (:5000)
[2] Submission.Api kiểm tra đầu vào (BT1), cấp submissionId, lưu "Processing"
    -> trả ngay 202 Accepted + Location + statusUrl (≈ 46–65 ms sau warm-up)
[3] Submission.Api đóng gói GradingJobMessage -> JSON UTF-8 -> BasicPublishAsync
    vào default exchange "", routingKey = "edusubmit.grading.jobs" (Persistent = true)
[4] RabbitMQ giữ thông điệp bền vững (durable = true) và đẩy cho MỘT Grading.Worker đang rảnh
[5] Grading.Worker chấm điểm (2 giây), in "Da cham submission ...", sau đó mới gọi BasicAckAsync
    -> RabbitMQ xóa thông điệp khỏi hàng đợi.
```

- **Điểm hẹn duy nhất** giữa API và Worker là hằng tên hàng đợi `MessagingNames.GradingQueue` (`"edusubmit.grading.jobs"`) và hợp đồng `EduSubmit.Contracts` (không gọi trực tiếp nhau).
- Lưu ý cấu trúc: `Submission.Api` tái sử dụng một `IConnection` duy nhất (`singleton` có `SemaphoreSlim` và `AutomaticRecoveryEnabled = true`). Đo thực tế cho thấy lần gọi đầu mất `223–443 ms` (khởi tạo kết nối TCP/AMQP + JIT), các lần sau còn `46–65 ms` (vẫn nhanh hơn nhiều so với `~2 000 ms` chờ chấm); độ trễ `~46 ms` còn lại chủ yếu đến từ `CreateChannelAsync` + `QueueDeclareAsync` trên mỗi lượt publish.

### 2.3. Ý nghĩa của `Ready` và `Unacked` (và `Durable` / `Persistent` / `Prefetch`)
- **`Ready`**: số thông điệp **đang nằm chờ trong hàng đợi** chưa được giao cho consumer nào (ví dụ khi tắt worker và gửi 3 bài thì `Ready = 3, Unacked = 0`).
- **`Unacked`**: số thông điệp broker **đã giao cho consumer** nhưng chưa nhận được `BasicAckAsync` hoặc `BasicNackAsync` (ví dụ khi `W1` đang chấm 1 bài với `autoAck: false` thì `Unacked = 1`). Nếu `W1` bị dừng trước khi ACK, broker phát hiện kết nối đóng và trả thông điệp về lại `Ready` để worker khác nhận (`Redelivered = true`).
- **`durable: true` + `Persistent = true`**: đảm bảo cả vỏ hàng đợi lẫn nội dung thông điệp được ghi xuống đĩa để sống sót qua lần khởi động lại broker.
- **`BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)`**: mỗi worker chỉ cầm tối đa 1 việc chưa xong, giúp chia việc công bằng theo tốc độ thật thay vì bị một worker ôm toàn bộ hàng đợi.

### 2.4. BT2 — Ba `Grading.Worker` cạnh tranh trên 10 bài nộp (kết quả chạy thật)
Cơ chế: **competing consumers** (nhiều worker cùng lắng nghe một hàng đợi `edusubmit.grading.jobs`). Với `prefetchCount: 1` (chạy với `GRADING_DELAY_SECONDS=5` để quan sát trực quan trên RabbitMQ Management UI), tại giữa quá trình chạy hàng đợi ghi nhận **`Ready = 7, Unacked = 3, Total = 10, Consumers = 3`**.

| Worker | Các bài đã chấm (`submissionId`) | Điểm tương ứng | Số bài |
| :--- | :--- | :--- | :---: |
| **W1** | `1001`, `1004`, `1007`, `1010` | `8`, `8`, `8`, `8` | **4** |
| **W2** | `1002`, `1005`, `1008` | `8`, `8`, `8` | **3** |
| **W3** | `1003`, `1006`, `1009` | `8`, `8`, `8` | **3** |
| **Tổng** | **Không có bài nào bị trùng** | — | **10** |

- **Giải thích:** RabbitMQ phân phối mỗi thông điệp cho **đúng một** consumer theo lượt rảnh (round-robin kết hợp `prefetch = 1`). Nhờ `W1`–`W3` chấm song song, thời gian xử lý giảm khoảng 3 lần so với 1 worker mà **không cần sửa bất kỳ dòng nào của `Submission.Api`**.

![BT2 giữa chừng trên RabbitMQ UI: Ready=7, Unacked=3, Consumers=3](images/26_bt2_giua_chung.png)
![BT2 ba worker W1, W2, W3 chia nhau 10 bài không trùng](images/27_bt2_3worker.png)

### 2.5. BT4 — Chạy `Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`
- **Thí nghiệm:** Chạy song song `Grading.Worker [W2]` và `Notification.Worker` đều đăng ký `edusubmit.grading.jobs`, sau đó gửi 4 bài nộp (`1012`, `1013`, `1014`, `1015`).
- **Kết quả chạy thật:**
  - `Grading.Worker [W2]` **chỉ nhận 1 bài** (`1012` của `SV101`, `score=8`).
  - `Notification.Worker` **lấy mất 3 bài** (`1013` của `SV102`, `1014` của `SV103`, `1015` của `SV104`), chỉ in nhật ký rồi `BasicAckAsync` — khiến 3 bài này **không hề được chấm** và sẽ kẹt ở trạng thái `"Processing"` mãi mãi.
- **Kết luận:** **Không** thể để hai dịch vụ khác vai trò cùng nghe một hàng đợi, vì một hàng đợi luôn hoạt động theo cơ chế **chia nhau** (`competing consumers`), không phải sao chép cho mọi bên.
- **Đề xuất cách sửa (fanout exchange — Bài 7):** Chuyển sang mẫu **Publish–Subscribe**: khi chấm xong, `Grading.Worker` phát sự kiện `SubmissionGraded` vào một **`fanout exchange`**; mỗi dịch vụ phụ (như `Notification.Worker`, `AuditLog.Worker`, dịch vụ SignalR) tự khai báo **một hàng đợi riêng** và bind vào exchange đó. Khi đó mỗi sự kiện được **sao chép** đến tất cả các hàng đợi để các dịch vụ cùng xử lý độc lập mà không tranh giành công việc chấm bài của `Grading.Worker`.

![BT4 Grading.Worker W2 và Notification.Worker chia nhau cùng hàng đợi](images/31_bt4_chia_nhau.png)
![BT4 bài bị Notification.Worker lấy mất kẹt Processing](images/32_bt4_ket_processing.png)

---

## 3. Kết quả chạy thật (log và ảnh chụp thực tế)

Toàn bộ ảnh chụp thật từ VS Code, REST Client, terminal và RabbitMQ Management UI (`http://localhost:15672`) được lưu trong thư mục [`anh/`](anh/) (`CD1.png`, `CD2.png`, `PT1.png`–`PT4b.png`) và [`images/`](images/) (`01_code_sender.png` → `34_tq_tat_rabbitmq.png`).

- **Ảnh chạy đúng chuẩn (`CD1`, `CD2` — có đường dẫn `dtc245200452` và `git rev-parse --short HEAD`):**
  ![Chạy đúng CD1 - API, Worker và REST Client](anh/CD1.png)
  ![Chạy đúng CD2 - RabbitMQ Management UI tab Queues](anh/CD2.png)

- **Ảnh mã nguồn & build (0 Warning, 0 Error):**
  ![Build cả 2 solution thành công](images/06_build.png)
  *(Mã nguồn chính: [`01_code_sender.png`](images/01_code_sender.png), [`02_code_queueworker.png`](images/02_code_queueworker.png), [`03_code_messages_bt1.png`](images/03_code_messages_bt1.png), [`04_code_api_202.png`](images/04_code_api_202.png), [`05_code_grading_worker.png`](images/05_code_grading_worker.png))*

### 3.1. `TaskQueueDemo` (gửi 5 việc khi chưa bật worker → bật 2 worker + PI 6.2)
```text
> dotnet run --project src/MessageSender -- 5
[14:52:09.449] Da gui TASK-0001: Cham bai 1 (uu tien 1, 106 byte)
...
[14:52:09.456] Da gui TASK-0005: Cham bai 5 (uu tien 1, 107 byte)
Xong. Da dua 5 cong viec vao 'demo.task.queue' tai localhost. Khong cho ai xu ly!

> docker exec edusubmit-rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged durable
demo.task.queue	5	0	true

> dotnet run --project src/TaskProcessor                       # W1
> dotnet run --project src/TaskProcessor -- --Worker:Name=W2   # W2
[W1] Nhan TASK-0002: Cham bai 2 (uu tien 1) -> dang xu ly 2s...   [W2] Nhan TASK-0001: Cham bai 1 (uu tien 1) -> dang xu ly 2s...
[W1] Xong TASK-0002 -> ack. Tong da xu ly: 1                      [W2] Xong TASK-0001 -> ack. Tong da xu ly: 1
[W1] Nhan TASK-0003: Cham bai 3 (uu tien 1) -> dang xu ly 2s...   [W2] Nhan TASK-0004: Cham bai 4 (uu tien 1) -> dang xu ly 2s...
[W1] Nhan TASK-0005: Cham bai 5 (uu tien 1) -> dang xu ly 2s...

> dotnet run --project src/MessageSender -- 1 tam-thoi
[W1] TASK-0001 loi tam thoi -> nack, requeue=true (tra lai hang doi)
[W2] Nhan TASK-0001: tam-thoi 1 (uu tien 1) (GIAO LAI) -> dang xu ly 2s...
[W2] Xong TASK-0001 -> ack. Tong da xu ly: 3

> dotnet run --project src/MessageSender -- hong
[W1] Thong diep hong, tu choi (nack, requeue=false): { day-khong-phai-json

> dotnet run --project src/MessageSender -- 3 gap 3
[W2] Nhan TASK-0001: gap 1 (uu tien 3) -> dang xu ly 1s...
[W1] Nhan TASK-0002: gap 2 (uu tien 3) -> dang xu ly 1s...
[W2] Nhan TASK-0003: gap 3 (uu tien 3) -> dang xu ly 1s...
=> rabbitmqctl: demo.task.queue  0  0  true
```

![TaskQueueDemo - RabbitMQ Queues Ready = 5 (Slide 35)](images/08_tq_queues_ready5.png)
![TaskQueueDemo - Hai worker W1 và W2 chia việc](images/09_tq_2worker.png)
![TaskQueueDemo - PI 6.2 ưu tiên 3 xử lý 1 giây](images/10_tq_pi62_uutien3.png)
*(Ảnh bổ sung: [`07_tq_gui5.png`](images/07_tq_gui5.png), [`11_tq_tamthoi_hong.png`](images/11_tq_tamthoi_hong.png), [`12_tq_ctrlc_tongket.png`](images/12_tq_ctrlc_tongket.png), [`13_tq_restart_persistent.png`](images/13_tq_restart_persistent.png))*

### 3.2. `AsyncQueueSubmissionSystem` — TN1 (tắt worker, nộp 3 bài, bật lại)
```text
TN1 POST #1 -> 202 (312ms): {"submissionId":1001,"status":"Processing","statusUrl":"/api/submissions/1001"}
TN1 POST #2 -> 202 (63ms):  {"submissionId":1002,"status":"Processing","statusUrl":"/api/submissions/1002"}
TN1 POST #3 -> 202 (86ms):  {"submissionId":1003,"status":"Processing","statusUrl":"/api/submissions/1003"}
rabbitmqctl: edusubmit.grading.jobs  Ready=3  Unacked=0  Consumers=0

# Sau khi bật Grading.Worker:
Grading.Worker [W1] dang lang nghe hang doi edusubmit.grading.jobs.
[14:58:32] [W1] Nhan #1001 (priority=1), cham 2s...
[14:58:34] [W1] Da cham submission 1001: score=8, student=SV001, priority=1 (tong 1)
[14:58:34] [W1] Nhan #1002 (priority=1), cham 2s...
[14:58:36] [W1] Da cham submission 1002: score=8, student=SV002, priority=1 (tong 2)
[14:58:36] [W1] Nhan #1003 (priority=1), cham 2s...
[14:58:38] [W1] Da cham submission 1003: score=8, student=SV003, priority=1 (tong 3)
```

![TN1 - RabbitMQ Queues Ready = 3 khi tắt worker (Slide 56)](images/24_tn1_ready3.png)
![TN1 - Bật lại Grading.Worker chấm đủ 3 bài tồn](images/25_tn1_bat_lai_cham3.png)
*(Ảnh gửi 3 bài: [`23_tn1_nop3.png`](images/23_tn1_nop3.png))*

### 3.3. `AsyncQueueSubmissionSystem` — BT1 (`priority` + kiểm tra `400`) & đo độ trễ
```text
GET  /                      -> 200: Submission.Api dang chay. POST /api/submissions -> queue edusubmit.grading.jobs
POST #2 (priority=3)        -> 202: {"submissionId":1002,"status":"Processing","statusUrl":"/api/submissions/1002"}
Worker log                  -> [14:56:51] [W1] Nhan #1002 (priority=3), cham 2s...
                               [14:56:53] [W1] Da cham submission 1002: score=8, student=SV002, priority=3 (tong 2)
GET  /api/submissions/1001  -> 200: {"submissionId":1001,"status":"Processing"}
GET  /api/submissions/9999  -> 404
POST thiếu answerText       -> 400: {"error":"studentId va answerText la bat buoc."}
POST priority = 9           -> 400: {"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}
POST { abc                  -> 400 (BadHttpRequestException)

# Đo 5 lần POST liên tiếp bằng HttpClient (sau warm-up, singleton IConnection):
Call 1: 202 in 223 ms -> submissionId 1001
Call 2: 202 in  50 ms -> submissionId 1002
Call 3: 202 in  46 ms -> submissionId 1003
Call 4: 202 in  46 ms -> submissionId 1004
Call 5: 202 in  47 ms -> submissionId 1005
```

![POST /api/submissions trả 202 Accepted + Location](images/15_api_post_202.png)
![BT1 - POST priority=3 trả 202 và Grading.Worker in priority=3](images/17_bt1_priority3.png)
![BT1 - Thiếu answerText trả 400 Bad Request](images/20_thieu_answertext_400.png)
![BT1 - priority=9 trả 400 Bad Request](images/21_bt1_priority9_400.png)
*(Ảnh các ca `requests.http` khác: [`14_api_get_root.png`](images/14_api_get_root.png), [`16_worker_da_cham.png`](images/16_worker_da_cham.png), [`18_get_status_200.png`](images/18_get_status_200.png), [`19_get_404.png`](images/19_get_404.png), [`22_json_hong_400.png`](images/22_json_hong_400.png), [`33_tat_rabbitmq_500.png`](images/33_tat_rabbitmq_500.png), [`34_tq_tat_rabbitmq.png`](images/34_tq_tat_rabbitmq.png))*

### 3.4. `AsyncQueueSubmissionSystem` — BT3 (tắt worker trước ACK → `GIAO LAI`)
```text
BT3 POST -> {"submissionId":1011,"status":"Processing","statusUrl":"/api/submissions/1011"}
[14:58:57] [W1] Nhan #1011 (priority=1), cham 10s...
# Trong khi W1 đang giữ bài (chưa ACK):
edusubmit.grading.jobs	Ready=0	Unacked=1	Consumers=1
# Sau khi tắt W1 đột ngột (Stop-Process / Ctrl+C):
edusubmit.grading.jobs	Ready=1	Unacked=0	Consumers=0
# Khởi động W2:
[14:59:04] [W2] Nhan #1011 (priority=1) GIAO LAI, cham 2s...
[14:59:06] [W2] Da cham submission 1011: score=8, student=SV777, priority=1 (tong 1)
```

![BT3 trước khi tắt W1: Ready = 0, Unacked = 1](images/28_bt3_truoc_unacked1.png)
![BT3 sau khi tắt W1 trước ACK: Ready = 1, Unacked = 0](images/29_bt3_sau_ready1.png)
![BT3 bật W2 nhận lại tin với GIAO LAI](images/30_bt3_giao_lai.png)

### 3.5. `AsyncQueueSubmissionSystem` — BT4 (`Grading.Worker` + `Notification.Worker` chung hàng đợi)
```text
[14:59:10] [W2]           Nhan #1012 (priority=1), cham 2s...
[14:59:12] [W2]           Da cham submission 1012: score=8, student=SV101, priority=1 (tong 1)
[14:59:10] [Notification] Ghi nhat ky: submission 1013 cua SV102 (priority=1)
[14:59:10] [Notification] Ghi nhat ky: submission 1014 cua SV103 (priority=1)
[14:59:10] [Notification] Ghi nhat ky: submission 1015 cua SV104 (priority=1)
```

---

## 4. Phá thử (dự đoán trước khi chạy)

### 4.1. Phá thử `AsyncQueueSubmissionSystem` (EduSubmit)

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
| :--- | :--- | :--- | :--- | :---: |
| **`POST` thiếu `answerText` (PT1)** *(bắt buộc)* | Ở bản gốc chưa kiểm tra đầu vào: trả `202` rồi làm worker lỗi trước khi ACK (`Unacked = 1` kẹt mãi). Sau khi thêm validate BT1 ở API: trả `400`, không vào hàng đợi | Sau khi sửa: `400 Bad Request` (`{"error":"studentId va answerText la bat buoc."}`), queue không tăng; `Grading.Worker` cũng đã thêm kiểm tra `string.IsNullOrWhiteSpace(job.AnswerText)` → `BasicNackAsync(..., requeue: false)` | Bản gốc tin cậy dữ liệu đầu vào nên để lọt payload rỗng vào queue; chặn ở biên API giúp trả lỗi sớm và tránh làm kẹt worker | ![PT1](anh/PT1.png) |
| **Tắt RabbitMQ rồi `POST /api/submissions` (PT2)** | API văng lỗi `500` vì không kết nối được broker | `500 Internal Server Error` (`BrokerUnreachableException: Connection failed, host 127.0.0.1:5672`); `SubmissionStore.Remove` gỡ mã đã cấp | Phụ thuộc thời gian chuyển từ dịch vụ chấm sang RabbitMQ; broker là hạ tầng phải vận hành sẵn sàng | ![PT2](anh/PT2.png) |
| **Tắt `Grading.Worker` giữa lúc chấm, bật worker khác (PT3)** | Tin đang chấm chưa ACK (`Unacked = 1`) sẽ quay về `Ready = 1` và được worker mới nhận với `Redelivered = true` | Trước khi tắt: `Ready=0, Unacked=1`; sau khi tắt: `Ready=1, Unacked=0`; `W2` nhận lại và in `GIAO LAI` rồi chấm xong | `autoAck: false` bảo vệ thông điệp khi worker sập giữa chừng (at-least-once) | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| **Tắt worker, nộp 3 bài, bật lại (PT4)** | 3 bài nằm chờ ở `Ready = 3`; khi bật lại worker sẽ chấm đủ 3 bài và `Ready` về `0` | Khi tắt worker: `Ready = 3, Unacked = 0`; sau khi bật lại `Grading.Worker`: chấm đủ 3 bài, `Ready = 0` | Hàng đợi `durable: true` tách rời thời gian giữa API và Worker | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |
| `POST` với `priority: 9` (ngoài `1..3`) | API từ chối với `400 Bad Request`, không publish vào queue | `400 Bad Request` (`{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`) | Kiểm tra ràng buộc miền giá trị tại `POST /api/submissions` (BT1) | — |
| `POST` JSON hỏng `{ abc` | Minimal API trả `400`, thông điệp không vào RabbitMQ | `400 Bad Request` (`BadHttpRequestException: Failed to read parameter ... as JSON`), queue không đổi | ASP.NET Core từ chối ngay ở bước deserialize HTTP body trước khi chạy handler | — |
| Chạy `Notification.Worker` nghe chung `edusubmit.grading.jobs` | Hai worker chia nhau 4 bài nên `Grading.Worker` bị mất bài phải chấm | `Grading.Worker` chỉ chấm `1012`; `Notification.Worker` lấy `1013`–`1015` chỉ ghi log rồi ACK | Một hàng đợi chia theo competing consumers; muốn cả hai cùng nhận cần `fanout exchange` (BT4) | — |

### 4.2. Phá thử `TaskQueueDemo`

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Gửi 1 tin `Persistent=true` (`ben-vung 1`) + 1 tin `--transient` (`tam-thoi-mem 1`), sau đó `docker restart edusubmit-rabbitmq` | Trước khi restart có `2` tin; sau khi restart chỉ còn `1` tin bền vững (`ben-vung 1`) | Trước: `demo.task.queue Ready=2`; sau restart: `Ready=1`; `TaskProcessor` nhận đúng `ben-vung 1`, tin tạm thời bị mất | Hàng đợi `durable: true` giữ vỏ hàng đợi, nhưng chỉ thông điệp `Persistent = true` được ghi xuống đĩa |
| Gửi `1 tam-thoi` để worker gọi `BasicNackAsync(..., requeue: true)` | Tin được trả lại queue và giao cho worker khác với cờ `Redelivered = true` | `W1` in `loi tam thoi -> nack, requeue=true`; `W2` nhận lại `TASK-0001 (GIAO LAI)` và `ack` thành công | `requeue: true` giữ việc khi gặp lỗi tạm thời; cần điều kiện dừng/đếm retry để tránh lặp vô hạn |
| Gửi `hong` (`{ day-khong-phai-json`) | Worker bắt `JsonException`, gọi `nack requeue=false`, bỏ tin hỏng và không sập tiến trình | `W1` in `Thong diep hong, tu choi (nack, requeue=false): { day-khong-phai-json`; queue về `0/0` | Thông điệp sai định dạng nếu `requeue: true` sẽ gây lặp lỗi vô hạn; từ chối không đưa lại giúp bảo vệ worker |
| Tắt RabbitMQ rồi chạy `MessageSender -- 1` | Ném ngoại lệ `BrokerUnreachableException` ngay khi tạo connection | `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException` (`SocketException 10061`) | Producer không thể gửi thông điệp khi broker cổng `5672` không hoạt động |

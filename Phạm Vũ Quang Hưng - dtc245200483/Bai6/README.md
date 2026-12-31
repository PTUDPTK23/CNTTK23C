# BÁO CÁO THỰC HÀNH BÀI 6: HÀNG ĐỢI THÔNG ĐIỆP & XỬ LÝ BẤT ĐỒNG BỘ VỚI RABBITMQ

Thư mục `Bai6` gồm 2 bài thực hành cài đặt mô hình **Message Queue (Producer – Queue – Consumer/Worker)** sử dụng **RabbitMQ** và thư viện `RabbitMQ.Client` (`7.2.2`) trên .NET 10:
1. **`TaskQueueDemo`** (Bài 1): Gồm `Messaging.Contracts`, `MessageSender`, `TaskProcessor` (chạy song song nhiều worker, `BasicQos` `prefetchCount: 1`, `BasicAckAsync` / `BasicNackAsync`, cấu hình `appsettings.json`, 6 ca phá thử).
2. **`AsyncQueueSubmissionSystem`** (Bài 2 — EduSubmit chấm bài nền + **BT1**): Gồm `EduSubmit.Contracts`, `Submission.Api` (`POST /api/submissions` trả `202 Accepted`, `GET /api/submissions/{submissionId}`, kiểm tra đầu vào + **BT1** `Priority` 1–3), `Grading.Worker` (chấm bài bất đồng bộ + ghi nhận độ ưu tiên), `requests.http` (9 ca kiểm thử) và bảng phá thử.

---

## CẤU TRÚC THƯ MỤC `Bai6`

```text
Bai6/
├─ README.md
├─ anh/                                    (38 ảnh minh chứng các bước, chạy đúng CD1–CD2 & phá thử PT1–PT4)
├─ TaskQueueDemo/
│  ├─ .gitignore
│  ├─ TaskQueueDemo.slnx
│  └─ src/
│     ├─ Messaging.Contracts/
│     │  ├─ Messaging.Contracts.csproj
│     │  └─ TaskMessage.cs
│     ├─ MessageSender/
│     │  ├─ MessageSender.csproj
│     │  └─ Program.cs
│     └─ TaskProcessor/
│        ├─ TaskProcessor.csproj
│        ├─ appsettings.json
│        ├─ Program.cs
│        └─ QueueWorker.cs
└─ AsyncQueueSubmissionSystem/
   ├─ .gitignore
   ├─ AsyncQueueSubmissionSystem.slnx
   ├─ requests.http
   └─ src/
      ├─ EduSubmit.Contracts/
      │  ├─ EduSubmit.Contracts.csproj
      │  └─ Messages.cs
      ├─ Submission.Api/
      │  ├─ Submission.Api.csproj
      │  ├─ appsettings.json
      │  └─ Program.cs
      └─ Grading.Worker/
         ├─ Grading.Worker.csproj
         └─ Program.cs
```

---

## PHẦN I: MINH CHỨNG CÁC BƯỚC THỰC HIỆN (`TaskQueueDemo`)

### Bước 1: Khởi động RabbitMQ Server (Slide 29)
* **Thao tác:** Khởi chạy RabbitMQ (mở cổng AMQP `5672` cho ứng dụng kết nối và cổng Management `15672` cho giao diện quản trị).
* **Minh chứng:**
  ![Bước 1 - Khởi động RabbitMQ Server](anh/buoc1-rabbitmq-khoi-dong.jpg)

---

### Bước 2: Tạo solution `TaskQueueDemo`, 3 project và cài gói `RabbitMQ.Client` (Slide 30)
* **Thao tác:** Tạo solution `TaskQueueDemo.slnx` với 3 project (`Messaging.Contracts`, `MessageSender`, `TaskProcessor`), cài gói `RabbitMQ.Client` phiên bản `7.2.2`, tạo `.gitignore` và chạy `dotnet build TaskQueueDemo.slnx` (`0 Warning(s), 0 Error(s)`).
* **Minh chứng:**
  ![Bước 2 - Cài gói RabbitMQ.Client và build solution](anh/buoc2-tao-solution-cai-goi.jpg)

---

### Bước 3: Định nghĩa hợp đồng bản tin `TaskMessage` (`Messaging.Contracts`, Slide 31)
* **Thao tác:** Tạo `src/Messaging.Contracts/TaskMessage.cs` khai báo `QueueNames.TaskQueue = "demo.task.queue"` và record `TaskMessage(string TaskId, string TaskName, int Priority, DateTimeOffset CreatedAt)`.
* **Minh chứng:**
  ![Bước 3 - Hợp đồng TaskMessage.cs](anh/buoc3-task-message-contract.png)

---

### Bước 4: Cài đặt `MessageSender` (Producer) và gửi công việc vào hàng đợi (Slide 32–35)
* **Thao tác (`src/MessageSender/Program.cs`):**
  1. Tạo kết nối `ConnectionFactory` → `CreateConnectionAsync("MessageSender")` → `CreateChannelAsync()`.
  2. Khai báo hàng đợi `QueueDeclareAsync` với `queue: QueueNames.TaskQueue`, `durable: true`, `exclusive: false`, `autoDelete: false`.
  3. Tuần tự hóa `TaskMessage` sang JSON UTF-8, đặt `BasicProperties` (`ContentType = "application/json"`, `MessageId`, `Persistent = true`) và gửi qua `BasicPublishAsync`.
* **Minh chứng mã nguồn:**
  ![Bước 4a - MessageSender kết nối RabbitMQ](anh/buoc4-message-sender-ket-noi.png)
  ![Bước 4b - MessageSender khai báo hàng đợi bền vững](anh/buoc4-message-sender-khai-bao-queue.jpg)
  ![Bước 4c - MessageSender gửi bản tin Persistent](anh/buoc4-message-sender-gui-tin.jpg)
* **Kiểm tra bước 4 (gửi 5 việc khi chưa có worker → `Ready = 5`):**
  ![Bước 4d - Chạy MessageSender gửi 5 công việc vào demo.task.queue](anh/buoc4-chay-message-sender.jpg)
  ![Kiểm tra bước 4 - Tab Queues trên trang quản trị 15672 hiện Ready = 5](anh/buoc4-rabbitmq-queues-ready5.png)

---

### Bước 5: Worker Service — cấu hình Host & vòng đời kết nối (`TaskProcessor/Program.cs`, Slide 36)
* **Thao tác (`src/TaskProcessor/Program.cs`):** Dùng `Host.CreateApplicationBuilder(args)`, đăng ký `IConnection` dạng `Singleton` (bật `AutomaticRecoveryEnabled = true`, `NetworkRecoveryInterval = 10s`) và `AddHostedService<QueueWorker>()`.
* **Minh chứng:**
  ![Bước 5 - TaskProcessor Program.cs](anh/buoc5-task-processor-program.png)

---

### Bước 6: Consumer trong `BackgroundService` (`QueueWorker.cs`, Slide 37)
* **Thao tác (`src/TaskProcessor/QueueWorker.cs`):** Mở channel, khai báo hàng đợi khớp tham số (`durable: true`), tạo `AsyncEventingBasicConsumer`, đăng ký `ReceivedAsync` và gọi `BasicConsumeAsync` với `autoAck: false`.
* **Minh chứng:**
  ![Bước 6 - QueueWorker khai báo consumer và autoAck false](anh/buoc5-queue-worker-consume.jpg)

---

### Bước 7: Cơ chế `ack / nack` & `BasicQos` (`prefetchCount: 1`, Slide 38–39)
* **Thao tác (`src/TaskProcessor/QueueWorker.cs`):** Đặt `BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)` để mỗi worker chỉ giữ tối đa 1 việc chưa xong; xử lý đủ 3 nhánh:
  1. Đọc JSON hỏng (`JsonException` / `task is null`) → `BasicNackAsync(..., requeue: false)` (từ chối và loại bỏ).
  2. Xử lý thành công → `BasicAckAsync(..., multiple: false)` (xác nhận xong, xóa khỏi hàng đợi).
  3. Lỗi tạm thời (`tam-thoi` ở lần giao đầu) → `BasicNackAsync(..., requeue: true)` (trả lại hàng đợi để worker khác nhận lại với cờ `Redelivered`).
* **Minh chứng:**
  ![Bước 7 - QueueWorker cấu hình BasicQos và BasicAck/BasicNack](anh/buoc5-queue-worker-ack-qos.jpg)

---

### Kiểm tra bước 6–7: Chạy song song 2 Worker (`W1`, `W2`) & thử `tam-thoi`, `hong` (Slide 40)
* **Thao tác:**
  * Mở 2 cửa sổ terminal chạy 2 tiến trình `TaskProcessor` (`W1` mặc định và `W2` qua `--Worker:Name=W2`).
  * Xả hết 5 việc đang chờ trong `demo.task.queue`, sau đó gửi `dotnet run --project src/MessageSender -- 1 tam-thoi` và `dotnet run --project src/MessageSender -- hong`.
* **Minh chứng:**
  ![Kiểm tra bước 6-7a - Chạy song song 2 Worker W1 và W2](anh/buoc6-chay-2-worker.png)
  ![Kiểm tra bước 6-7b - Gửi công việc thử nghiệm tam-thoi và hong](anh/buoc6-gui-tin-tam-thoi-va-hong.jpg)
  ![Kiểm tra bước 6-7c - Log thật 2 Worker W1 và W2 chia 5 việc, giao lại tam-thoi và loại bỏ hong](anh/buoc7-chay-2-worker-ack-nack.png)
* **Kết quả quan sát được:**
  * 5 công việc ban đầu được chia đều không trùng lặp: `W1` xử lý `TASK-0001, TASK-0004, TASK-0005`; `W2` xử lý `TASK-0002, TASK-0003`.
  * Ca `1 tam-thoi`: `W1` gặp lỗi tạm thời → `nack, requeue=true`; ngay sau đó `W2` nhận lại với cờ `(GIAO LAI)` và xử lý xong → `ack`.
  * Ca `hong` (`{ day-khong-phai-json`): `W1` từ chối (`nack, requeue=false`), hàng đợi về `Ready 0, Unacked 0`.

---

### Bước 8: Cấu hình `appsettings.json` (Slide 41)
* **Thao tác (`src/TaskProcessor/appsettings.json`):** Tách cấu hình `RabbitMQ:HostName = "localhost"` và `Worker` (`Name = "W1"`, `DelaySeconds = 2`, `PrefetchCount = 1`) ra khỏi code.
* **Minh chứng:**
  ![Bước 8 - Cấu hình appsettings.json của TaskProcessor](anh/buoc6-appsettings-worker.png)

---

## PHẦN II: BẢNG PHÁ THỬ `TaskQueueDemo` (SLIDE 42 — 6 CA ĐÃ CHẠY THẬT)

Các tình huống thay đổi cấu hình / tắt tiến trình được chạy kiểm chứng thực tế trên máy (các ca sửa code tạm thời chạy trên bản sao tách riêng để giữ nguyên mã nguồn gốc):

| STT | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (đã chạy) | Giải thích |
|:---:|:---|:---|:---|:---|
| **1** | Đặt `autoAck: true`, gửi 3 việc rồi tắt worker khi đang xử lý `TASK-0001` | Các thông điệp đã giao bị mất, không quay lại hàng đợi | Trước khi chạy: `Ready = 3, Unacked = 0`. Sau khi ngắt `TaskProcessor` giữa chừng: `Ready = 0, Unacked = 0` (toàn bộ 3 việc bị mất khi mới làm dở việc 1) | Khi bật `autoAck: true`, RabbitMQ bỏ qua `prefetchCount` và xóa ngay thông điệp lúc giao cho consumer; worker sập là mất việc. |
| **2** | Quên gọi `BasicAckAsync` trong `QueueWorker` | Hàng đợi giữ trạng thái `Unacked` khi worker chạy; tắt worker thì việc quay lại `Ready` | Lúc worker đang chạy: `Ready = 2, Unacked = 1`. Sau khi tắt worker (`Ctrl+C`): quay lại `Ready = 3, Unacked = 0` | Broker chờ xác nhận `BasicAck`; khi kênh đóng mà chưa ack, broker tự đưa thông điệp về lại `Ready`. |
| **3** | Bên nhận gõ sai tên hàng đợi (`"demo.task.queuee"`) | Không báo lỗi, worker chờ mãi và tạo thêm hàng đợi mới | Worker chạy im lặng không báo lỗi; `list_queues` hiện 2 hàng đợi: `demo.task.queuee (0)` và `demo.task.queue (3)` | `QueueDeclareAsync` có tính chất tạo mới nếu chưa tồn tại, nên gõ sai tên sẽ tạo một hàng đợi khác hoàn toàn. |
| **4** | Khai báo lại `demo.task.queue` với `durable: false` | RabbitMQ từ chối do lệch tham số với hàng đợi đang có | `OperationInterruptedException`: `code=406, text='PRECONDITION_FAILED - inequivalent arg 'durable' for queue 'demo.task.queue''` | Một hàng đợi đã tồn tại bắt buộc mọi bên khai báo phải khớp 100% các tham số (`durable`, `exclusive`, `autoDelete`). |
| **5** | Gửi 1 tin `Persistent = true` và 1 tin `Persistent = false`, rồi chạy `docker restart edusubmit-rabbitmq` | Sau khởi động lại broker, tin `Persistent` còn, tin không `Persistent` mất | Trước restart: `Ready = 2`. Sau `docker restart`: `Ready = 1` (chỉ còn `TASK-PERSIST`, `TASK-TRANSIENT` đã mất) | Chỉ thông điệp đặt `Persistent = true` trong hàng đợi `durable: true` mới được ghi xuống đĩa để phục hồi sau khi broker restart. |
| **6** | Tắt RabbitMQ (`docker stop edusubmit-rabbitmq`) rồi chạy `MessageSender` | Bên gửi ném lỗi không kết nối được tới broker | `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` (`SocketException 10061`) | Không có broker lắng nghe ở cổng `5672` thì Producer không thể mở kết nối để gửi việc. |

* **Minh chứng 6 ca phá thử (giao diện Terminal VS Code):**
  ![Phá thử 1 - autoAck true làm mất tin khi tắt worker](anh/phathu-1-autoack-true.png)
  ![Phá thử 2 - Quên gọi BasicAckAsync](anh/phathu-2-quen-ack.png)
  ![Phá thử 3 - Gõ sai tên hàng đợi tạo 2 hàng đợi](anh/phathu-3-sai-ten-queue.png)
  ![Phá thử 4 - Khai báo lại durable false lỗi 406](anh/phathu-4-durable-false-406.png)
  ![Phá thử 5 - docker restart broker](anh/phathu-5-docker-restart.png)
  ![Phá thử 6 - Tắt RabbitMQ rồi chạy MessageSender](anh/phathu-6-tat-rabbitmq.png)

---

## PHẦN III: BÀI 2 — `AsyncQueueSubmissionSystem` (EDUSUBMIT CHẤM BÀI NỀN + BT1)

### Bước 1: Tạo solution & hợp đồng bản tin `EduSubmit.Contracts` (`Messages.cs`)
* **Thao tác:** Tạo solution `AsyncQueueSubmissionSystem.slnx` gồm 3 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`), cài gói `RabbitMQ.Client` (`7.2.2`), tạo `.gitignore`. Trong `src/EduSubmit.Contracts/Messages.cs` định nghĩa `MessagingNames.GradingQueue = "edusubmit.grading.jobs"` và các bản ghi `SubmitAssignmentRequest`, `GradingJobMessage` (đã bổ sung `int Priority = 1` cho **BT1**), `SubmissionAcceptedResponse`, `SubmissionStatusResponse`.
* **Minh chứng:**
  ![Bài 2 Bước 1 - Hợp đồng Messages.cs](anh/bai2-buoc1-contracts-messages.png)

---

### Bước 2: Xây dựng `Submission.Api` (`POST /api/submissions`, `GET /api/submissions/{submissionId}`, Validation + BT1)
* **Thao tác:** Cài đặt `SubmissionStore` (quản lý mã bài từ `1001` với trạng thái ban đầu `"Processing"`), `RabbitMqPublisher` (publish tin bền vững `Persistent = true` vào `edusubmit.grading.jobs`) và các endpoint ở cổng `5000`:
  * `GET /`: thông báo API đang chạy.
  * `POST /api/submissions`: kiểm tra `StudentId` / `AnswerText` không rỗng (`400 Bad Request`), kiểm tra **BT1** `Priority is < 1 or > 3` (`400 Bad Request`), lưu trạng thái `"Processing"`, đẩy vào RabbitMQ và trả về **`202 Accepted`** kèm `statusUrl`.
  * `GET /api/submissions/{submissionId}`: trả về `200 OK` hoặc `404 Not Found`.
* **Minh chứng:**
  ![Bài 2 Bước 2 - Submission.Api Program.cs](anh/bai2-buoc2-submission-api.png)

---

### Bước 3: Kiểm tra `Submission.Api` khi `Grading.Worker` đang TẮT + kiểm thử `requests.http` (`CD1`)
* **Thao tác:** Chạy `Submission.Api` trên cổng `5000`, gọi `GET /` (`200`), gửi 2 bài qua `POST /api/submissions` (bài mặc định `#1001` & **BT1** `priority: 3` `#1002` → `202 Accepted`), gọi `GET /api/submissions/1001` (`200`), và kiểm tra trên giao diện web RabbitMQ Management (`http://localhost:15672/#/queues`). File [requests.http](AsyncQueueSubmissionSystem/requests.http) có **9 ca kiểm thử**, mỗi request kèm dòng `# Mong doi: ...`.
* **Minh chứng chạy đúng `CD1` (API `:5000` + Web RabbitMQ `Ready = 2, Unacked = 0`):**
  ![CD1 - Submission.Api và RabbitMQ Queues Ready=2](anh/CD1.png)
  ![Bài 2 Bước 3 - API trả 202, queue Ready=4 và các ca 400](anh/bai2-buoc3-kiem-tra-api-202-ready4.png)

---

### Bước 4 & Bước 5: Chạy `Grading.Worker` (+ BT1 log `priority` & `CD2`)
* **Thao tác:** Cài đặt [src/Grading.Worker/Program.cs](AsyncQueueSubmissionSystem/src/Grading.Worker/Program.cs) với `BasicQosAsync(prefetchCount: 1)`, `autoAck: false`, xử lý `(GIAO LAI)` khi `ea.Redelivered == true`, giả lập chấm `2s`, in log `[W1] Nhan #... (priority=...)` và `[W1] Da cham submission ...`, rồi `BasicAckAsync`. Chạy worker xử lý hết hàng đợi và kiểm tra lại tab `Queues` trên `http://localhost:15672`.
* **Minh chứng chạy đúng `CD2` (Grading.Worker + TaskQueueDemo + Web RabbitMQ `Ready = 0, Unacked = 0`):**
  ![CD2 - Grading.Worker chấm xong và RabbitMQ Queues về 0](anh/CD2.png)
  ![Bài 2 Bước 4 - Code Grading.Worker](anh/bai2-buoc4-grading-worker-code.png)
  ![Bài 2 Bước 5 - Grading.Worker chấm 4 bài và hàng đợi về 0](anh/bai2-buoc5-worker-cham-4-bai.png)

---

### Bảng Phá thử `AsyncQueueSubmissionSystem` (`PT1` – `PT4` kèm ảnh thực tế)

| STT | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (đã chạy) | Giải thích | Ảnh |
|:---:|:---|:---|:---|:---|:---|
| **PT1** | Gửi `POST` **thiếu `answerText`** (bản mẫu chưa validate vs bản đã sửa) | Nếu API không chặn, bản tin rỗng lọt vào queue khiến worker ném lỗi trước `ack`, kẹt `Unacked = 1` | **Bản chưa validate (`:5099`):** API vẫn trả `202`, Worker lỗi trước `ack`, trên `15672` queue kẹt **`Ready = 0, Unacked = 1`**. **Bản đã sửa (`:5000`):** API chặn trả **`400`** (`"studentId va answerText la bat buoc."`) | Luôn kiểm tra dữ liệu đầu vào ngay ở `Submission.Api` để tránh thông điệp hỏng kẹt vô hạn ở `Unacked`. | ![PT1](anh/PT1.png) |
| **PT2** | **Tắt RabbitMQ** (`docker stop edusubmit-rabbitmq`) rồi gọi `POST /api/submissions` | API không thể kết nối AMQP `5672` để đẩy việc sang hàng đợi | Client nhận **`HTTP 500 Internal Server Error`**; log `Submission.Api` báo `RabbitMQ.Client.Exceptions.BrokerUnreachableException` (`SocketException 10061`) | Vì API phải publish bản tin vào broker trước khi trả `202`, khi RabbitMQ dừng API báo lỗi `500` để client biết việc chưa được xếp hàng. | ![PT2](anh/PT2.png) |
| **PT3** | **Tắt `Grading.Worker` (`W1`) giữa lúc đang chấm** (`delay=18s`), sau đó **bật worker khác (`W2`)** | Khi `W1` đang chấm chưa ack, queue giữ `Unacked = 1`; tắt `W1` thì tin quay về `Ready = 1` và `W2` nhận lại với cờ `(GIAO LAI)` | Lúc `W1` đang chấm `#1003`: web `15672` hiện **`Ready = 0, Unacked = 1`**. Khi ngắt `W1` và bật `W2`: **`W2` in `[W2] Nhan #1003 (priority=1) (GIAO LAI)`** và chấm xong, `15672` về **`Ready = 0, Unacked = 0`** | Do dùng `autoAck: false`, broker chỉ xóa tin sau `BasicAck`; khi kênh `W1` đóng đột ngột, RabbitMQ giao lại ngay cho `W2` với `Redelivered = true`. | ![PT3a](anh/PT3a.png)<br>![PT3b](anh/PT3b.png) |
| **PT4** | **Tắt `Grading.Worker`**, nộp 3 bài (`#1004..#1006`), sau đó **bật lại worker** | RabbitMQ giữ nguyên 3 việc ở trạng thái `Ready = 3`; khi bật worker sẽ rút sạch về `0` | Khi worker tắt: API vẫn trả `202`, web `15672` hiện **`Ready = 3, Unacked = 0`**. Khi bật lại `Grading.Worker`: tự động chấm hết 3 bài `#1004..#1006`, web `15672` về **`Ready = 0, Unacked = 0`** | Hàng đợi `durable: true` + tin `Persistent = true` giúp hệ thống không mất bài khi worker tạm ngừng hoặc nâng cấp. | ![PT4a](anh/PT4a.png)<br>![PT4b](anh/PT4b.png) |

* **Kiểm chứng bổ sung đã chạy trước đó (lỗi JSON & lệch tên hàng đợi):**
  ![Bài 2 Phá thử 1 - Thiếu answerText trước và sau khi sửa](anh/bai2-phathu-1-thieu-answertext.png)
  ![Bài 2 Phá thử 2 - Tắt RabbitMQ API trả 500 BrokerUnreachableException](anh/bai2-phathu-2-tat-rabbitmq-500.png)
  ![Bài 2 Phá thử 3 - Đổi sai tên queue tạo 2 queue tách biệt](anh/bai2-phathu-3-sai-ten-queue.png)
  ![Bài 2 Thí nghiệm 1 - Tắt worker hàng đợi giữ 3 bài, bật lại worker tự chấm](anh/bai2-thinghiem1-tat-worker-ready3.png)

---

## PHẦN IV: GIẢI THÍCH KIẾN TRÚC BẤT ĐỒNG BỘ (SLIDE 65)

1. **Vì sao `POST /api/submissions` trả về `202 Accepted` thay vì `200 OK`?**
   * `200 OK` dùng cho thao tác đã xử lý hoàn tất ngay tại thời điểm phản hồi. Với hệ thống chấm bài tốn thời gian (hoặc cần tách tải), API chỉ tiếp nhận yêu cầu, lưu trạng thái `"Processing"` và đẩy việc vào hàng đợi RabbitMQ rồi phản hồi ngay **`202 Accepted`** kèm `statusUrl` (`/api/submissions/{id}`) để client không phải chờ chặn kết nối HTTP.
2. **Luồng xử lý 5 bước của `AsyncQueueSubmissionSystem`:**
   * **Bước 1:** Client gửi `POST /api/submissions` kèm JSON bài làm (`AssignmentId`, `StudentId`, `AnswerText`, `Priority`).
   * **Bước 2:** `Submission.Api` kiểm tra tính hợp lệ (`StudentId`/`AnswerText` không rỗng, `Priority` thuộc `1..3`) và tạo `submissionId` trong `SubmissionStore` với trạng thái `"Processing"`.
   * **Bước 3:** `Submission.Api` gọi `RabbitMqPublisher.PublishAsync` gửi `GradingJobMessage` (cờ `Persistent = true`) vào hàng đợi `edusubmit.grading.jobs`.
   * **Bước 4:** `Submission.Api` trả ngay `HTTP 202 Accepted` cho Client; thông điệp nằm bền vững ở trạng thái **`Ready`** trong RabbitMQ nếu worker bận hoặc đang tắt.
   * **Bước 5:** `Grading.Worker` nhận tin (chuyển sang **`Unacked`**), chấm điểm giả lập (`2s`), in kết quả kèm `priority` rồi gọi `BasicAckAsync` để RabbitMQ xóa hẳn thông điệp khỏi hàng đợi.
3. **Ý nghĩa 2 cột `Ready` và `Unacked` trong RabbitMQ:**
   * **`Ready`:** Số thông điệp đang nằm chờ trong hàng đợi, chưa có worker nào kéo ra xử lý.
   * **`Unacked`:** Số thông điệp broker đã giao cho một worker nhưng chưa nhận được `BasicAck`; nếu worker sập trước khi ack, RabbitMQ tự trả thông điệp về lại **`Ready`** để worker khác nhận lại.
4. **Phạm vi bài tập mở rộng đã hoàn thiện:** Đã hoàn thiện **BT1 (bắt buộc)** — thêm trường `Priority` (`1..3`), chặn `priority` ngoài khoảng `1..3` trả `400 Bad Request` tại `Submission.Api`, truyền và ghi nhận `priority` tại `Grading.Worker` (chưa thực hiện BT2, BT3, BT4 theo phạm vi bài nộp).

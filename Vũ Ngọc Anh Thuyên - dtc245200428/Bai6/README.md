# Bài 6 – Xử lý bất đồng bộ với hàng đợi RabbitMQ và Worker Service

- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Mã sinh viên:** `dtc245200428`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Công nghệ:** C#, .NET 10, `RabbitMQ.Client 7.2.2`, ASP.NET Core Minimal API, Worker Service, PowerShell (Windows)

---

## 1. Cấu trúc thư mục `Bai6/`

```text
Bai6/
├── NuGet.Config                                     # Chỉ định nguồn nuget.org sạch để restore/build ổn định
├── requests.http                                    # 10 ca kiểm thử HTTP cho VS Code REST Client (kèm ca tắt RabbitMQ)
├── CHUP-ANH.md                                      # Danh sách 14 mốc ảnh & hướng dẫn chụp bổ sung các mốc cần RabbitMQ
├── chup-minh-chung.ps1                              # Script PowerShell chạy lại từng mốc và dừng chờ Win + Shift + S
├── TaskQueueDemo/
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/                     # QueueNames.TaskQueue = "demo.task.queue", TaskMessage
│       ├── MessageSender/                           # Console producer (5, 3 gap 3, 1 tam-thoi, hong)
│       └── TaskProcessor/                           # Worker Service (BackgroundService, DI, IConnection singleton, ACK/NACK, prefetch)
├── AsyncQueueSubmissionSystem/
│   ├── AsyncQueueSubmissionSystem.slnx
│   └── src/
│       ├── EduSubmit.Contracts/                     # MessagingNames.GradingQueue = "edusubmit.grading.jobs", 4 records (+ Priority = 1)
│       ├── Submission.Api/                          # Minimal API :5000, SubmissionStore, RabbitMqPublisher, validation BT1, 202 Accepted
│       └── Grading.Worker/                          # Console consumer, prefetch=1, autoAck=false, điểm 80/40/12, cờ GIAO LAI
├── Experiments/
│   └── Notification.Worker/                         # Dự án thí nghiệm BT4 nghe chung edusubmit.grading.jobs
└── minh-chung/
    ├── 01-build.png                                 # Ảnh thật: restore & build 2 solution + Notification.Worker (0 lỗi)
    ├── 06-bt1-priority9.png                         # Ảnh thật: BT1 priority=9 và priority=0 trả 400 Bad Request
    ├── 07-loi-http.png                              # Ảnh thật: GET / (200), thiếu answerText (400), JSON hỏng (400), studentId rỗng (400), 404
    └── nhat-ky-kiem-thu/                            # Nhật ký gốc có mốc thời gian cho các ca đã chạy độc lập
```

---

## 2. Điều kiện chạy và hiện trạng kiểm thử môi trường

### Điều kiện phần mềm
- **.NET SDK 10** (đã kiểm chứng trên máy: `10.0.202`, `10.0.405`).
- **Gói `RabbitMQ.Client 7.2.2`** (đã restore và build 0 lỗi trên tất cả project).
- **RabbitMQ Broker**: chạy bằng **Docker Desktop** (`rabbitmq:3-management`) hoặc RabbitMQ cài cục bộ có plugin quản trị tại `http://localhost:15672` (`guest` / `guest`).
- **VS Code** kèm extension `REST Client` (`humao.rest-client`) để chạy [`requests.http`](requests.http).

### Hiện trạng kiểm chứng trên máy lúc hoàn thiện bài (17/12/2026)
- **Đã biên dịch & kiểm chứng chạy thật:**
  - `dotnet restore` và `dotnet build` thành công **0 Warning(s), 0 Error(s)** cho `TaskQueueDemo.slnx`, `AsyncQueueSubmissionSystem.slnx` và `Experiments/Notification.Worker/Notification.Worker.csproj`.
  - Chạy thật `Submission.Api` trên `http://localhost:5000` và kiểm thử thành công: `GET /` (`200`), `POST` thiếu `answerText` (`400`), `POST` JSON hỏng `{ abc` (`400`), `POST` `studentId` rỗng (`400`), `POST` `priority=9` và `priority=0` (`400`), `GET /api/submissions/9999` (`404`), và `POST` hợp lệ khi không có broker (`500 BrokerUnreachableException`, không trả `202` và rollback `SubmissionStore`).
  - Chạy thật `MessageSender` (báo lỗi tham số `priority=9` và bắt `BrokerUnreachableException` khi không có broker) và `Grading.Worker` (bắt `BrokerUnreachableException` khi không có broker).
- **Chưa thể chạy trực tiếp do thiếu RabbitMQ trên máy:**
  - Kiểm tra môi trường cho thấy máy **chưa cài Docker Desktop** (`docker` không tồn tại, WSL chưa cài distro) và **chưa cài RabbitMQ cục bộ** (không có dịch vụ/cổng `5672`, `15672`).
  - Các kịch bản cần broker hoạt động (mốc ảnh `02`–`05`, `08`–`14`) được đánh dấu rõ **`Cần chụp thủ công`** / **`Chưa chạy`** và đã có sẵn hướng dẫn [`CHUP-ANH.md`](CHUP-ANH.md) cùng script tương tác [`chup-minh-chung.ps1`](chup-minh-chung.ps1) để chạy lại và chụp đầy đủ ngay khi bật RabbitMQ.

![Restore và build thành công cả hai solution và Notification.Worker với 0 lỗi](minh-chung/01-build.png)
*Hình 1 (`01-build.png`): Kết quả chạy thật `dotnet restore` và `dotnet build` cho `TaskQueueDemo.slnx`, `AsyncQueueSubmissionSystem.slnx` và `Experiments/Notification.Worker` trên .NET 10 (`0 Warning(s), 0 Error(s)`). Xem nhật ký đầy đủ tại [`minh-chung/nhat-ky-kiem-thu/01-build.txt`](minh-chung/nhat-ky-kiem-thu/01-build.txt).*

---

## 3. Hướng dẫn chạy bằng PowerShell

### A. Chạy EduSubmit (`AsyncQueueSubmissionSystem`) trên 3 terminal VS Code

**Terminal 1 – Khởi chạy RabbitMQ (Docker):**
```powershell
docker run -d --name edusubmit-rabbitmq -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
```
Kiểm tra trang quản trị tại `http://localhost:15672` (`guest` / `guest`, tab **Queues**) hoặc xem bằng dòng lệnh:
```powershell
docker exec edusubmit-rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers
```

**Terminal 2 – Khởi chạy `Submission.Api` (cổng `5000`):**
```powershell
Set-Location "d:\phát triển phân tán\CNTTK23C\Vũ Ngọc Anh Thuyên - dtc245200428\Bai6\AsyncQueueSubmissionSystem"
dotnet run --project src/Submission.Api
```

**Terminal 3 – Khởi chạy `Grading.Worker` (không mở cổng HTTP):**
```powershell
Set-Location "d:\phát triển phân tán\CNTTK23C\Vũ Ngọc Anh Thuyên - dtc245200428\Bai6\AsyncQueueSubmissionSystem"
$env:RabbitMq__HostName = "localhost"
$env:WORKER_NAME = "W1"
$env:GRADING_DELAY_SECONDS = "2"
dotnet run --project src/Grading.Worker
```
- Chạy thêm worker W2, W3 (BT2): mở thêm terminal mới, đổi `$env:WORKER_NAME = "W2"` và `"W3"` rồi chạy lại lệnh trên.
- Chạy thử nghiệm BT3: đặt `$env:GRADING_DELAY_SECONDS = "10"` cho W1, gửi 1 bài rồi dừng W1 trước khi ACK.

### B. Chạy `TaskQueueDemo`

Thực thi từ thư mục `Bai6/TaskQueueDemo`:
```powershell
Set-Location "d:\phát triển phân tán\CNTTK23C\Vũ Ngọc Anh Thuyên - dtc245200428\Bai6\TaskQueueDemo"

# 1. Gửi 5 việc mặc định khi CHƯA bật TaskProcessor (để quan sát Ready=5)
dotnet run --project src/MessageSender -- 5

# 2. Mở 2 terminal chạy Worker Service W1 và W2
dotnet run --project src/TaskProcessor
dotnet run --project src/TaskProcessor -- --Worker:Name=W2

# 3. Các lệnh kiểm thử nâng cao (ưu tiên 3 làm trong 1s, lỗi tạm giao lại, JSON hỏng bị loại)
dotnet run --project src/MessageSender -- 3 gap 3
dotnet run --project src/MessageSender -- 1 tam-thoi
dotnet run --project src/MessageSender -- hong
```
Có thể cấu hình `TaskProcessor` qua `src/TaskProcessor/appsettings.json`, biến môi trường (`$env:RabbitMQ__HostName="localhost"`, `$env:Worker__Name="W2"`) hoặc đối số dòng lệnh (`--Worker:Name=W2 --Worker:DelaySeconds=2 --Worker:PrefetchCount=1`). Nhấn `Ctrl+C` để đóng kênh sạch và in tổng số việc xong cùng tổng số lần NACK.

### C. Chạy [`requests.http`](requests.http)
1. Mở [`Bai6/requests.http`](requests.http) trong VS Code (extension `humao.rest-client`).
2. Đảm bảo `Submission.Api` đang chạy tại `http://localhost:5000` (và RabbitMQ đang chạy cho các ca `202`).
3. Bấm **Send Request** lần lượt từ ca 1 đến ca 9:
   - Ca 2 đặt tên `# @name submitDefault` để ca 3 tự động truy vấn đúng `{{submitDefault.response.body.$.submissionId}}`.
   - Ca 10 hướng dẫn tắt container (`docker stop edusubmit-rabbitmq`) để kiểm chứng API trả `500` kèm `BrokerUnreachableException` thay vì `202`.

---

## 4. Kiến trúc và giải thích cơ chế

### Sơ đồ luồng xử lý 5 bước (EduSubmit bất đồng bộ)

```mermaid
sequenceDiagram
    autonumber
    participant Client as Sinh viên (requests.http)
    participant API as Submission.Api (:5000)
    participant MQ as RabbitMQ (edusubmit.grading.jobs)
    participant Worker as Grading.Worker (không mở cổng)

    Client->>API: 1. POST /api/submissions (JSON bài nộp + priority 1..3)
    Note over API: Kiểm tra đầu vào (sai -> 400).<br/>Cấp submissionId, lưu trạng thái Processing.
    API->>MQ: 2. BasicPublishAsync (exchange "", routingKey = tên queue, Persistent=true)
    API-->>Client: 3. 202 Accepted + Location + {submissionId, status:"Processing", statusUrl}
    MQ->>Worker: 4. Deliver thông điệp (BasicConsumeAsync, prefetch=1, autoAck=false)
    Note over Worker: Chấm bài 2s theo độ dài AnswerText (80/40/12).<br/>In "Da cham submission ... score=...".
    Worker->>MQ: 5. BasicAckAsync(deliveryTag, multiple=false) -> Broker xóa thông điệp
```

### Vì sao API trả `202 Accepted` thay vì `200 OK`?
- **Đồng bộ (`200 OK`):** API phải chờ chấm xong (2 giây đến 2 phút) mới phản hồi; kết nối HTTP bị giữ lâu, dễ hết giờ chờ (`timeout`) và tắc nghẽn khi cả lớp nộp bài cùng lúc.
- **Bất đồng bộ (`202 Accepted`):** `Submission.Api` chỉ làm 3 việc nhanh — kiểm tra hợp lệ, cấp `submissionId` và đẩy `GradingJobMessage` vào RabbitMQ — rồi trả ngay `202 Accepted` kèm header `Location` và `statusUrl` sau vài chục mili-giây.
- **Lưu ý quan trọng:** Hàng đợi **không làm việc chấm bài chạy nhanh hơn** (chấm vẫn mất 2 giây), mà **tách rời thời gian (temporal decoupling)** giữa khâu tiếp nhận và khâu chấm nền.

### Vì sao sau khi chấm xong `GET /api/submissions/{id}` vẫn trả `Processing`?
- Theo thiết kế Bài 6 (slide trang 55), luồng dữ liệu là **một chiều** từ `Submission.Api` → RabbitMQ → `Grading.Worker`.
- `SubmissionStore` nằm trong bộ nhớ của `Submission.Api`, còn `Grading.Worker` là tiến trình độc lập không gọi ngược về API và không dùng chung CSDL. Sau khi chấm, worker chỉ in điểm ra màn hình và gửi ACK; đường trả kết quả ngược lại (qua sự kiện `SubmissionGraded` + SignalR) sẽ được hoàn thiện ở Bài 7.

### Ý nghĩa `Ready` / `Unacked` và `ACK` / `NACK`
- **`Ready`:** Số thông điệp đang nằm chờ trong hàng đợi, chưa có consumer nào nhận. Khi chưa bật worker hoặc worker tắt, bài nộp mới sẽ tích lũy tại `Ready` mà không bị mất (nhờ hàng đợi `durable: true` và thông điệp `Persistent = true`).
- **`Unacked`:** Số thông điệp broker đã giao cho worker nhưng **chưa nhận được ACK**. Nếu worker bị tắt/sập trước khi ACK, kết nối TCP đóng và broker lập tức đưa thông điệp từ `Unacked` quay về `Ready` để giao lại (kèm cờ `ea.Redelivered = true`).
- **Ba nhánh xử lý với `autoAck: false`, `multiple: false`:**
  1. **Xử lý thành công:** gọi `BasicAckAsync(ea.DeliveryTag, multiple: false)` sau khi làm xong → broker xóa hẳn thông điệp.
  2. **Lỗi tạm thời (ví dụ `tam-thoi` lần đầu):** gọi `BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true)` (có giới hạn dựa trên `!ea.Redelivered` để tránh vòng lặp vô hạn) → thông điệp quay lại hàng đợi để thử lại.
  3. **Thông điệp hỏng (JSON lỗi cú pháp, null hoặc thiếu trường bắt buộc):** gọi `BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false)` → loại bỏ khỏi hàng đợi để không làm nghẽn worker.
- **`BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)`:** Giới hạn mỗi worker chỉ giữ tối đa 1 việc `Unacked` tại một thời điểm, đảm bảo khi chạy nhiều worker (BT2) việc được chia công bằng theo tốc độ thực thay vì dồn hết cho worker nối trước.

---

## 5. Minh chứng kiểm thử và kết quả BT1–BT4

### Các mốc `TaskQueueDemo` (`02`–`03`)
- **Mốc `02-demo-ready5.png`:** *Cần chụp thủ công* sau khi bật RabbitMQ (chạy `.\chup-minh-chung.ps1` → chọn mốc `02`, chụp tab Queues có `demo.task.queue`, `Ready=5`, `Unacked=0` khi chưa bật `TaskProcessor`).
- **Mốc `03-demo-worker.png`:** *Cần chụp thủ công* sau khi bật RabbitMQ (chạy `.\chup-minh-chung.ps1` → chọn mốc `03`, chụp W1 và W2 chia 5 việc, xử lý `3 gap 3` trong 1s, `1 tam-thoi` NACK `requeue=true` rồi `GIAO LAI` thành công, và `hong` NACK `requeue=false`).

### Các mốc `Submission.Api` cơ bản & lỗi HTTP (`04`, `07`)
- **Mốc `04-api-202.png`:** *Cần chụp thủ công* sau khi bật RabbitMQ (chạy `.\chup-minh-chung.ps1` → chọn mốc `04` hoặc bấm Send Request ca 2 & ca 3 trong [`requests.http`](requests.http), chụp `202 Accepted`, header `Location`, `status: "Processing"`, `statusUrl` và `GET` đúng ID trả `200`).

![Kiểm thử thật các mã trạng thái HTTP 200, 400 và 404 trên Submission.Api](minh-chung/07-loi-http.png)
*Hình 2 (`07-loi-http.png`): Kết quả chạy thật trên `Submission.Api` (`http://localhost:5000`) chứng minh `GET /` trả `200 OK`, thiếu `answerText` trả `400 Bad Request`, JSON hỏng `{ abc` trả `400 Bad Request`, `studentId` rỗng `"   "` trả `400 Bad Request` và `GET /api/submissions/9999` trả `404 Not Found`. Log gốc: [`minh-chung/nhat-ky-kiem-thu/07-loi-http.txt`](minh-chung/nhat-ky-kiem-thu/07-loi-http.txt).*

### BT1 (Bắt buộc) – Trường `Priority` (1–3) và kiểm tra đầu vào
- Đã thêm `int Priority = 1` ở cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts/Messages.cs` để giữ tương thích ngược khi máy khách bỏ qua `priority`.
- `Submission.Api` kiểm tra trước khi cấp mã và trước khi publish: `studentId`/`answerText` rỗng, JSON hỏng, hoặc `priority < 1 || priority > 3` đều trả ngay `400 Bad Request`, **không sinh job**.
- `Grading.Worker` đọc và in `priority` trong log nhận bài và dòng `Da cham submission ... score=... priority=...`, **không thay đổi thời gian chấm** theo priority (vẫn dùng `GRADING_DELAY_SECONDS`, mặc định 2s).
- **Đã kiểm chứng thật:**
  - `POST` với `priority=9` và `priority=0` đều trả `400 Bad Request`: `{"error":"priority chi nhan gia tri tu 1 den 3 (1: thuong, 2: cao, 3: khan)."}`.
  - `POST` hợp lệ bỏ `priority` (mặc định `1`) và `POST` có `priority=3` đều vượt qua bước validation và đi vào `PublishAsync` (khi chưa có broker cả hai cùng trả `500 BrokerUnreachableException`, xác nhận deserialization mặc định `Priority = 1` hoạt động đúng).
- **Mốc `05-bt1-priority3.png`:** *Cần chụp thủ công* sau khi bật RabbitMQ (gửi ca 2 mặc định `priority=1` và ca 5 `priority=3`, chụp `202` cùng dòng log `Da cham submission ... score=8 ... priority=3` ở `Grading.Worker`).

![Kiểm thử thật BT1 priority=9 và priority=0 trả 400 Bad Request](minh-chung/06-bt1-priority9.png)
*Hình 3 (`06-bt1-priority9.png`): Kết quả chạy thật ca `priority=9` (và kiểm tra biên `priority=0`) trên `Submission.Api` trả ngay `400 Bad Request`, không cấp `submissionId` và không gọi `PublishAsync`. Log gốc: [`minh-chung/nhat-ky-kiem-thu/06-bt1-priority9.txt`](minh-chung/nhat-ky-kiem-thu/06-bt1-priority9.txt).*

### Thí nghiệm tách rời thời gian (`08`–`09`)
- **Mốc `08-edusubmit-ready3.png`:** *Cần chụp thủ công* sau khi bật RabbitMQ (dừng toàn bộ `Grading.Worker`, giữ API + broker, gửi 3 bài và chụp tab Queues có `edusubmit.grading.jobs`, `Ready=3`, `Unacked=0`, `Consumers=0`).
- **Mốc `09-cham-het.png`:** *Cần chụp thủ công* sau khi bật lại `Grading.Worker` (chụp đủ 3 dòng `Da cham` đúng 3 ID đã gửi và hàng đợi về `Ready=0`, `Unacked=0`).

### BT2 – Ba `Grading.Worker` (W1, W2, W3) chia nhau 10 bài (`10-bt2-ba-worker.png`)
- **Trạng thái thực thi:** *Chưa chạy do máy chưa có Docker/RabbitMQ cục bộ.* Chạy `.\chup-minh-chung.ps1` → chọn mốc `10` sau khi bật RabbitMQ để script tự kiểm tra đủ `Consumers=3`, gửi nhanh 10 bài và in chính xác danh sách ID mỗi worker xử lý để điền vào bảng bên dưới.

| Worker | Danh sách `submissionId` | Số bài |
|---|---|---|
| W1 | *(Chưa chạy – điền số liệu thật sau khi chạy mốc 10)* | — |
| W2 | *(Chưa chạy – điền số liệu thật sau khi chạy mốc 10)* | — |
| W3 | *(Chưa chạy – điền số liệu thật sau khi chạy mốc 10)* | — |
| **Tổng** | **Đối chiếu đủ 10 ID đã gửi, không thiếu, không trùng** | **—** |

- **Giải thích cơ chế chia việc:** Khi W1, W2, W3 cùng đăng ký lắng nghe `edusubmit.grading.jobs` với `BasicQosAsync(0, 1, false)` (mô hình **Competing Consumers**), RabbitMQ cấp cho mỗi worker đang rảnh tối đa 1 thông điệp chưa ACK. Worker nào chấm xong và gửi ACK sớm hơn sẽ nhận ngay thông điệp kế tiếp. Do thời điểm kết nối và tốc độ luồng thực tế khác nhau nhẹ giữa các tiến trình, phân bố thực tế có thể là `3/3/4`, `3/4/3` hoặc `2/4/4` (không ép cố định 3/3/4), nhưng tổng số bài luôn đúng 10, mỗi bài chỉ giao cho đúng một worker và tổng thời gian chấm giảm gần 3 lần so với chạy 1 worker.

### BT3 – Tắt `W1` giữa lúc đang chấm (`11`, `12`, `13`)
- **Trạng thái thực thi:** *Chưa chạy do máy chưa có Docker/RabbitMQ cục bộ.* Các mốc cần chụp thủ công bằng `.\chup-minh-chung.ps1` (chọn mốc `11`):
  - `11-bt3-truoc.png`: Chỉ chạy W1 với `GRADING_DELAY_SECONDS=10` (có thể tăng thời gian chấm trong script khi diễn lại và ghi rõ thời gian thực dùng), gửi 1 bài và chụp ngay `Ready=0, Unacked=1` trước khi ACK.
  - `12-bt3-sau.png`: Dừng cưỡng bức tiến trình W1 trước khi ACK, chờ broker đóng kết nối và chụp `Ready=1, Unacked=0, Consumers=0`.
  - `13-bt3-giao-lai.png`: Bật W2 (`GRADING_DELAY_SECONDS=2`), chụp cùng `submissionId` in `GIAO LAI`, `Da cham` và gửi ACK.
- **Giải thích `at-least-once` và khả năng xử lý trùng:** Nhờ `autoAck: false` và chỉ gọi `BasicAckAsync` sau khi chấm xong, nếu W1 sập trước khi ACK thì broker sẽ trả thông điệp về `Ready` và giao lại cho W2 với `ea.Redelivered = true` — đảm bảo **không mất bài (ít nhất một lần / at-least-once)**. Tuy nhiên, nếu W1 đã chấm và ghi điểm xong vào CSDL nhưng sập đúng trước khoảnh khắc gói tin ACK tới được RabbitMQ, W2 sẽ nhận lại bài đó và chấm lần thứ hai. Vì vậy hệ thống thật cần thiết kế xử lý **lũy đẳng (idempotent)** theo `submissionId` / `MessageId` (ví dụ kiểm tra đã có điểm chưa hoặc dùng `UPSERT` theo `SubmissionId`).

### BT4 – `Notification.Worker` nghe chung hàng đợi và đề xuất Fanout (`14-bt4-chung-queue.png`)
- Đã tạo và build thành công dự án thí nghiệm riêng [`Experiments/Notification.Worker`](Experiments/Notification.Worker/Program.cs) (0 lỗi) nghe chung hàng đợi `edusubmit.grading.jobs`, in nhật ký và gửi `BasicAckAsync`.
- **Trạng thái chạy thực tế:** *Chưa chạy do máy chưa có Docker/RabbitMQ cục bộ.* Chạy `.\chup-minh-chung.ps1` → chọn mốc `14` để bật đủ 2 consumer (`Grading.Worker` + `Notification.Worker`), gửi 4 bài, chụp `14-bt4-chung-queue.png` và dừng `Notification.Worker` sau thử nghiệm.
- **Vì sao cả hai KHÔNG cùng nhận đủ 4 bài?** Trong RabbitMQ, một hàng đợi đơn lẻ hoạt động theo mô hình **Competing Consumers**: mỗi thông điệp chỉ được phát cho **duy nhất một consumer** rồi bị xóa ngay sau khi consumer đó gửi ACK. Khi `Notification.Worker` nối chung vào `edusubmit.grading.jobs` và ACK ngay lập tức (nhanh hơn `Grading.Worker` vốn chấm mất 2 giây), `Notification.Worker` sẽ lấy mất phần lớn thông điệp; các `submissionId` đó bị xóa khỏi queue, không bao giờ tới tay `Grading.Worker` và bị kẹt trạng thái `Processing` mãi mãi.
- **Đề xuất cách sửa (Fanout Exchange):**
  - Giữ riêng hàng đợi `edusubmit.grading.jobs` cho các bản sao của `Grading.Worker` (cùng làm một loại việc chấm bài).
  - Sau khi chấm xong, `Grading.Worker` phát sự kiện `SubmissionGraded` (chứa `SubmissionId`, `StudentId`, `Score`, `GradedAt`) tới một **fanout exchange** (ví dụ `edusubmit.events.graded`).
  - Fanout exchange sao chép sự kiện tới **các hàng đợi riêng** cho từng dịch vụ độc lập (`edusubmit.notifications`, `edusubmit.audit.logs`, ...), nhờ đó mọi dịch vụ đều nhận đủ 100% sự kiện mà không tranh giành việc của nhau.

```mermaid
flowchart LR
    API["Submission.Api"] -->|"default exchange"| QGrade["Queue: edusubmit.grading.jobs"]
    QGrade -->|"competing consumers"| GW["Grading.Worker (W1, W2, W3)"]
    GW -->|"phat su kien SubmissionGraded"| ExFanout["Fanout Exchange: edusubmit.events.graded"]
    ExFanout --> QNotif["Queue: edusubmit.notifications"]
    ExFanout --> QAudit["Queue: edusubmit.audit.logs"]
    QNotif --> NotifW["Notification.Worker"]
    QAudit --> AuditW["Audit.Worker"]
```

---

## 6. Bảng "Phá thử" (Dự đoán trước khi chạy)

### Bảng 1 – Phá thử `TaskQueueDemo`

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt RabbitMQ rồi chạy `MessageSender -- 5` | Không kết nối được cổng 5672, chương trình báo `BrokerUnreachableException` và thoát lỗi | **Đã chạy thật:** `[LOI] BrokerUnreachableException: Khong the ket noi RabbitMQ tai 'localhost': None of the specified endpoints were reachable` (Exit code 1). Log: [`pha-thu-khong-broker.txt`](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt) | Khi broker không chạy, `CreateConnectionAsync` không thể bắt tay TCP tới `localhost:5672` nên ném `BrokerUnreachableException`. |
| Chạy `MessageSender -- 3 gap 9` (priority ngoài 1–3) | Bị từ chối ngay ở bước kiểm tra tham số, không gửi vào queue | **Đã chạy thật:** `Loi tham so: priority chi nhan gia tri 1..3 (mac dinh 1).` (Exit code 1). Log: [`pha-thu-khong-broker.txt`](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt) | Validate tham số dòng lệnh trước khi mở kết nối giúp chặn dữ liệu sai miền sớm. |
| Đặt tạm `autoAck: true` trong `TaskProcessor`, gửi 3 việc rồi tắt worker khi đang xử lý việc đầu tiên (sau đó khôi phục `autoAck: false`) | Việc đang xử lý dở sẽ bị mất vĩnh viễn, chỉ còn lại 2 việc chưa giao | **Chưa chạy** *(máy chưa có Docker/RabbitMQ cục bộ)* | Với `autoAck: true`, broker xóa thông điệp ngay lúc đẩy sang TCP socket mà không chờ worker xử lý xong. |
| Tạm bỏ gọi `BasicAckAsync` trong `TaskProcessor`, gửi việc rồi tắt worker (sau đó khôi phục `BasicAckAsync`) | Số `Unacked` giữ nguyên không giảm; khi tắt worker thì thông điệp quay về `Ready` | **Chưa chạy** *(máy chưa có Docker/RabbitMQ cục bộ)* | Với `autoAck: false` và `prefetch=1`, worker cầm việc nhưng không ACK nên broker giữ trạng thái `Unacked` và chỉ trả lại `Ready` khi kênh/kết nối đóng. |
| Đổi sai tên queue ở bên nhận (ví dụ `demo.task.queue.sai`) rồi chạy `MessageSender` (sau đó khôi phục `QueueNames.TaskQueue`) | Không báo lỗi nhưng worker đứng chờ mãi; tab Queues xuất hiện 2 hàng đợi khác nhau | **Chưa chạy** *(máy chưa có Docker/RabbitMQ cục bộ)* | `QueueDeclareAsync` có tính idempotent và tự tạo mới nếu tên chưa tồn tại; vì vậy dùng hằng số chung `QueueNames.TaskQueue` trong `Messaging.Contracts` để tránh gõ sai. |
| Khai báo lại cùng một queue thử riêng (đã tạo với `durable: true`) bằng `durable: false` (sau đó xóa queue thử) | Broker từ chối với lỗi AMQP `406 PRECONDITION_FAILED` | **Chưa chạy** *(máy chưa có Docker/RabbitMQ cục bộ)* | RabbitMQ yêu cầu mọi bên khai báo cùng tên queue phải truyền tham số `durable`/`exclusive`/`autoDelete` giống hệt nhau. |

### Bảng 2 – Phá thử `EduSubmit` (`AsyncQueueSubmissionSystem`)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `POST /api/submissions` **thiếu `answerText`** *(ca bắt buộc)* | Trả `400 Bad Request` và không gửi thông điệp vào hàng đợi | **Đã chạy thật (`07-loi-http.png`):** `HTTP/1.1 400 Bad Request` — `{"error":"studentId va answerText la bat buoc, khong duoc de trong."}` | Khác với bản thô chưa kiểm tra (vốn trả `202` rồi làm worker lỗi `NullReferenceException` và kẹt `Unacked`), API đã kiểm tra `string.IsNullOrWhiteSpace(AnswerText)` ở cửa vào theo BT1 nên chặn ngay trước khi cấp ID và publish. |
| `POST /api/submissions` với **JSON hỏng `{ abc`** | Trả `400 Bad Request`, không vào hàng đợi | **Đã chạy thật (`07-loi-http.png`):** `HTTP/1.1 400 Bad Request` — `{"error":"Du lieu JSON khong hop le."}` | Endpoint bắt `JsonException` khi đọc thân request và trả 400 sạch thay vì phát sinh lỗi 500 hoặc đẩy dữ liệu rác vào queue. |
| `POST /api/submissions` với **`priority = 9`** (ngoài 1–3) | Trả `400 Bad Request`, không sinh job | **Đã chạy thật (`06-bt1-priority9.png`):** `HTTP/1.1 400 Bad Request` — `{"error":"priority chi nhan gia tri tu 1 den 3 (1: thuong, 2: cao, 3: khan)."}` | Kiểm tra miền `request.Priority is < 1 or > 3` theo BT1 chặn mọi mức ưu tiên không hợp lệ trước bước `PublishAsync`. |
| **Tắt RabbitMQ** rồi gửi `POST /api/submissions` hợp lệ (bỏ `priority` → mặc định 1) | API không trả `202` mà trả `500` kèm `BrokerUnreachableException` và không lưu trạng thái rác | **Đã chạy thật:** `HTTP/1.1 500 Internal Server Error` (4.231 ms) — `{"error":"Khong the gui viec cham bai toi RabbitMQ.","exception":"BrokerUnreachableException",...}`; `GET /api/submissions/1001` trả `404`. Log: [`pha-thu-khong-broker.txt`](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt) | Khi broker dừng, `PublishAsync` thất bại; khối `catch` rollback `SubmissionStore` và trả `500` để máy khách biết bài chưa được đưa vào hàng đợi. |
| Chạy `Notification.Worker` **nghe chung `edusubmit.grading.jobs`** với `Grading.Worker` rồi gửi 4 bài | Hai consumer chia nhau 4 bài; bài do `Notification.Worker` nhận và ACK sẽ không được chấm | **Chưa chạy** *(máy chưa có Docker/RabbitMQ cục bộ; đã build 0 lỗi `Experiments/Notification.Worker`)* | Một hàng đợi dùng mô hình competing consumers (chia việc), không sao chép cho nhiều dịch vụ khác vai trò; cần tách bằng fanout exchange (BT4). |

---

## 7. Đối chiếu bảng chấm trang 65 (5 tiêu chí / 10 điểm)

| Tiêu chí | Điểm tối đa | Yêu cầu theo trang 65 | Trạng thái hiện tại trong `Bai6/` |
|---|---:|---|---|
| **1. Chạy được** | 4 | Build 0 lỗi; `TaskQueueDemo` gửi/nhận; `POST :5000` trả 202; `Grading.Worker` in `"Da cham"`; BT1 priority + 400 | **Build 0 lỗi & validation 400 đã chạy thật** (`01-build.png`, `06-bt1-priority9.png`, `07-loi-http.png`). Phần gửi/nhận qua RabbitMQ (`202` + `"Da cham"`) đã cài đặt đầy đủ, **cần chạy xác minh và chụp ảnh sau khi bật RabbitMQ**. |
| **2. `requests.http`** | 2 | >= 6 ca: `GET /`, nộp đúng (`202`), hỏi trạng thái, `404`, thiếu `answerText`, JSON hỏng, ghi chú ca tắt RabbitMQ | **Đạt đầy đủ (10 ca)** tại [`Bai6/requests.http`](requests.http), có `@baseUrl`, `# @name submitDefault`, ca BT1 `priority=3` và `priority=9`, `studentId` rỗng và hướng dẫn thử khi tắt RabbitMQ. |
| **3. Giải thích** | 2 | README: vì sao 202; vẽ luồng 5 bước; Ready/Unacked; bảng BT2; trả lời BT4 | **Đầy đủ nội dung giải thích, sơ đồ Mermaid 5 bước & sơ đồ fanout BT4.** Bảng BT2 đã tạo sẵn khung, cần điền số liệu đo thật sau khi chạy 3 worker trên RabbitMQ. |
| **4. Phá thử** | 1 | Bảng >= 4 dòng, 4 cột (bắt buộc ca thiếu `answerText`) | **Đạt đủ 2 bảng** (6 dòng `TaskQueueDemo`, 5 dòng `EduSubmit`), đủ 4 cột, có ca thiếu `answerText` đã chạy thật. Các ca cần RabbitMQ đã ghi trung thực `Chưa chạy` kèm lý do và dự đoán trước. |
| **5. Git & PR** | 1 | >= 8 commit theo bước; không `bin/`, `obj/`; PR `"Bai6 - MSSV - Họ tên"`; chỉ sửa thư mục của mình | **Đạt về mặt Git cục bộ** (11 commit thật theo đúng tiến độ trong `Vũ Ngọc Anh Thuyên - dtc245200428/Bai6/`, không `bin/`/`obj/`, không sửa thư mục khác). Chưa push và chưa mở PR để sinh viên kiểm tra và bổ sung ảnh RabbitMQ trước khi nộp. |

---

## 8. Đề xuất Pull Request (để sinh viên duyệt trước khi push)

- **Tiêu đề PR:** `Bai6 - dtc245200428 - Vũ Ngọc Anh Thuyên`
- **Nội dung mô tả PR đề xuất:**
  ```markdown
  ## Nộp Bài 6 – Xử lý bất đồng bộ với hàng đợi RabbitMQ và Worker Service

  - **Sinh viên:** Vũ Ngọc Anh Thuyên
  - **MSSV:** `dtc245200428`
  - **Thư mục nộp:** `Vũ Ngọc Anh Thuyên - dtc245200428/Bai6/`

  ### Nội dung hoàn thành
  1. `TaskQueueDemo/TaskQueueDemo.slnx` (`Messaging.Contracts`, `MessageSender`, `TaskProcessor` dùng Worker Service, `IConnection` singleton tự phục hồi, `BasicQosAsync`, ACK/NACK 3 nhánh, hỗ trợ `5`, `3 gap 3`, `1 tam-thoi`, `hong`).
  2. `AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx` (`EduSubmit.Contracts`, `Submission.Api` cổng 5000 trả `202 Accepted` + kiểm tra đầu vào BT1, `Grading.Worker` chấm bài 80/40/12, in `priority`, cờ `GIAO LAI`, ACK thủ công).
  3. `Experiments/Notification.Worker`: dự án thí nghiệm BT4 nghe chung `edusubmit.grading.jobs` cùng đề xuất fanout exchange cho sự kiện `SubmissionGraded`.
  4. `requests.http` gồm 10 ca kiểm thử đầy đủ (kèm ghi chú ca tắt RabbitMQ).
  5. `README.md` kèm sơ đồ Mermaid 5 bước, giải thích 202/Processing/Ready/Unacked/ACK/NACK, BT1–BT4, 2 bảng Phá thử và ảnh minh chứng trong `minh-chung/`.
  ```

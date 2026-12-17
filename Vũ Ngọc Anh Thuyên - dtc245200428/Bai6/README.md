# Bài 6 – Xử lý bất đồng bộ với hàng đợi RabbitMQ và Worker Service

- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Mã sinh viên:** `dtc245200428`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Công nghệ:** C#, .NET 10, `RabbitMQ.Client 7.2.2`, ASP.NET Core Minimal API, Worker Service, PowerShell (Windows)

## Chạy bài trong VS Code

Mở thư mục `Bai6`. Bài dùng .NET 10, RabbitMQ.Client 7.2.2 và RabbitMQ Management. Trên máy thực hành, RabbitMQ 3.13.7 và Erlang 26.2.5.16 được giải nén vào `%LOCALAPPDATA%\Bai6-RabbitMQ`. Mở [trang Queues](http://localhost:15672/#/queues) để xem broker. Tài khoản mặc định cho lần chạy cục bộ là `guest`, mật khẩu `guest`.

Nếu cần khởi động lại bản cục bộ, chạy lệnh sau trong Terminal 1 từ thư mục `Bai6` và chờ dòng `Starting broker... completed`.

```powershell
.\bat-rabbitmq-local.ps1
```

Trên máy dùng Docker, Terminal 1 có thể tạo broker bằng lệnh sau. Nếu container đã được tạo và đang dừng, dùng `docker start edusubmit-rabbitmq`.

```powershell
docker run -d --name edusubmit-rabbitmq -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
```

Build từ thư mục `Bai6`. Mỗi lệnh build tự restore các gói cần thiết.

```powershell
dotnet build TaskQueueDemo/TaskQueueDemo.slnx
dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx
dotnet build Experiments/Notification.Worker/Notification.Worker.csproj
```


**Terminal 2 – Khởi chạy `Submission.Api` (cổng `5000`):**
```powershell
Set-Location .\AsyncQueueSubmissionSystem
dotnet run --project src/Submission.Api
```

**Terminal 3 – Khởi chạy `Grading.Worker` (không mở cổng HTTP):**
```powershell
Set-Location .\AsyncQueueSubmissionSystem
$env:RabbitMq__HostName = "localhost"
$env:WORKER_NAME = "W1"
$env:GRADING_DELAY_SECONDS = "2"
dotnet run --project src/Grading.Worker
```
- Chạy thêm worker W2, W3 (BT2): mở thêm terminal mới, đổi `$env:WORKER_NAME = "W2"` và `"W3"` rồi chạy lại lệnh trên.
- Chạy thử nghiệm BT3: đặt `$env:GRADING_DELAY_SECONDS = "10"` cho W1, gửi 1 bài rồi dừng W1 trước khi ACK.

### Chạy `TaskQueueDemo`

Thực thi từ thư mục `Bai6/TaskQueueDemo`:
```powershell
Set-Location .\TaskQueueDemo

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

### Chạy [`requests.http`](requests.http)
1. Mở [`Bai6/requests.http`](requests.http) trong VS Code (extension `humao.rest-client`).
2. Đảm bảo `Submission.Api` đang chạy tại `http://localhost:5000` (và RabbitMQ đang chạy cho các ca `202`).
3. Bấm **Send Request** lần lượt từ ca 1 đến ca 9:
   - Ca 2 đặt tên `# @name submitDefault` để ca 3 tự động truy vấn đúng `{{submitDefault.response.body.$.submissionId}}`.
   - Ca 10 hướng dẫn tắt container (`docker stop edusubmit-rabbitmq`) để kiểm chứng API trả `500` kèm `BrokerUnreachableException` thay vì `202`.

---


## Kiến trúc và giải thích cơ chế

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
- **Bất đồng bộ (`202 Accepted`):** `Submission.Api` chỉ làm 3 việc nhanh — kiểm tra hợp lệ, cấp `submissionId` và đẩy `GradingJobMessage` vào RabbitMQ — rồi trả ngay `202 Accepted` kèm header `Location` và `statusUrl` sau khi lệnh gửi hoàn tất.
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


## Minh chứng thực hành ngày 17/12/2026

Mốc 02, 08, 11 và 12 chụp trực tiếp tab Queues của RabbitMQ. Bảy ảnh mới còn lại chụp nhật ký HTTP và worker mở bằng VS Code. Các liên kết dưới ảnh dẫn đến văn bản của lần chạy tương ứng.

### Build và TaskQueueDemo

![Hai solution và Notification.Worker build thành công.](minh-chung/01-build.png)

*Hình 1. Hai solution và Notification.Worker build thành công.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/01-build.txt)

![Trước khi bật TaskProcessor, demo.task.queue có 5 việc Ready và 0 Unacked.](minh-chung/02-demo-ready5.png)

*Hình 2. Trước khi bật TaskProcessor, demo.task.queue có 5 việc Ready và 0 Unacked.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/02-demo-ready5.txt)

![W1 và W2 chia việc. Ưu tiên 3 mất khoảng 1 giây. Worker giao lại việc lỗi tạm và loại thông điệp JSON hỏng.](minh-chung/03-demo-worker.png)

*Hình 3. W1 và W2 chia việc. Ưu tiên 3 mất khoảng 1 giây. Worker giao lại việc lỗi tạm và loại thông điệp JSON hỏng.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/03-demo-worker.txt)

### EduSubmit và BT1

![POST trả 202 và Location cho bài 1001. GET cùng ID trả 200 với trạng thái Processing.](minh-chung/04-api-202.png)

*Hình 4. POST trả 202 và Location cho bài 1001. GET cùng ID trả 200 với trạng thái Processing.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/04-api-202.txt)

![Bài 1002 mang priority=3 từ API đến worker. Worker chấm 8 điểm rồi ACK.](minh-chung/05-bt1-priority3.png)

*Hình 5. Bài 1002 mang priority=3 từ API đến worker. Worker chấm 8 điểm rồi ACK.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/05-bt1-priority3.txt)

![API từ chối priority=9 và priority=0 với HTTP 400.](minh-chung/06-bt1-priority9.png)

*Hình 6. API từ chối priority=9 và priority=0 với HTTP 400.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/06-bt1-priority9.txt)

![GET / trả 200, ID không tồn tại trả 404, dữ liệu rỗng hoặc JSON hỏng trả 400.](minh-chung/07-loi-http.png)

*Hình 7. GET / trả 200, ID không tồn tại trả 404, dữ liệu rỗng hoặc JSON hỏng trả 400.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/07-loi-http.txt)

Ca 1–9 của [requests.http](requests.http) được chạy lại với broker hoạt động. Ca 10 kiểm tra đường lỗi khi broker dừng. ID được cấp lại từ 1001 khi khởi động lại API vì SubmissionStore nằm trong bộ nhớ. [Kết quả ca 1–9](minh-chung/nhat-ky-kiem-thu/requests-co-broker.txt) · [Kết quả khi broker tắt](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt)

### Tắt worker và xử lý việc tồn

![Khi worker dừng, ba bài 1003–1005 được tiếp nhận. RabbitMQ giữ cả ba ở Ready.](minh-chung/08-edusubmit-ready3.png)

*Hình 8. Khi worker dừng, ba bài 1003–1005 được tiếp nhận. RabbitMQ giữ cả ba ở Ready.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/08-edusubmit-ready3.txt)

![Worker chấm và ACK đủ ba ID. Hàng đợi trở về Ready=0, Unacked=0.](minh-chung/09-cham-het.png)

*Hình 9. Worker chấm và ACK đủ ba ID. Hàng đợi trở về Ready=0, Unacked=0.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/09-cham-het.txt)

### BT2 · Ba worker chấm 10 bài

| Worker | submissionId đã chấm | Số bài |
|---|---|---:|
| W1 | 1007, 1010, 1013 | 3 |
| W2 | 1006, 1009, 1012, 1015 | 4 |
| W3 | 1008, 1011, 1014 | 3 |
| **Tổng** | **10 ID khác nhau** | **10** |

Mỗi worker đặt prefetch=1 và ACK sau khi chấm xong. Khi có việc, broker giao tiếp cho consumer còn khả năng nhận. Thứ tự kết nối và thời gian xử lý có thể làm phân bố thay đổi giữa các lần chạy.

![Ba worker chấm đủ 10 bài từ 1006 đến 1015. Mỗi ID xuất hiện một lần trong các dòng chấm.](minh-chung/10-bt2-ba-worker.png)

*Hình 10. Ba worker chấm đủ 10 bài từ 1006 đến 1015. Mỗi ID xuất hiện một lần trong các dòng chấm.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/10-bt2-ba-worker.txt)

### BT3 · Dừng worker trước ACK

Đặt W1 chấm trong **30 giây** để kịp chụp. Khi W1 đã nhận bài 1016, dừng đúng tiến trình trước ACK. Broker đưa bài về Ready. W2 chấm trong 2 giây và ACK. Cơ chế *at-least-once* cho phép giao lại một bài. Nếu worker đã ghi điểm rồi dừng trước ACK, ứng dụng cần dùng submissionId để tránh ghi điểm hai lần.

![W1 đang giữ bài 1016. Hàng đợi có Ready=0, Unacked=1.](minh-chung/11-bt3-truoc.png)

*Hình 11. W1 đang giữ bài 1016. Hàng đợi có Ready=0, Unacked=1.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/11-bt3-truoc.txt)

![Sau khi W1 dừng trước ACK, cùng hàng đợi có Ready=1, Unacked=0.](minh-chung/12-bt3-sau.png)

*Hình 12. Sau khi W1 dừng trước ACK, cùng hàng đợi có Ready=1, Unacked=0.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/12-bt3-sau.txt)

![W2 nhận lại bài 1016 với cờ GIAO LAI, chấm 8 điểm rồi ACK.](minh-chung/13-bt3-giao-lai.png)

*Hình 13. W2 nhận lại bài 1016 với cờ GIAO LAI, chấm 8 điểm rồi ACK.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/13-bt3-giao-lai.txt)

### BT4 · Hai consumer khác nhiệm vụ cùng nghe một queue

![Grading.Worker chấm 1017 và 1019. Notification.Worker nhận 1018 và 1020.](minh-chung/14-bt4-chung-queue.png)

*Hình 14. Grading.Worker chấm 1017 và 1019. Notification.Worker nhận 1018 và 1020.* [Nhật ký](minh-chung/nhat-ky-kiem-thu/14-bt4-chung-queue.txt)

Hai consumer nhận hai tập ID rời nhau. Notification.Worker ACK xong thì các bài đó rời hàng đợi chấm. Để chấm đủ mọi bài, dành edusubmit.grading.jobs cho Grading.Worker. Sau khi chấm, worker phát sự kiện SubmissionGraded qua fanout exchange đến từng queue riêng dành cho thông báo và nhật ký. [Log của Grading.Worker](minh-chung/nhat-ky-kiem-thu/rabbitmq/bt4-w1.txt) · [Log của Notification.Worker](minh-chung/nhat-ky-kiem-thu/rabbitmq/bt4-notif.txt)

## Bảng "Phá thử" (Dự đoán trước khi chạy)

### Bảng 1 – Phá thử `TaskQueueDemo`

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt RabbitMQ rồi chạy `MessageSender -- 5` | Không kết nối được cổng 5672, chương trình báo `BrokerUnreachableException` và thoát lỗi | **Đã chạy thật:** `[LOI] BrokerUnreachableException: Khong the ket noi RabbitMQ tai 'localhost': None of the specified endpoints were reachable` (Exit code 1). Log: [`pha-thu-khong-broker.txt`](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt) | Khi broker không chạy, `CreateConnectionAsync` không thể bắt tay TCP tới `localhost:5672` nên ném `BrokerUnreachableException`. |
| Chạy `MessageSender -- 3 gap 9` (priority ngoài 1–3) | Bị từ chối ngay ở bước kiểm tra tham số, không gửi vào queue | **Đã chạy thật:** `Loi tham so: priority chi nhan gia tri 1..3 (mac dinh 1).` (Exit code 1). Log: [`pha-thu-khong-broker.txt`](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt) | Validate tham số dòng lệnh trước khi mở kết nối giúp chặn dữ liệu sai miền sớm. |
| Đặt tạm `autoAck: true` trong `TaskProcessor`, gửi 3 việc rồi tắt worker khi đang xử lý việc đầu tiên (sau đó khôi phục `autoAck: false`) | Việc đang xử lý dở sẽ bị mất vĩnh viễn, chỉ còn lại 2 việc chưa giao | Trước khi bật worker có Ready=3. Khi worker đang làm việc đầu tiên, Ready=0 và Unacked=0. Sau khi dừng worker vẫn là 0/0. Broker đã giao cả ba việc trong lần này. | autoAck xác nhận ngay lúc giao. Trong lần chạy này cả 3 việc đã rời queue trước khi worker hoàn tất việc đầu tiên. |
| Tạm bỏ gọi `BasicAckAsync` trong `TaskProcessor`, gửi việc rồi tắt worker (sau đó khôi phục `BasicAckAsync`) | Số `Unacked` giữ nguyên không giảm; khi tắt worker thì thông điệp quay về `Ready` | Giữ nguyên 0 Ready, 1 Unacked sau xử lý. Khi dừng worker chuyển sang 1 Ready, 0 Unacked. | Với `autoAck: false` và `prefetch=1`, worker cầm việc nhưng không ACK nên broker giữ trạng thái `Unacked` và chỉ trả lại `Ready` khi kênh/kết nối đóng. |
| Đổi sai tên queue ở bên nhận (ví dụ `demo.task.queue.sai`) rồi chạy `MessageSender` (sau đó khôi phục `QueueNames.TaskQueue`) | Không báo lỗi nhưng worker đứng chờ mãi; tab Queues xuất hiện 2 hàng đợi khác nhau | Queue gửi có Ready=1, Consumers=0. Queue có hậu tố .wrong có Ready=0, Consumers=1. | `QueueDeclareAsync` có tính idempotent và tự tạo mới nếu tên chưa tồn tại; vì vậy dùng hằng số chung `QueueNames.TaskQueue` trong `Messaging.Contracts` để tránh gõ sai. |
| Khai báo queue thử với durable=false rồi chạy MessageSender dùng durable=true | Broker từ chối với lỗi AMQP `406 PRECONDITION_FAILED` | Broker đóng kênh với mã 406 PRECONDITION_FAILED, báo nhận true trong khi giá trị hiện tại là false. | RabbitMQ yêu cầu mọi bên khai báo cùng tên queue phải truyền tham số `durable`/`exclusive`/`autoDelete` giống hệt nhau. |

### Bảng 2 – Phá thử `EduSubmit` (`AsyncQueueSubmissionSystem`)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| `POST /api/submissions` **thiếu `answerText`** *(ca bắt buộc)* | Trả `400 Bad Request` và không gửi thông điệp vào hàng đợi | **Đã chạy thật (`07-loi-http.png`):** `HTTP/1.1 400 Bad Request` — `{"error":"studentId va answerText la bat buoc, khong duoc de trong."}` | Khác với bản thô chưa kiểm tra (vốn trả `202` rồi làm worker lỗi `NullReferenceException` và kẹt `Unacked`), API đã kiểm tra `string.IsNullOrWhiteSpace(AnswerText)` ở cửa vào theo BT1 nên chặn ngay trước khi cấp ID và publish. |
| `POST /api/submissions` với **JSON hỏng `{ abc`** | Trả `400 Bad Request`, không vào hàng đợi | **Đã chạy thật (`07-loi-http.png`):** `HTTP/1.1 400 Bad Request` — `{"error":"Du lieu JSON khong hop le."}` | Endpoint bắt `JsonException` khi đọc thân request và trả 400 sạch thay vì phát sinh lỗi 500 hoặc đẩy dữ liệu rác vào queue. |
| `POST /api/submissions` với **`priority = 9`** (ngoài 1–3) | Trả `400 Bad Request`, không sinh job | **Đã chạy thật (`06-bt1-priority9.png`):** `HTTP/1.1 400 Bad Request` — `{"error":"priority chi nhan gia tri tu 1 den 3 (1: thuong, 2: cao, 3: khan)."}` | Kiểm tra miền `request.Priority is < 1 or > 3` theo BT1 chặn mọi mức ưu tiên không hợp lệ trước bước `PublishAsync`. |
| **Tắt RabbitMQ** rồi gửi `POST /api/submissions` hợp lệ (bỏ `priority` → mặc định 1) | API không trả `202` mà trả `500` kèm `BrokerUnreachableException` và không lưu trạng thái rác | **Đã chạy thật:** `HTTP/1.1 500 Internal Server Error` (4.231 ms) — `{"error":"Khong the gui viec cham bai toi RabbitMQ.","exception":"BrokerUnreachableException",...}`; `GET /api/submissions/1001` trả `404`. Log: [`pha-thu-khong-broker.txt`](minh-chung/nhat-ky-kiem-thu/pha-thu-khong-broker.txt) | Khi broker dừng, `PublishAsync` thất bại; khối `catch` rollback `SubmissionStore` và trả `500` để máy khách biết bài chưa được đưa vào hàng đợi. |
| Chạy `Notification.Worker` **nghe chung `edusubmit.grading.jobs`** với `Grading.Worker` rồi gửi 4 bài | Hai consumer chia nhau 4 bài; bài do `Notification.Worker` nhận và ACK sẽ không được chấm | Gửi 4 bài. Grading.Worker chấm 1017 và 1019. Notification.Worker ghi nhật ký 1018 và 1020. | Một hàng đợi dùng mô hình competing consumers (chia việc), không sao chép cho nhiều dịch vụ khác vai trò; cần tách bằng fanout exchange (BT4). |

---

Các biến thể TaskQueueDemo dùng queue riêng cho từng phép thử. [Nhật ký bốn ca với broker](minh-chung/nhat-ky-kiem-thu/pha-thu-co-broker.txt)

## Nộp bài

Thư mục nộp là `Vũ Ngọc Anh Thuyên - dtc245200428/Bai6`. Tiêu đề PR theo mẫu của lớp là **Bai6 - dtc245200428 - Vũ Ngọc Anh Thuyên**. [Danh mục 14 ảnh và cách chạy lại](CHUP-ANH.md)

Nội dung PR đề xuất

> Em nộp TaskQueueDemo và hệ thống chấm bài nền EduSubmit của Bài 6. Hai solution và Notification.Worker đã build thành công. README có kết quả BT1–BT4, bảng phá thử, 14 ảnh minh chứng và nhật ký HTTP/worker để đối chiếu từng submissionId.

# Bài 6 – RabbitMQ: Hệ thống nộp bài và chấm bài bất đồng bộ (EduSubmit)

## 1. Giới thiệu

EduSubmit là hệ thống mô phỏng quy trình nộp bài và chấm bài sử dụng RabbitMQ làm Message Broker.

Thay vì xử lý việc chấm bài trực tiếp trong API, hệ thống tiếp nhận bài nộp, đưa công việc vào RabbitMQ Queue và để Worker xử lý bất đồng bộ.

Hệ thống giúp minh họa các cơ chế:
- Producer và Consumer.
- Message Queue và xử lý bất đồng bộ.
- ACK và Requeue.
- Redelivery khi Consumer ngừng xử lý trước khi ACK.
- Nhiều Worker cùng nhận và xử lý công việc từ một Queue.

## 2. Công nghệ sử dụng

- .NET 10.
- C#.
- RabbitMQ.Client 7.2.2.
- RabbitMQ Management.
- Docker Desktop.
- PowerShell.
- Visual Studio Code.

## 3. Cấu trúc dự án

```text
EduSubmit/
├── src/
│   ├── EduSubmit.Contracts/
│   ├── Submission.Api/
│   ├── Grading.Worker/
│   └── Notification.Worker/
├── scripts/
│   └── Submit-Batch.ps1
├── AsyncQueueSubmissionSystem.slnx
├── README.md
└── requests.http
```

### Vai trò các thành phần

| Thành phần | Chức năng |
|---|---|
| Submission.Api | Tiếp nhận yêu cầu nộp bài qua HTTP API |
| EduSubmit.Contracts | Chứa các thành phần dùng chung giữa những project |
| Grading.Worker | Nhận công việc từ Queue và thực hiện chấm bài |
| Notification.Worker | Nhận và xử lý thông báo |
| Submit-Batch.ps1 | Gửi nhiều bài nộp tự động để kiểm thử |

Queue chính:

`edusubmit.grading.jobs`

## 4. Yêu cầu môi trường

- Cài đặt .NET 10 SDK.
- Cài đặt Docker Desktop.
- Sử dụng RabbitMQ.Client 7.2.2.
- Có thể sử dụng PowerShell và Visual Studio Code để chạy, kiểm thử.

## 5. Khởi động RabbitMQ

Khởi động RabbitMQ bằng Docker:

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Nếu container `edusubmit-rabbitmq` đã tồn tại và đang dừng, có thể khởi động lại bằng:

```powershell
docker start edusubmit-rabbitmq
```

Truy cập RabbitMQ Management:

- URL: http://localhost:15672
- Username: `guest`
- Password: `guest`

Cổng sử dụng:
- `5672`: RabbitMQ AMQP.
- `15672`: RabbitMQ Management.

## 6. Cách chạy hệ thống

Mở PowerShell tại thư mục Bai6.

### 6.1. Chạy Submission API

```powershell
dotnet run --project .\EduSubmit\src\Submission.Api
```

API sử dụng địa chỉ:

`http://localhost:5096`

Có thể kiểm tra API bằng:

```powershell
Invoke-RestMethod http://127.0.0.1:5096/
```

### 6.2. Chạy Grading Worker

Mở một cửa sổ Terminal khác:

```powershell
dotnet run --project .\EduSubmit\src\Grading.Worker
```

Có thể chạy nhiều tiến trình Worker để kiểm tra cơ chế phân phối công việc.

### 6.3. Chạy Notification Worker

Mở một cửa sổ Terminal khác:

```powershell
dotnet run --project .\EduSubmit\src\Notification.Worker
```

Giữ các tiến trình Worker hoạt động trong quá trình kiểm thử.

## 7. Kiểm thử API

Các trường hợp kiểm thử được tổ chức trong file `requests.http`.

Một số trường hợp chính:

| Trường hợp | Mục đích |
|---|---|
| GET `/` | Kiểm tra API |
| POST `/api/submissions` | Gửi bài nộp hợp lệ |
| GET trạng thái submission | Kiểm tra trạng thái bài nộp |
| POST thiếu AnswerText | Kiểm tra dữ liệu không hợp lệ |
| POST JSON sai định dạng | Kiểm tra xử lý lỗi |
| POST Priority = 3 | Kiểm tra mức Priority hợp lệ |
| POST Priority = 9 | Kiểm tra mức Priority không hợp lệ |

Kết quả cần quan sát:
- Yêu cầu hợp lệ được API tiếp nhận với HTTP 202 Accepted.
- Yêu cầu không hợp lệ được API từ chối.
- Worker nhận và xử lý các message từ RabbitMQ.

## 8. Kiểm thử BT2 – Gửi nhiều bài nộp và phân phối cho nhiều Worker

### Mục tiêu

Kiểm tra khả năng tiếp nhận nhiều bài nộp và phân phối công việc cho nhiều Consumer cùng sử dụng Queue.

### Thực hiện

Chạy script:

```powershell
.\EduSubmit\scripts\Submit-Batch.ps1 -Count 10 -BaseUrl "http://127.0.0.1:5096"
```

Script gửi 10 bài nộp thông qua API.

### Kết quả thực tế

- Gửi thành công 10 bài nộp.
- Cả 10 yêu cầu đều nhận HTTP 202.
- Các SubmissionId được trả về từ 1 đến 10 trong lần kiểm thử này.
- RabbitMQ ghi nhận 3 Consumers.
- Sau khi xử lý xong, Queue có Ready = 0, Unacked = 0, Total = 0.

Điều này cho thấy các message đã được xử lý hết và không còn message đang chờ hoặc chưa ACK trong Queue tại thời điểm kiểm tra.

## 9. Kiểm thử BT3 – ACK, Unacked, Requeue và Redelivery

### Mục tiêu

Minh họa việc message chưa được ACK sẽ được RabbitMQ xử lý lại khi Consumer ngừng hoạt động.

### Quy trình kiểm thử

1. Worker nhận message từ Queue.
2. Worker dừng trước khi gửi ACK.
3. Quan sát trạng thái message trên RabbitMQ Management.
4. Message được đưa trở lại Queue khi Consumer đóng kết nối mà chưa ACK.
5. Worker khác nhận lại message.
6. Quan sát thông tin Redelivered và kết quả xử lý.

### Kết quả đã quan sát

- Có thời điểm Queue hiển thị Ready = 0 và Unacked = 1.
- Sau khi Worker dừng, message được đưa trở lại Queue: Ready = 1.
- Worker khác nhận lại message.
- Log ghi nhận Redelivered = 1.
- Sau khi xử lý hoàn tất, Queue trở về Ready = 0 và Unacked = 0.

### Ý nghĩa

- ACK: Consumer xác nhận đã xử lý message.
- Unacked: Message đã được giao cho Consumer nhưng chưa được xác nhận.
- Requeue: Đưa message trở lại Queue để Consumer có thể nhận lại.
- Redelivery: Message được giao lại sau lần giao trước đó chưa được xác nhận thành công.

## 10. Kiểm thử BT4 – Nhiều Worker cùng xử lý Queue

### Mục tiêu

Kiểm tra cơ chế nhiều Worker cùng nhận message từ một Queue.

### Thực hiện

- Khởi động Grading.Worker.
- Khởi động Notification.Worker.
- Cho cả hai Worker cùng sử dụng Queue theo cấu hình kiểm thử.
- Gửi 10 message.
- Quan sát log của hai Worker và trạng thái Queue.

### Kết quả đã quan sát

- Grading.Worker nhận và xử lý 5 message.
- Notification.Worker nhận và xử lý 5 message.
- Tổng cộng 10 message được xử lý.
- Ready = 0 và Unacked = 0 sau khi hoàn tất.

Kết quả minh họa cơ chế phân phối message cho nhiều Consumer cùng nhận từ một Queue.

Lưu ý: Đây là kết quả của lần kiểm thử cụ thể, không có nghĩa RabbitMQ luôn chia message theo tỷ lệ 50/50.

## 11. Các khái niệm cần nắm

| Khái niệm | Giải thích |
|---|---|
| Producer | Thành phần tạo và gửi message |
| Consumer | Thành phần nhận và xử lý message |
| Queue | Nơi lưu trữ message chờ xử lý |
| Message Broker | Trung gian tiếp nhận và phân phối message |
| ACK | Xác nhận xử lý message |
| Unacked | Message đã giao nhưng chưa ACK |
| Requeue | Đưa message trở lại Queue |
| Redelivery | Giao lại message |
| Fanout | Exchange phân phối message tới các Queue được liên kết |

## 12. Ảnh minh chứng

Lưu ảnh kiểm thử trong thư mục `evidence/` tại thư mục gốc Bai6.

Các ảnh cần bổ sung:

| Tên ảnh | Nội dung |
|---|---|
| 01-api-202.png | API tiếp nhận bài nộp thành công |
| 02-priority-3.png | Priority 3 hợp lệ |
| 03-priority-9.png | Priority 9 bị từ chối |
| 04-worker-priority.png | Log Worker xử lý Priority |
| 05-bt2-three-workers.png | Ba Worker kết nối Queue |
| 06-bt2-results.png | Log ba Worker xử lý bài nộp |
| 07-bt2-queue-completed.png | Queue hoàn tất BT2 |
| 08-bt3-unacked.png | Message ở trạng thái Unacked |
| 09-bt3-requeued.png | Message được Requeue |
| 10-bt3-redelivery.png | Worker nhận lại message |
| 11-bt4-two-workers.png | Hai Worker cùng xử lý Queue |
| 12-bt4-queue-completed.png | Queue hoàn tất BT4 |
| 13-taskqueuedemo-build.png | Build TaskQueueDemo |
| 14-taskqueuedemo-send-receive.png | Producer gửi và Worker nhận |
| 15-edusubmit-build.png | Build EduSubmit |

Chỉ đưa vào báo cáo những ảnh đã chụp và kiểm tra thực tế.

## 13. Kết luận

Qua bài thực hành, hệ thống EduSubmit minh họa được cách sử dụng RabbitMQ để tiếp nhận và xử lý bài nộp bất đồng bộ.

Các nội dung đã kiểm thử gồm:
- Gửi nhiều message thông qua HTTP API.
- Phân phối message cho nhiều Worker.
- Quan sát trạng thái Ready và Unacked.
- Kiểm tra ACK, Requeue và Redelivery.
- Kiểm tra nhiều Consumer cùng xử lý Queue.

RabbitMQ giúp tách biệt quá trình tiếp nhận yêu cầu và xử lý công việc, hỗ trợ xây dựng hệ thống có khả năng xử lý bất đồng bộ.
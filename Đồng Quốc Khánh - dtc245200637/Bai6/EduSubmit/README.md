# EduSubmit - Hệ thống nộp bài bất đồng bộ

## Mục tiêu

Xây dựng luồng nộp bài HTTP không chờ kết quả chấm:

API nhận bài -> lưu trạng thái Processing -> publish message -> Worker chấm nền -> ACK.

## Cấu trúc

- `src/EduSubmit.Contracts`: request/response/message contract.
- `src/Submission.Api`: Minimal API, SubmissionStore và RabbitMqPublisher.
- `src/Grading.Worker`: Worker chấm bài.
- `src/Notification.Worker`: Worker minh họa cùng queue.
- `requests.http`: bộ kiểm thử REST Client.

## Kiến trúc và luồng

1. `POST /api/submissions` nhận dữ liệu.
2. API tạo SubmissionId bằng `Interlocked` và lưu trạng thái Processing trong `ConcurrentDictionary`.
3. API tạo `GradingJobMessage`, publisher khai báo queue và gửi với persistent=true.
4. API trả HTTP 202 ngay lập tức.
5. Worker nhận message, giả lập delay 2 giây, tính điểm theo độ dài AnswerText rồi ACK.

Worker không cần mở cổng HTTP vì nó là tiến trình nền kết nối AMQP.

## Chạy

### 1. RabbitMQ

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

### 2. API

```powershell
dotnet run --project .\src\Submission.Api --urls http://localhost:5000
```

### 3. Grading Worker

```powershell
dotnet run --project .\src\Grading.Worker
```

Thêm biến môi trường:

```powershell
$env:WORKER_NAME="W1"
$env:GRADING_DELAY_SECONDS="2"
dotnet run --project .\src\Grading.Worker
```

Chạy 3 terminal khác nhau với `W1`, `W2`, `W3`.

### 4. Notification Worker

```powershell
dotnet run --project .\src\Notification.Worker
```

Notification Worker có cùng queue nên là competing consumer, không phải broadcast. Hai loại worker chia nhau message. Với fanout cần tạo exchange fanout, queue riêng cho từng subscriber và binding mỗi queue vào exchange.

## Build

```powershell
dotnet restore AsyncQueueSubmissionSystem.slnx --source https://api.nuget.org/v3/index.json
dotnet build AsyncQueueSubmissionSystem.slnx --no-restore
```

## REST Client

Mở `requests.http` trong VS Code, chạy từng request bằng REST Client. Khi nhận 202, lấy SubmissionId và thay vào request GET.

## Quy tắc điểm

| Độ dài AnswerText | Điểm |
|---|---:|
| >= 80 | 10 |
| >= 40 | 8 |
| >= 12 | 6 |
| < 12 | 3 |

## BT1 - Priority

`Priority` nằm ở cuối `SubmitAssignmentRequest` và `GradingJobMessage`, mặc định 1. API chỉ chấp nhận 1, 2 hoặc 3. Đây là trường dữ liệu nghiệp vụ; chưa cấu hình RabbitMQ Message Priority/x-max-priority.

Đã thực hiện: kiểm tra phạm vi trong API và in Priority trong Worker log.

## BT2 - Ba Worker, mười bài

Chạy ba tiến trình cùng queue `edusubmit.grading.jobs`. RabbitMQ phân phối message theo cơ chế competing consumers; số bài mỗi worker phụ thuộc thời điểm nhận và không nên giả định phân phối cố định.

| Worker | SubmissionId đã xử lý | Số bài |
|---|---|---|
| W1 | 1001, 1002, 1005, 1008, 1011 | 5 |
| W2 | 1004, 1007, 1010 | 3 |
| W3 | 1003, 1006, 1009 | 3 |
| Tổng | 1001-1011 | 10 |

Kết quả thực tế được ghi trong thời điểm ba worker cùng chạy; thứ tự phân phối phụ thuộc RabbitMQ và không phải thứ tự cố định.

## BT3 - Worker dừng trước ACK

Đã thực hiện một phần thí nghiệm với Worker 20 giây. Khi chỉ Worker slow nhận SubmissionId 1013, sau đó dừng Worker trước ACK, RabbitMQ đã giữ message và trả lại queue với `Ready=1`, `Unacked=0`. Khi khởi động lại `W2-RECOVERY`, Worker đã nhận và ACK SubmissionId 1013. Việc quan sát `Unacked=1` đúng lý thuyết có thể thực hiện bằng RabbitMQ Management trong cửa sổ trước khi dừng Worker.

Hướng dẫn đầy đủ:

1. Dùng `GRADING_DELAY_SECONDS=20`.
2. POST một submission.
3. Quan sát RabbitMQ: `Ready=0`, `Unacked=1`.
4. Dừng cưỡng chế tiến trình Worker.
5. RabbitMQ giao lại message; `Ready=1`.
6. Bật Worker khác và xác nhận ACK.

autoAck=false, ACK mới xác nhận đã xử lý. Không ACK làm message không mất mà được giao lại. Đây là at-least-once và có khả năng xử lý trùng, nên hệ thống thực tế cần idempotency.

## BT4 - Notification

`Notification.Worker` cùng khai báo/consume `edusubmit.grading.jobs`. Khi chạy cùng Grading.Worker, hai worker sẽ cạnh tranh message. Đây không phải broadcast.

Đề xuất fanout: publisher gửi vào fanout exchange; tạo queue riêng cho grading và notification, binding cả hai queue; mỗi queue nhận bản sao.

## Phần phá thử

| Thao tác | Dự đoán | Kết quả thực tế | Giải thích |
|---|---|---|---|
| POST thiếu AnswerText | HTTP 400 | Đã chạy, HTTP 400 | Validation API bắt trường bắt buộc |
| POST JSON sai cú pháp | HTTP 400 | Đã kiểm tra request mẫu; HTTP 400 trong curl | ASP.NET Core từ chối JSON sai |
| Tắt RabbitMQ rồi POST | HTTP 503 | Chưa tắt RabbitMQ trong kiểm thử này | Publisher không kết nối được và API không ghi trạng thái giả |
| Priority=9 | HTTP 400 | Đã chạy, HTTP 400 | Priority nằm ngoài phạm vi 1-3 |
| Chạy ba Worker cùng queue | Mỗi message chỉ một worker nhận | Đã chạy 10 bài; W1=5, W2=3, W3=3 | Competing consumers |
| Worker dừng trước ACK | Message được giao lại | Đã chạy; Ready=1 sau dừng, Worker recovery đã ACK 1013 | autoAck=false và at-least-once |

## Ảnh minh chứng cần chụp

- Docker container chạy.
- POST trả HTTP 202.
- Queue xuất hiện trong Management.
- Worker console có SubmissionId, StudentId, Priority và điểm.
- Ready/Unacked về 0.
- Ba worker log và bảng phân phối thực tế.
- Thí nghiệm Worker dừng trước ACK với Unacked=1.

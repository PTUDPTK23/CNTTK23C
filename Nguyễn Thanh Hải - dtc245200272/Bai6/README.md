# Bài 6 — Xử lý bất đồng bộ với hàng đợi và Worker Service

Thực hành gồm hai solution .NET 10 độc lập. Cả hai dùng RabbitMQ.Client 7.2.2, queue bền vững và thông điệp JSON UTF-8. Từ thư mục `Bai6`, kiểm tra build:

```powershell
dotnet build .\TaskQueueDemo\TaskQueueDemo.slnx
dotnet build .\AsyncQueueSubmissionSystem\AsyncQueueSubmissionSystem.slnx
```

## Chuẩn bị RabbitMQ

Ví dụ khởi chạy RabbitMQ có giao diện quản trị bằng Docker:

```powershell
docker run -d --name bai6-rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

RabbitMQ mặc định ở `localhost:5672`; trang quản trị ở `http://localhost:15672` (thông tin đăng nhập mặc định trong môi trường lab: `guest` / `guest`). Nếu đã có broker/container, dùng broker đó thay cho lệnh trên.

## Solution 1 — TaskQueueDemo

`TaskQueueDemo.slnx` có ba project:

- `src/Messaging.Contracts`: tên queue `demo.task.queue` và record `TaskMessage`.
- `src/MessageSender`: tạo kết nối, khai báo queue durable, serialize JSON UTF-8, gửi persistent qua default exchange.
- `src/TaskProcessor`: Generic Host, singleton `IConnection` bật automatic recovery, `QueueWorker : BackgroundService`, QoS/prefetch và ack/nack.

Mở hai terminal. Terminal 1 chạy consumer:

```powershell
dotnet run --project .\TaskQueueDemo\src\TaskProcessor -- --Worker:Name=worker-1 --Worker:DelaySeconds=2 --Worker:PrefetchCount=1
```

Terminal 2 gửi 10 việc tên `Build` với priority 2:

```powershell
dotnet run --project .\TaskQueueDemo\src\MessageSender -- 10 Build 2
```

Tham số lần lượt là số lượng, tên việc, priority (1–3; mặc định priority là 1). Cấu hình có thể đặt trong `TaskProcessor/appsettings.json`, biến môi trường như `RabbitMQ__HostName`, `Worker__Name`, `Worker__DelaySeconds`, `Worker__PrefetchCount`, hoặc đối số dòng lệnh. Priority 3 trở lên dùng delay 1 giây; priority thấp hơn dùng `DelaySeconds`. JSON không hợp lệ bị reject không requeue, lỗi xử lý tạm thời được requeue; thành công ack. Nhấn Ctrl+C để dừng và xem số việc hoàn tất cùng số lần nack.

## Solution 2 — AsyncQueueSubmissionSystem

`AsyncQueueSubmissionSystem.slnx` có `EduSubmit.Contracts`, `Submission.Api` và `Grading.Worker`. API nghe tại `http://localhost:5000`; queue là `edusubmit.grading.jobs`.

Terminal 1 chạy worker:

```powershell
$env:WORKER_NAME = "grader-1"
$env:GRADING_DELAY_SECONDS = "2"
dotnet run --project .\AsyncQueueSubmissionSystem\src\Grading.Worker
```

Terminal 2 chạy API:

```powershell
dotnet run --project .\AsyncQueueSubmissionSystem\src\Submission.Api
```

Worker đọc host từ `RabbitMq_HostName` / `RabbitMQ:HostName` (mặc định `localhost`), tên từ `WORKER_NAME` / `Worker:Name`, và delay từ `GRADING_DELAY_SECONDS` / `Worker:DelaySeconds` (mặc định 2 giây). Có thể nhập các request trong `AsyncQueueSubmissionSystem/requests.http`.

### Vì sao POST trả 202?

`202 Accepted` xác nhận request hợp lệ đã được tiếp nhận vào luồng xử lý bất đồng bộ; việc chấm điểm chưa hoàn tất khi API phản hồi. `200 OK` thường biểu thị thao tác đã hoàn tất, còn `201 Created` biểu thị tài nguyên mới đã được tạo. Ở đây API cung cấp `statusUrl` để client truy vấn tiến độ thay vì giả vờ rằng kết quả chấm đã sẵn sàng.

### Luồng 5 bước

```text
1. Client                 -- POST /api/submissions --> Submission.Api
2. Submission.Api         -- validate + tạo Processing --> SubmissionStore
3. Submission.Api         -- JSON persistent ----------> edusubmit.grading.jobs
4. Grading.Worker         -- nhận, chấm, delay, log ----> điểm 3/6/8/10
5. Grading.Worker         -- BasicAck ------------------> RabbitMQ; client GET statusUrl
```

API demo dùng `SubmissionStore` trong bộ nhớ của tiến trình API. Worker chấm và ack độc lập; bài thực hành chưa thêm cơ chế callback/kho dữ liệu chia sẻ để chuyển trạng thái API từ `Processing` sang `Completed`. Vì vậy status URL xác nhận submission đã được ghi nhận trong tiến trình hiện tại, không phải kết quả chấm bền vững.

### RabbitMQ Ready / Unacked

Đã kiểm tra queue trong lần chạy lab với 10 message persistent, sau đó bật ba consumer có prefetch 1:

| Thời điểm | Consumers | Ready | Unacked | Diễn giải |
|---|---:|---:|---:|---|
| Đã publish 10 việc, chưa chạy worker | 0 | 10 | 0 | Tất cả message đang đợi |
| Ba worker đã xử lý và ack xong | 3 | 0 | 0 | Queue rỗng, không còn message đang xử lý |

Khi cả ba worker đang xử lý đồng thời, prefetch 1 giới hạn tối đa một message chưa ack trên mỗi worker (tối đa 3 Unacked); Ready là lượng còn chờ trong queue. Số đo thay đổi theo thời điểm quan sát.

### Bảng phá thử

| Ca thử | Input | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| Thiếu `answerText` | Body có `assignmentId`, `studentId` nhưng không có đáp án | `400 Bad Request`, không publish | 400 |
| Priority ngoài miền | `priority: 9` | `400 Bad Request`, không publish | 400 |
| JSON hỏng | Body không parse được | `400 Bad Request` | 400 |
| Submission không tồn tại | `GET /api/submissions/999999` | `404 Not Found` | 404 |
| Tắt RabbitMQ rồi POST hợp lệ | Broker không nghe tại hostname cấu hình | `500 Internal Server Error`, không trả 202 giả | Ghi chú test trong `requests.http` |

Các ca HTTP xác thực được bằng `requests.http`; ca tắt broker cần dừng RabbitMQ trước khi chạy riêng để không ảnh hưởng worker khác.

### BT2 — Ba worker chia 10 bài

Trong lần chạy kiểm tra với ba worker đã đăng ký consumer trước khi publish, mỗi worker nhận một phần công việc và tổng cộng 10 bài được ack. Một lần chạy mẫu:

| Worker | Bài đã chấm |
|---|---:|
| grader-1 | 3 |
| grader-2 | 4 |
| grader-3 | 3 |
| **Tổng** | **10** |

Phân phối cụ thể không được đảm bảo cố định: tốc độ xử lý, thời điểm kết nối và prefetch quyết định worker nào nhận message tiếp theo. Đây là competing consumers trên cùng queue; mỗi message được giao cho một worker, không broadcast cho cả ba.

### BT4 — Nghe chung queue và fanout

Nhiều worker nghe cùng một queue là mô hình competing consumers: RabbitMQ phân chia message để tăng khả năng xử lý, một message thường chỉ đến một consumer. Nếu cần mọi nhóm dịch vụ đều nhận bản sao của cùng một sự kiện, có thể đổi kiến trúc ở Bài 7 sang `fanout` exchange và tạo queue riêng cho từng nhóm; mỗi queue bind vào exchange sẽ nhận một bản sao. Không nên dùng fanout cho các worker chỉ cần chia nhau xử lý một tác vụ.

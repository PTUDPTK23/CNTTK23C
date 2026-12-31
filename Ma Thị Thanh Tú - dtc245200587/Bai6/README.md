# Bài 6 – Hàng đợi thông điệp với RabbitMQ và Worker Service

- **Sinh viên:** Ma Thị Thanh Tú (`dtc245200587`)
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán

## 1. Cấu trúc thư mục

```text
Bai6/
├── .gitignore
├── README.md
├── TaskQueueDemo/
│   ├── TaskQueueDemo.sln
│   └── src/
│       ├── Messaging.Contracts/   # Hợp đồng TaskMessage, QueueNames.TaskQueue ("demo.task.queue")
│       ├── MessageSender/         # Producer gửi việc, hỗ trợ độ ưu tiên và thông điệp "hong" / "tam-thoi"
│       └── TaskProcessor/         # Worker Service (BackgroundService) tiêu thụ hàng đợi, QoS, ack/nack
├── EduSubmit/
│   ├── EduSubmit.slnx
│   ├── requests.http              # 9 ca kiểm thử REST API kèm dòng # Mong đợi
│   └── src/
│       ├── EduSubmit.Contracts/   # Hợp đồng SubmitAssignmentRequest, GradingJobMessage, response
│       ├── Submission.Api/        # HTTP API cổng 5000, trả 202 Accepted và đẩy việc vào edusubmit.grading.jobs
│       └── Grading.Worker/        # Worker chấm bài từ hàng đợi edusubmit.grading.jobs, manual ack/nack
└── anh/                           # Ảnh minh chứng chạy thử và phá thử
```

## 2. Cách chạy

### Khởi động RabbitMQ (Docker)

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Trang quản trị: `http://localhost:15672` (`guest` / `guest`).

### Chạy TaskQueueDemo

```powershell
cd TaskQueueDemo
dotnet build TaskQueueDemo.sln

# Cửa sổ 1: chạy Worker
dotnet run --project src/TaskProcessor

# Cửa sổ 2: gửi việc thường, lỗi tạm thời, thông điệp hỏng, việc ưu tiên cao
dotnet run --project src/MessageSender -- 5 "Cham bai"
dotnet run --project src/MessageSender -- 1 tam-thoi
dotnet run --project src/MessageSender -- hong
dotnet run --project src/MessageSender -- 3 gap 3
```

### Chạy EduSubmit

```powershell
cd EduSubmit
dotnet build EduSubmit.slnx

# Cửa sổ 1: chạy API (http://localhost:5000)
dotnet run --project src/Submission.Api

# Cửa sổ 2: chạy Grading.Worker
dotnet run --project src/Grading.Worker

# Cửa sổ 3: gửi yêu cầu nộp bài (hoặc chạy EduSubmit/requests.http)
Invoke-RestMethod -Method Post -Uri "http://localhost:5000/api/submissions" -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV02","answerText":"Cau tra loi dai hon 40 ky tu de test diem 8 nhe"}'
Invoke-RestMethod -Method Get -Uri "http://localhost:5000/api/submissions/1001"
```

## 3. Trả lời 3 câu hỏi giải thích

### Câu 1: Vì sao `Submission.Api` trả `202 Accepted` và đẩy việc vào RabbitMQ thay vì chấm bài trực tiếp trong HTTP request?
- Việc chấm bài có thể tốn thời gian (ví dụ chờ 2 giây hoặc chạy biên dịch/chấm test tự động). Nếu xử lý đồng bộ ngay trong HTTP request, máy khách phải chờ lâu, dễ gặp timeout và làm nghẽn luồng phục vụ khi nhiều sinh viên nộp bài cùng lúc.
- Khi tách thành kiến trúc bất đồng bộ qua RabbitMQ, `Submission.Api` chỉ làm nhiệm vụ tiếp nhận, tạo mã `submissionId`, đẩy `GradingJobMessage` vào hàng đợi bền vững `edusubmit.grading.jobs` và trả ngay `202 Accepted` kèm `statusUrl` (`/api/submissions/{id}`).
- Nhờ có hàng đợi làm bộ đệm (buffer), nếu `Grading.Worker` tạm dừng hoặc đang quá tải, các bài nộp vẫn nằm an toàn trong RabbitMQ (`Ready`) và sẽ được chấm lần lượt ngay khi worker hoạt động trở lại, đồng thời dễ mở rộng bằng cách chạy nhiều worker song song.

### Câu 2: Ý nghĩa của `autoAck: false`, `BasicAck`, `BasicNack(requeue: true/false)`, `BasicQos(prefetchCount: 1)` và `durable: true` / `Persistent = true`?
- **`autoAck: false` + `BasicAck`**: RabbitMQ không xóa thông điệp ngay khi vừa gửi cho worker; thông điệp chuyển sang trạng thái `Unacked` và chỉ bị xóa khỏi hàng đợi sau khi worker xử lý xong và gọi `BasicAckAsync`. Nếu worker chết giữa chừng, thông điệp không bị mất.
- **`BasicNack(..., requeue: true)` vs `BasicNack(..., requeue: false)`**:
  - `requeue: true` dùng cho **lỗi tạm thời** (mất kết nối DB, lỗi mạng thoáng qua, ca `tam-thoi`): trả thông điệp lại hàng đợi để worker thử lại (lần nhận sau có cờ `ea.Redelivered == true`).
  - `requeue: false` dùng cho **lỗi dữ liệu hỏng vĩnh viễn** (`JsonException`, JSON sai định dạng như ca `hong`): loại bỏ thông điệp khỏi vòng lặp thử lại (hoặc đẩy sang dead-letter queue nếu cấu hình), tránh kẹt hàng đợi vô hạn.
- **`BasicQos(prefetchCount: 1)`**: Giới hạn mỗi worker chỉ giữ tối đa 1 thông điệp `Unacked` tại một thời điểm, đảm bảo phân tải công bằng giữa nhiều worker thay vì dồn hết việc vào 1 worker bận.
- **`durable: true` + `Persistent = true`**: Hàng đợi và thông điệp được đánh dấu lưu bền vững xuống đĩa của RabbitMQ, hạn chế mất việc nếu broker khởi động lại.

### Câu 3: Hệ thống ứng xử thế nào khi tắt RabbitMQ so với khi tắt Worker, và làm sao phát hiện thông điệp được giao lại?
- **Khi tắt RabbitMQ (broker không khả dụng):** Producer (`MessageSender` hoặc `Submission.Api`) không kết nối được cổng `5672` nên ném `RabbitMQ.Client.Exceptions.BrokerUnreachableException` (HTTP API trả `500 Internal Server Error`). Các Worker đang chạy sẽ mất kết nối; nhờ cấu hình `AutomaticRecoveryEnabled = true` trong `TaskProcessor`, worker tự động kết nối lại sau khi RabbitMQ bật lại.
- **Khi tắt Worker trong khi RabbitMQ vẫn chạy:** Producer/API vẫn hoạt động bình thường (`202 Accepted`), thông điệp mới được tích lũy trong hàng đợi ở cột `Ready`. Nếu worker bị tắt đột ngột khi đang xử lý dở 1 việc (`Unacked = 1`), RabbitMQ phát hiện đóng kênh/TCP mà chưa nhận `Ack`, lập tức chuyển thông điệp từ `Unacked` về `Ready` và giao cho worker khác với cờ `ea.Redelivered = true` (worker in dấu hiệu `(GIAO LAI)`).

## 4. Ảnh chạy đúng

| Mô tả | Ảnh minh chứng |
|---|---|
| Khởi động RabbitMQ Docker (`rabbitmq:3-management`) | ![RabbitMQ Docker](anh/image1.png) |
| Giao diện quản trị RabbitMQ Management (`http://localhost:15672`) | ![RabbitMQ Overview](anh/image3.png) |
| `TaskQueueDemo` build thành công | ![TaskQueueDemo Build](anh/image9.png) |
| `TaskProcessor` nhận và xử lý 10 công việc từ `demo.task.queue` | ![CD1](anh/CD1.png) |
| Trang Queues trên RabbitMQ hiển thị `demo.task.queue` (`Ready: 10`, `Unacked: 0`) | ![CD2](anh/CD2.png) |
| `EduSubmit` API trả `202 Accepted` cho 4 bài nộp (`1001`–`1004`) và bài test điểm 8 (`SV02`) | ![EduSubmit POST](anh/image23.png) ![EduSubmit SV02](anh/image24.png) |

## 5. Bảng phá thử

| Ca | Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh minh chứng |
|---|---|---|---|---|---|
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` (hoặc gửi thông điệp JSON hỏng `hong` ở `TaskQueueDemo`) | API vẫn trả `202 Accepted` (chưa validate null); với thông điệp JSON hỏng (`hong`), worker ném `JsonException` và `nack(requeue: false)` | `MessageSender -- hong` gửi thành công `"Da gui 1 thong diep hong"`, `QueueWorker` bắt `JsonException` và từ chối (`requeue: false`), không làm kẹt hàng đợi | Lỗi dữ liệu sai định dạng không thể tự hết khi thử lại nên phải `requeue: false`; phía API biên cần kiểm tra hợp lệ trước khi publish | ![PT1-hong](anh/image20.png) |
| **PT2** | Tắt RabbitMQ rồi chạy `MessageSender` / gửi `POST /api/submissions` | Kết nối cổng `5672` bị từ chối, ném `BrokerUnreachableException` (API trả `500`) | Terminal báo `RabbitMQ.Client.Exceptions.BrokerUnreachableException` → `SocketException (10061): No connection could be made because the target machine actively refused it` tại `127.0.0.1:5672` | Broker đang tắt nên không thể mở kênh AMQP để khai báo hàng đợi và publish thông điệp | ![PT2](anh/PT2.png) |
| **PT3** | Gửi việc lỗi tạm thời (`1 tam-thoi`) hoặc tắt worker giữa chừng khi đang xử lý (`autoAck: false`) | Worker trả `nack(requeue: true)` hoặc broker phát hiện mất kết nối trước khi `ack`, chuyển `Unacked` về `Ready` và giao lại với `Redelivered = true` (`GIAO LAI`) | `MessageSender -- 1 tam-thoi` đẩy `TASK-0001 - tam-thoi 1`, `QueueWorker` trả về hàng đợi (`requeue: true`) ở lần đầu rồi xử lý lại thành công ở lần giao lại (`GIAO LAI`) | Cơ chế manual acknowledgment bảo đảm thông điệp không bị mất khi xử lý thất bại tạm thời hoặc worker dừng đột ngột | ![PT3](anh/image20.png) |
| **PT4** | Tắt worker, gửi nhiều việc (`MessageSender` 10 việc / `EduSubmit` 4 bài), sau đó bật lại worker | Khi worker tắt, thông điệp dồn ở cột `Ready`; khi bật lại worker, hàng đợi được xử lý hết và `Ready` trở về `0` | Trước khi bật worker, `demo.task.queue` hiển thị `Ready = 10, Unacked = 0`; sau khi chạy `TaskProcessor`, toàn bộ 10 việc được xử lý xong và tab Queues trở về `Ready = 0, Unacked = 0` | Hàng đợi đóng vai trò bộ đệm lưu giữ công việc khi consumer ngoại tuyến và xả dần khi consumer hoạt động trở lại | ![PT4a](anh/CD2.png) ![PT4b](anh/image21.png) |
| **NC** | Gửi 3 việc ưu tiên cao (`MessageSender -- 3 gap 3`) | Các việc có `Priority >= 3` được `QueueWorker` giảm thời gian xử lý từ `2s` xuống `1s` | `MessageSender` gửi 3 việc `gap 1..3 (uu tien 3)` và `QueueWorker` xử lý nhanh trong `1s`/việc | Kiểm chứng truyền tham số ưu tiên qua hợp đồng `TaskMessage` và cấu hình xử lý linh hoạt trong `QueueWorker` | ![Priority](anh/image22.png) |

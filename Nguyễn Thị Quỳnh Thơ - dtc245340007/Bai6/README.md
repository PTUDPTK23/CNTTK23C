# Bài 6: Xử lý bất đồng bộ với hàng đợi (RabbitMQ) và Worker Service

- **Sinh viên:** Nguyễn Thị Quỳnh Thơ
- **MSSV:** `dtc245340007`

---

## 1. Cấu trúc giải pháp (4 project chính)

1. **`TaskQueueDemo`** (`TaskQueueDemo/TaskQueueDemo.slnx`)
   - `Messaging.Contracts`: Định nghĩa tên hàng đợi `demo.task.queue` và bản ghi `TaskMessage`.
   - `MessageSender`: Producer đẩy tác vụ mẫu vào `demo.task.queue` (hỗ trợ chế độ bình thường, `tam-thoi`, `hong`).
   - `TaskProcessor`: Worker (`BackgroundService`) dùng `BasicQos(prefetchCount=1)`, `BasicAck`, `BasicNack(requeue=true/false)` và đánh dấu `(GIAO LAI)` khi thử lại.
2. **`AsyncQueueSubmissionSystem`** (`AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx`)
   - `EduSubmit.Contracts`: Định nghĩa hàng đợi `edusubmit.grading.jobs` và các DTO `SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse` (đã bổ sung `int Priority = 1` theo yêu cầu **BT1**).
   - `Submission.Api`: Web API nhận bài nộp (`POST /api/submissions`, kiểm tra `Priority` trong `1..3`, sai trả `400`), đẩy thông điệp bền vững (`Persistent = true`) vào RabbitMQ và trả về `202 Accepted`; hỗ trợ `GET /` và `GET /api/submissions/{submissionId}`.
   - `Grading.Worker`: Worker lắng nghe `edusubmit.grading.jobs` với `autoAck: false` và `BasicQos(prefetchCount=1)`, hỗ trợ biến môi trường `WORKER_NAME` và `GRADING_DELAY_SECONDS`, kiểm tra `answerText`, in `priority` và `(GIAO LAI)` nếu thông điệp được giao lại (`ea.Redelivered`), chấm xong mới `BasicAckAsync`.

---

## 2. Sơ đồ luồng 5 bước trong EduSubmit (Bài 6)

```text
[Sinh viên / Máy khách]
    │
    │ (1) POST /api/submissions (JSON bài nộp)
    ▼
[Submission.Api - Producer] ──(2) Trả ngay HTTP 202 Accepted + submissionId + statusUrl
    │
    │ (3) BasicPublishAsync (JSON + Persistent=true) vào default exchange ""
    ▼
[RabbitMQ Broker - Queue: edusubmit.grading.jobs]
    │
    │ (4) deliver (BasicConsumeAsync, autoAck: false, prefetchCount: 1)
    ▼
[Grading.Worker - Consumer]
    │
    └──(5) Chấm điểm xong -> in "Da cham ... priority=..." -> BasicAckAsync (broker xóa thông điệp)
```

---

## 3. Hướng dẫn chạy hệ thống

### Bật RabbitMQ (AMQP cổng `5672`, trang quản trị `http://localhost:15672`)
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

### Chạy `TaskQueueDemo`
```powershell
cd TaskQueueDemo
dotnet build TaskQueueDemo.slnx
dotnet run --project src/TaskProcessor
dotnet run --project src/MessageSender
```

### Chạy `AsyncQueueSubmissionSystem`
```powershell
cd AsyncQueueSubmissionSystem
dotnet build AsyncQueueSubmissionSystem.slnx

# Terminal 1: API (mặc định http://localhost:5277)
dotnet run --project src/Submission.Api

# Terminal 2: Worker chấm bài (có thể đặt WORKER_NAME và GRADING_DELAY_SECONDS)
$env:WORKER_NAME="W1"
dotnet run --project src/Grading.Worker
```

File kiểm thử HTTP gồm 10 ca (đầy đủ `GET /`, `202`, `200`, `404`, `400`, `priority=3`, `priority=9`, thiếu `answerText`, tắt RabbitMQ) nằm tại [requests.http](requests.http).

---

## 4. Ảnh chạy đúng (`CD1`, `CD2`)

| Mã ảnh | Mô tả | Ảnh minh chứng |
|---|---|---|
| **CD1** | Chạy `Grading.Worker` chấm lần lượt 4 submission, thấy rõ đường dẫn chứa MSSV `dtc245340007` và mã commit ngắn `37ba1ef`. | ![CD1](anh/CD1.png) |
| **CD1 (API & Test)** | Khởi chạy `Submission.Api`, gửi 4 POST trả `202 Processing`, kiểm tra `GET /1` (`200`), `/9999` (`404`), JSON lỗi (`400`) và `rabbitmqctl list_queues`. | ![API_Start](anh/API_Start.png) ![API_Test_202](anh/API_Test_202.png) ![API_Test_404_400](anh/API_Test_404_400.png) |
| **CD2** | Trang quản trị RabbitMQ (`http://localhost:15672/#/queues`) tab **Queues and Streams** hiển thị hàng đợi cùng các cột `Ready`, `Unacked`. | ![CD2](anh/CD2.jpg) |

---

## 5. Giải thích chi tiết

### Câu 1: Vì sao `POST /api/submissions` trả về `202 Accepted` chứ không phải `200 OK`?
- Trong kiến trúc xử lý bất đồng bộ qua hàng đợi thông điệp, `Submission.Api` **không tự chấm bài ngay trong luồng HTTP request**, mà chỉ cấp `submissionId`, tạo bản ghi trạng thái `"Processing"`, đóng gói `GradingJobMessage` gửi vào hàng đợi `edusubmit.grading.jobs` của RabbitMQ rồi trả phản hồi sau khoảng vài mili giây.
- Việc chấm bài do `Grading.Worker` thực hiện ở tiến trình nền và mất nhiều giây (hoặc lâu hơn khi hàng đợi dồn bài). Mã `202 Accepted` (kèm header `Location` và `statusUrl`) mang đúng ngữ nghĩa HTTP: **yêu cầu đã được tiếp nhận hợp lệ để xử lý sau, chưa hoàn tất tại thời điểm phản hồi**, giúp giải phóng ngay luồng HTTP, không làm nghẽn API hay timeout phía máy khách. Trong khi đó `200 OK` chỉ dùng khi kết quả xử lý đã có ngay trong phản hồi (như `GET /api/submissions/{id}` hoặc mô hình đồng bộ ở Bài 5).

### Câu 2: Ý nghĩa của trạng thái `Ready` và `Unacked` trên RabbitMQ Management
- **`Ready`**: Số lượng thông điệp đang nằm sẵn trong hàng đợi, chờ được RabbitMQ giao cho một consumer rảnh. Khi producer gửi bài mà chưa có worker chạy (hoặc các worker đã nhận đủ `prefetchCount`), `Ready` tăng lên; khi worker nhận việc, `Ready` giảm.
- **`Unacked` (Unacknowledged)**: Số lượng thông điệp đã được RabbitMQ giao cho worker xử lý nhưng **chưa nhận lại tín hiệu xác nhận hoàn tất (`BasicAck`)**.
  - Khi worker nhận thông điệp với `autoAck: false`, thông điệp chuyển từ `Ready` sang `Unacked`.
  - Khi worker chấm xong và gọi `BasicAckAsync`, broker xóa thông điệp khỏi hàng đợi (`Unacked` giảm về `0`).
  - Nếu worker tắt đột ngột/sập giữa chừng trước khi `ack`, kết nối đóng lại khiến RabbitMQ trả thông điệp từ `Unacked` về lại `Ready` (gắn cờ `Redelivered = true`) để giao cho worker khác (`GIAO LAI`).
  - Nếu worker giữ thông điệp bị lỗi nghiệp vụ (như thiếu `answerText`) mà không `ack` và cũng không đóng kênh, thông điệp kẹt lại ở `Unacked = 1`.

### Câu 3: Nhiều worker cùng đọc một hàng đợi (BT2) và câu hỏi `Notification.Worker` (BT4)

#### a) Nhiều worker cùng đọc một hàng đợi — Bảng phân chia 10 bài cho 3 worker (BT2)
Khi chạy 3 tiến trình `Grading.Worker` (`W1`, `W2`, `W3`) cùng lắng nghe hàng đợi `edusubmit.grading.jobs` (kết hợp `BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)`):
- RabbitMQ áp dụng mô hình **Competing Consumers (các bên tiêu thụ cạnh tranh)**: mỗi thông điệp trong hàng đợi chỉ được giao cho **duy nhất 1 worker**, hoàn toàn không bị chấm trùng.
- Nhờ `prefetchCount: 1`, mỗi worker chỉ giữ tối đa 1 bài chưa `ack` tại một thời điểm; worker nào xong trước sẽ nhận bài tiếp theo, giúp **mở rộng độc lập (scale out)** mà không cần sửa code của `Submission.Api`.

*(Bảng ghi nhận khi chạy thử 3 worker `W1`, `W2`, `W3` với 10 bài nộp)*:

| Worker | Vai trò | Số bài xử lý / Ghi chú |
|---|---|---|
| `W1` | `Grading.Worker` (`$env:WORKER_NAME="W1"`) | Chia đều theo tốc độ thật (không trùng bài với W2, W3) |
| `W2` | `Grading.Worker` (`$env:WORKER_NAME="W2"`) | Chia đều theo tốc độ thật (không trùng bài với W1, W3) |
| `W3` | `Grading.Worker` (`$env:WORKER_NAME="W3"`) | Chia đều theo tốc độ thật (không trùng bài với W1, W2) |
| **Tổng** | **3 worker cùng queue `edusubmit.grading.jobs`** | **10 bài được chấm đủ, mỗi bài đúng 1 worker** |

#### b) Trả lời BT4: Khi `Notification.Worker` nghe CÙNG hàng đợi `edusubmit.grading.jobs`
- **Cả hai có cùng nhận được mọi bài không?** **Không.** Vì cùng consume một hàng đợi `edusubmit.grading.jobs`, RabbitMQ xem `Grading.Worker` và `Notification.Worker` là hai *competing consumers* cạnh tranh nhau lấy thông điệp. Mỗi thông điệp chỉ đi về **một bên**: những bài rơi vào `Notification.Worker` sẽ bị lấy mất khỏi hàng đợi, không bao giờ được `Grading.Worker` chấm và trạng thái trên API kẹt `"Processing"` mãi mãi.
- **Đề xuất cách sửa (mô hình Fanout / tách hàng đợi):**
  - Không để dịch vụ thông báo dùng chung hàng đợi chấm bài `edusubmit.grading.jobs`.
  - Sau khi `Grading.Worker` chấm xong, worker phát sự kiện `SubmissionGraded` (chứa `submissionId`, `studentId`, `score`) lên một **Fanout Exchange** (ví dụ `edusubmit.grading.events`).
  - Mỗi dịch vụ quan tâm đến kết quả chấm sẽ gắn **một hàng đợi riêng** vào fanout exchange đó: `Notification.Worker` đọc từ `queue thông báo`, dịch vụ nhật ký đọc từ `queue nhật ký`. Khi đó mọi bên đều nhận đủ bản sao của sự kiện mà không tranh việc của nhau.

---

## 6. Bảng Phá thử (4 ca)

| Ca | Thao tác phá thử | Dự đoán trước khi chạy | Kết quả quan sát thực tế | Ảnh minh chứng |
|---|---|---|---|---|
| **PT1** | Gửi `POST /api/submissions` thiếu trường `answerText` (Ca 8 trong `requests.http`) khi `Submission.Api` và `Grading.Worker` đang chạy. | `Submission.Api` vẫn trả về `202 Accepted`; `Grading.Worker` báo lỗi do thiếu `answerText` và không `ack`, làm `Unacked = 1`. | API trả `202 Accepted`; `Grading.Worker` kiểm tra `string.IsNullOrWhiteSpace(job.AnswerText)` và không `ack` để giữ `Unacked = 1`. | *(Chưa chụp ảnh riêng PT1)* |
| **PT2** | Tắt dịch vụ RabbitMQ, sau đó gửi `POST /api/submissions` hợp lệ (Ca 9 trong `requests.http`). | `Submission.Api` không kết nối được tới broker nên ném ngoại lệ `BrokerUnreachableException` và trả về HTTP `500`. | Khi RabbitMQ tắt (cổng `5672` đóng), request `POST /api/submissions` trả về HTTP `500 Internal Server Error` do `BrokerUnreachableException`. | *(Chưa chụp ảnh riêng PT2)* |
| **PT3** | Bật `Grading.Worker` `W1`, gửi 1 bài nộp hợp lệ; ngay khi `W1` đang chấm, nhấn `Ctrl+C` tắt `W1`, kiểm tra RabbitMQ rồi bật `Grading.Worker` `W2`. | Khi `W1` tắt đột ngột lúc đang chấm, thông điệp chuyển từ `Unacked = 1` về `Ready = 1`; khi bật `W2`, thông điệp được giao lại kèm nhãn `(GIAO LAI)` và `Ready` về `0`. | `Grading.Worker` sử dụng `autoAck: false`, `BasicQos(prefetchCount: 1)` và in `(GIAO LAI)` theo `ea.Redelivered` khi worker sau nhận lại việc; hàng đợi về `0`. | ![Queue_Empty](anh/Queue_Empty.png) |
| **PT4** | Tắt toàn bộ `Grading.Worker`, gửi liên tiếp nhiều request `POST /api/submissions` hợp lệ, kiểm tra hàng đợi, sau đó bật lại `Grading.Worker`. | Khi worker tắt, các bài nộp nằm chờ bền vững trong queue (`Ready > 0`); khi bật lại `Grading.Worker`, worker lần lượt chấm hết và `Ready` giảm về `0`. | Đã gửi 10 bài (`submissionId` `5..14` trả `Processing`), sau đó bật `W1` chấm lần lượt cả 10 bài (`score=10`, `priority=1`). | ![API_10](anh/API_10_Submissions.png) ![Worker_10](anh/Worker_10_Submissions.png) |

---

## 7. Minh chứng quá trình thực hành trước đó

1. Khởi động RabbitMQ Server (5 plugins, cổng `5672`): ![01](images/01-rabbitmq-startup.jpg)
2. Giao diện RabbitMQ Management (`Overview`): ![02](images/02-rabbitmq-management-overview.jpg)
3. Cài `RabbitMQ.Client` `7.2.2`, build `TaskQueueDemo.slnx` và commit Git: ![03](images/03-taskqueuedemo-setup-git.jpg)
4. Định nghĩa `TaskMessage.cs` và build solution: ![04](images/04-taskmessage-contract-build.jpg)
5. Hàng đợi `demo.task.queue` trên RabbitMQ Management (`Ready: 5`): ![05](images/05-rabbitmq-demo-task-queue.jpg)
6. Chạy `MessageSender` gửi 5 tác vụ `TASK-0001`..`TASK-0005`: ![06](images/06-messagesender-send-5-tasks.jpg)
7. Gửi thông điệp mô phỏng lỗi (`tam-thoi`, `hong`): ![07](images/07-messagesender-error-cases.jpg)
8. Kiểm thử API `Submission.Api` (`404`, `400`, `Processing`): ![08](images/08-submission-api-test.jpg)
9. Chạy `Grading.Worker` lắng nghe `edusubmit.grading.jobs` và chấm 4 submission: ![09](images/09-grading-worker-output.jpg)

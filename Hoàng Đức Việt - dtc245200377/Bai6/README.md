# Bài 6: Xử lý bất đồng bộ với Hàng đợi (RabbitMQ) và Worker Service

- **Sinh viên:** Hoàng Đức Việt
- **MSSV:** DTC245200377
- **Nhánh Git:** `bai6-dtc245200377`
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục

- `TaskQueueDemo/`: Solution `TaskQueueDemo.slnx` gồm 3 project (`Messaging.Contracts`, `MessageSender`, `TaskProcessor`).
- `AsyncQueueSubmissionSystem/`: Solution `AsyncQueueSubmissionSystem.slnx` gồm 4 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Worker`).
- `requests.http`: Tập hợp 8 ca kiểm thử HTTP cho `Submission.Api`.
- `screenshots/`: 24 ảnh minh chứng tách riêng cho từng bước thực hành và phá thử.

---

## 2. Cơ chế xử lý bất đồng bộ trong EduSubmit

### 2.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- `200 OK` có nghĩa là yêu cầu đã được xử lý **xong hoàn toàn** và kết quả cuối cùng đã có sẵn ngay tại thời điểm trả response.
- Trong kiến trúc bất đồng bộ, `Submission.Api` chỉ kiểm tra hợp lệ đầu vào, lưu trạng thái ban đầu (`Processing`), đẩy thông điệp `GradingJobMessage` vào RabbitMQ rồi phản hồi ngay cho client. Việc chấm điểm thực sự diễn ra sau đó tại `Grading.Worker`.
- Do đó, mã **`202 Accepted`** (kèm header `Location` và `statusUrl`) phản ánh đúng ngữ nghĩa HTTP: *yêu cầu đã được tiếp nhận vào hàng đợi và đang được xử lý ở nền*.

### 2.2. Sơ đồ luồng 5 bước
```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant API as Submission.Api (:5000)
    participant RMQ as RabbitMQ (edusubmit.grading.jobs)
    participant W as Grading.Worker

    C->>API: POST /api/submissions (JSON)
    API->>API: Validate & luu SubmissionStore (Processing)
    API->>RMQ: BasicPublishAsync (Persistent=true)
    API-->>C: 202 Accepted + Location & statusUrl
    RMQ->>W: Deliver GradingJobMessage (Prefetch=1, autoAck=false)
    W->>W: Cham diem theo AnswerText (delay 2s)
    W-->>RMQ: BasicAckAsync (xac nhan da xu ly xong)
```

### 2.3. Ý nghĩa trạng thái `Ready` và `Unacked` trên RabbitMQ
- **`Ready`**: Số lượng thông điệp đang nằm sẵn trong hàng đợi, chờ được giao cho một consumer rảnh.
- **`Unacked` (Unacknowledged)**: Số lượng thông điệp đã được broker giao cho consumer xử lý nhưng consumer **chưa gửi xác nhận** (`BasicAckAsync` / `BasicNackAsync`). Nếu consumer bị tắt đột ngột trước khi ACK, RabbitMQ tự động chuyển các thông điệp `Unacked` này về `Ready` và giao lại cho consumer khác kèm cờ `Redelivered = true`.

---

## 3. Phần A: Minh chứng `TaskQueueDemo` (Ảnh 01–08)

1. **Khởi động RabbitMQ Docker & đăng nhập giao diện quản trị (`http://localhost:15672`):**
   ![01_rabbitmq_docker_up](screenshots/01_rabbitmq_docker_up.png)

2. **Build `TaskQueueDemo.slnx` (0 Error):**
   ![02_taskqueue_build](screenshots/02_taskqueue_build.png)

3. **Chạy `MessageSender` gửi 5 việc vào `demo.task.queue` khi chưa bật worker:**
   ![03_taskqueue_sender_log](screenshots/03_taskqueue_sender_log.png)

4. **Kiểm tra tab `Queues` trên `15672` (`Ready = 5, Unacked = 0`):**
   ![04_taskqueue_queue_ready5](screenshots/04_taskqueue_queue_ready5.png)

5. **Bật 2 `TaskProcessor` (`W1`, `W2`) chia nhau xử lý 5 việc:**
   ![05_taskqueue_2workers](screenshots/05_taskqueue_2workers.png)

6. **Gửi việc `tam-thoi` -> `BasicNackAsync(..., requeue: true)` và nhận lại (`Redelivered=True`):**
   ![06_taskqueue_nack_requeue_true](screenshots/06_taskqueue_nack_requeue_true.png)

7. **Gửi thông điệp JSON hỏng -> `BasicNackAsync(..., requeue: false)` (loại bỏ khỏi queue):**
   ![07_taskqueue_nack_requeue_false](screenshots/07_taskqueue_nack_requeue_false.png)

8. **Override cấu hình `TaskProcessor` bằng tham số dòng lệnh (`--Worker:Name=W2 --Worker:DelaySeconds=1 --Worker:PrefetchCount=2`):**
   ![08_taskqueue_config_override](screenshots/08_taskqueue_config_override.png)

---

## 4. Phần B: Minh chứng `AsyncQueueSubmissionSystem` (EduSubmit + BT1–BT4, Ảnh 09–19)

9. **Build `AsyncQueueSubmissionSystem.slnx` (0 Error):**
   ![09_edusubmit_build](screenshots/09_edusubmit_build.png)

10. **Gửi `POST /api/submissions` trả `202 Accepted` kèm `Location` và `statusUrl` (chưa bật worker):**
    ![10_edusubmit_post_202](screenshots/10_edusubmit_post_202.png)

11. **Tab `Queues` trên `15672` hiện `edusubmit.grading.jobs` với `Ready = 4, Unacked = 0`:**
    ![11_edusubmit_queue_ready4](screenshots/11_edusubmit_queue_ready4.png)

12. **Tra cứu `GET /api/submissions/1001` (`200 OK`, `Processing`) và `GET /api/submissions/9999` (`404 Not Found`):**
    ![12_edusubmit_get_status_200_404](screenshots/12_edusubmit_get_status_200_404.png)

13. **Bật `Grading.Worker` chấm lần lượt 4 bài (`1001`–`1004`):**
    ![13_edusubmit_worker_grading](screenshots/13_edusubmit_worker_grading.png)

14. **BT1 – Gửi `POST` với `priority = 3` (`202 Accepted`) và worker in `priority=3`:**
    ![14_bt1_priority_3_ok](screenshots/14_bt1_priority_3_ok.png)

15. **BT1 – Gửi `POST` với `priority = 9` và thiếu `answerText` đều trả `400 Bad Request`:**
    ![15_bt1_priority_9_missing_400](screenshots/15_bt1_priority_9_missing_400.png)

16. **BT2 – 3 `Grading.Worker` cùng chạy, chấm xong 10 bài (`1006`–`1015`) không trùng lặp:**
    ![16_bt2_3workers_10jobs](screenshots/16_bt2_3workers_10jobs.png)

    ### Bảng phân bổ BT2 (10 bài nộp: `1006`–`1015`)
    | Worker | Các `submissionId` đã chấm | Số lượng |
    |---|---|---|
    | `W1` | `1006`, `1009`, `1012`, `1015` | 4 bài |
    | `W2` | `1007`, `1011`, `1014` | 3 bài |
    | `W3` | `1008`, `1010`, `1013` | 3 bài |

    - **Giải thích cơ chế Competing Consumers:** Khi nhiều `Grading.Worker` cùng đăng ký tiêu thụ trên một hàng đợi `edusubmit.grading.jobs` với `PrefetchCount = 1`, RabbitMQ phân phối từng thông điệp theo cơ chế round-robin có kiểm soát tải (mỗi worker chỉ giữ tối đa 1 việc chưa ACK tại một thời điểm). Mỗi thông điệp chỉ được giao cho **duy nhất 1 worker**, giúp tăng thông lượng xử lý song song mà không bao giờ chấm trùng bài.

17. **BT3 – Kill worker giữa chừng trước khi `BasicAckAsync`: thông điệp từ `Unacked = 1` quay về `Ready = 1`:**
    ![17_bt3_worker_killed_ready](screenshots/17_bt3_worker_killed_ready.png)

18. **BT3 – Bật worker `W2` nhận lại bài `1016` kèm cờ `[GIAO LAI]` (`Redelivered == true`):**
    ![18_bt3_worker_redelivered](screenshots/18_bt3_worker_redelivered.png)

19. **BT4 – `Notification.Worker` nghe chung hàng đợi `edusubmit.grading.jobs` và lấy mất bài của `Grading.Worker`:**
    ![19_bt4_notification_competing](screenshots/19_bt4_notification_competing.png)

    - **Trả lời BT4:** Khi `Notification.Worker` nghe chung hàng đợi `edusubmit.grading.jobs`, RabbitMQ áp dụng cơ chế *competing consumers* nên **chia mất bài** giữa `Grading.Worker` và `Notification.Worker` (trong lần chạy thực tế với 4 bài `1017`–`1020`, `Grading.Worker` chỉ nhận được `1017`, còn `Notification.Worker` lấy mất `1018`, `1019`, `1020` -> 3 bài không được chấm điểm).
    - **Cách sửa:** Sử dụng **Fanout Exchange** (ví dụ `edusubmit.submissions.fanout`). `Submission.Api` publish sự kiện lên exchange này, còn `Grading.Worker` và `Notification.Worker` mỗi dịch vụ khai báo **một hàng đợi riêng** (`edusubmit.grading.jobs` và `edusubmit.notifications`) cùng bind vào exchange đó. Khi đó, cả hai dịch vụ đều nhận được bản sao của mọi thông điệp mà không tranh chấp lẫn nhau.

---

## 5. Phần C: Bảng Phá thử & Minh chứng (Ảnh 20–24)

| Thao tác | Dự đoán | Kết quả thật | Giải thích | Minh chứng |
|---|---|---|---|---|
| **20.** `POST /api/submissions` thiếu `answerText` *(test sau khi đã thêm validation BT1)* | Trả `400 Bad Request` kèm thông báo lỗi trường `answerText` | `HTTP/1.1 400 Bad Request` — `{"message":"Du lieu nop bai khong hop le.","errors":["answerText khong duoc de trong."]}` | Endpoint kiểm tra `string.IsNullOrWhiteSpace(request.AnswerText)` trước khi tạo job nên chặn ngay từ API, không đẩy rác vào queue. | ![20_phathu_missing_answertext](screenshots/20_phathu_missing_answertext.png) |
| **21.** `POST /api/submissions` với JSON hỏng `{ abc` | Trả `400 Bad Request`, queue không nhận thông điệp | `HTTP/1.1 400 Bad Request` (`Content-Length: 0`), không có thông điệp mới nào vào queue | Model binder (`System.Text.Json`) của ASP.NET Core ném `BadHttpRequestException` khi parse JSON thất bại trước khi vào handler. | ![21_phathu_invalid_json](screenshots/21_phathu_invalid_json.png) |
| **22.** Tắt RabbitMQ (`docker stop rabbitmq-bai6`) rồi `POST /api/submissions` | Trả `500 Internal Server Error` do không kết nối được broker | `HTTP/1.1 500 Internal Server Error`; log API: `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable ... SocketException (10061)` | `RabbitMqPublisher` không thể mở kết nối TCP tới `127.0.0.1:5672` nên ném `BrokerUnreachableException`, bản ghi tạm trong `SubmissionStore` cũng được rollback. | ![22_phathu_rabbitmq_down](screenshots/22_phathu_rabbitmq_down.png) |
| **23.** Khai báo lại queue `edusubmit.grading.jobs` với `durable: false` trong `Grading.Worker` | RabbitMQ từ chối vì sai thuộc tính queue đã tồn tại | `OperationInterruptedException: AMQP close-reason, initiated by Peer, code=406, text='PRECONDITION_FAILED - inequivalent arg 'durable' for queue 'edusubmit.grading.jobs' in vhost '/': received 'false' but current is 'true''` | Hàng đợi đã được khai báo trước với `durable: true`; RabbitMQ yêu cầu mọi producer/consumer khai báo lại phải khớp chính xác toàn bộ tham số. | ![23_phathu_durable_false](screenshots/23_phathu_durable_false.png) |
| **24.** `Grading.Worker` gõ sai tên queue (`edusubmit.grading.jobs.sai`) | Worker chờ mãi không nhận được bài, trên `15672` xuất hiện 2 queue | Trên `15672` hiện cả `edusubmit.grading.jobs` (`Ready = 1`) và `edusubmit.grading.jobs.sai` (`Ready = 0`); worker đứng chờ mãi | `QueueDeclareAsync` tự tạo một queue mới hoàn toàn khác tên với queue mà `Submission.Api` đang publish tới. | ![24_phathu_wrong_queue_name](screenshots/24_phathu_wrong_queue_name.png) |

*(Ghi chú: Sau khi hoàn tất 5 ca phá thử, đã khôi phục lại `durable: true`, đúng tên queue `MessagingNames.GradingQueue`, và bật lại container `rabbitmq-bai6` trước khi build kiểm tra lần cuối.)*

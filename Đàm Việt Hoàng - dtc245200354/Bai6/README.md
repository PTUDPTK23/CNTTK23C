# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service

## 1. Trả lời 3 câu hỏi đầu giờ
1. **Chấm một bài mất 2 giây. Cách Bài 5 (gọi và chờ) và cách hôm nay (bỏ vào hàng đợi): máy khách nhận phản hồi sau bao nhiêu mili giây?**
   * **Cách Bài 5 (đồng bộ gRPC)**: Máy khách phải chờ trọn thời gian chấm, nhận `200 OK` sau khoảng `2.018 ms`.
   * **Cách Bài 6 (hàng đợi bất đồng bộ)**: `Submission.Api` chỉ cấp `submissionId`, đẩy việc vào RabbitMQ và trả `202 Accepted` ngay sau khoảng `10 ms`. Thời gian chấm vẫn là 2 giây, nhưng được chuyển sang `Grading.Worker` chạy nền.
2. **Dịch vụ chấm bài tắt 10 phút đúng lúc 300 sinh viên nộp bài trước hạn. Bài nộp đi đâu, có mất không?**
   * **Không mất**. `Submission.Api` vẫn nhận bài, trả `202 Accepted` và đẩy thông điệp vào hàng đợi `edusubmit.grading.jobs` (`durable: true`, `Persistent = true`). Toàn bộ 300 bài nằm chờ an toàn trong RabbitMQ; khi `Grading.Worker` bật lại sẽ tự động lấy ra chấm tiếp.
3. **Chạy 3 tiến trình chấm bài cùng lúc và gửi 10 bài. Mỗi bài được chấm mấy lần, ai chấm bài nào?**
   * Mỗi bài chỉ được chấm **đúng 1 lần** bởi **1 worker** theo cơ chế **Competing Consumers** (ví dụ chia đều 3 / 3 / 4 bài nhờ `prefetchCount: 1`). Nếu một worker sập giữa chừng trước khi `BasicAckAsync`, thông điệp tự động quay lại hàng đợi (`Ready`) để worker khác nhận và chấm lại (`Redelivered = true`).

---

## 2. Kết quả chạy thực hành

### Phần 1: `TaskQueueDemo` (7 ảnh)
* **Bước 1**: Bật RabbitMQ (`docker run ... rabbitmq:3-management`), kiểm tra container và hàng đợi:
  ![Bước 1 RabbitMQ](./images/p2-b1-rabbitmq.png)
* **Bước 2**: Tạo và build solution `TaskQueueDemo.slnx` (0 lỗi):
  ![Bước 2 Build](./images/p2-b2-build.png)
* **Bước 3**: Hợp đồng dùng chung `Messaging.Contracts/TaskMessage.cs`:
  ![Bước 3 Contracts](./images/p2-b3-contracts.png)
* **Bước 4**: `MessageSender` gửi 5 việc khi chưa có worker (`Ready = 5`) và kiểm tra trên RabbitMQ Management (`http://localhost:15672`):
  ![Bước 4 MessageSender](./images/p2-b4-sender.png)
  ![RabbitMQ Queues Ready](./images/rabbitmq-queues-ready.png)
* **Bước 5–6**: Chạy 2 Worker Service `W1`, `W2` (`autoAck: false`, `prefetchCount: 1`) chia nhau 5 việc:
  ![Bước 5-6 Worker](./images/p2-b5-6-worker.png)
* **Bước 7**: Thử `tam-thoi` (`nack, requeue=true` → giao lại) và `hong` (`nack, requeue=false` → loại bỏ), hàng đợi về 0:
  ![Bước 7 Ack Nack](./images/p2-b7-ack-nack.png)

### Phần 2: EduSubmit chấm nền (`AsyncQueueSubmissionSystem` — 7 ảnh)
* **Bước 1**: Tạo và build solution `AsyncQueueSubmissionSystem.slnx` (0 lỗi):
  ![Phần 3 Bước 1 Build](./images/p3-b1-contracts.png)
* **Bước 2–3**: `Submission.Api` (`http://localhost:5000`) nhận `POST /api/submissions`, đẩy `GradingJobMessage` vào `edusubmit.grading.jobs` và trả `202 Accepted` kèm `statusUrl`:
  ![Phần 3 Bước 2-3 API](./images/p3-b2-3-api.png)
* **Bước 4–5**: `Grading.Worker` nhận thông điệp, chấm nền và gọi `BasicAckAsync` sau khi chấm xong:
  ![Phần 3 Bước 4-5 Worker](./images/p3-b4-5-worker.png)
* **BT1 (Bắt buộc — Priority 1..3 & Validation 400)**:
  ![Phần 3 BT1 Priority](./images/p3-bt1-priority.png)
* **BT2 (3 `Grading.Worker` `W1`, `W2`, `W3` chia nhau 10 bài)**:
  ![Phần 3 BT2 3 Workers](./images/p3-bt2-3workers.png)
* **BT3 (Tắt `W1` trước khi ACK → `W2` nhận `GIAO LAI`)**:
  ![Phần 3 BT3 Requeue](./images/p3-bt3-requeue.png)
* **BT4 (`Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs` → chia việc)**:
  ![Phần 3 BT4 Notification](./images/p3-bt4-notification.png)

---

## 3. Bài tập cuối chương (BT1–BT4)
* **BT1 (Bắt buộc)**: Đã thêm `int Priority = 1` ở cuối `SubmitAssignmentRequest` và `GradingJobMessage` (`EduSubmit.Contracts/Messages.cs`). `Submission.Api` kiểm tra `priority` trong khoảng `1..3` (sai trả `400 Bad Request`), kiểm tra `studentId` và `answerText` không rỗng (`400 Bad Request`); `Grading.Worker` in `priority=...` khi chấm.
* **BT2 (3 `Grading.Worker` cùng lúc, gửi 10 bài)**: Các worker cùng lắng nghe `edusubmit.grading.jobs` tạo thành **Competing Consumers**; với `prefetchCount: 1`, 10 bài được chia đều cho 3 worker, không bài nào bị chấm trùng.
* **BT3 (Tắt worker trước khi ACK)**: Khi `W1` đang giữ bài chưa ACK (`Ready = 0, Unacked = 1`), tắt `W1` thì RabbitMQ trả thông điệp về `Ready = 1, Unacked = 0`; bật `W2` sẽ nhận lại với cờ `Redelivered = true` (`GIAO LAI`) và chấm xong mới ACK (`Ready = 0, Unacked = 0`).
* **BT4 (`Notification.Worker` nghe cùng hàng đợi)**: Hai bên **không** cùng nhận một thông điệp mà **chia nhau** thông điệp (Competing Consumers), làm `Notification.Worker` lấy mất bài của `Grading.Worker`. **Cách sửa**: dùng **Fanout Exchange** (Bài 7) để `Grading.Worker` phát sự kiện `SubmissionGraded`, mỗi dịch vụ tạo hàng đợi riêng bind vào exchange đó.

---

## 4. Bảng kết quả Phá thử

| STT | Tình huống thí nghiệm | Dự đoán | Kết quả chạy thật | Giải thích |
| :--- | :--- | :--- | :--- | :--- |
| 1 | `POST` thiếu `answerText` | API từ chối `400 Bad Request` (nếu không validate ở API thì worker lỗi) | `400 Bad Request` (`{"error":"studentId va answerText la bat buoc."}`), không vào hàng đợi | `Submission.Api` kiểm tra đầu vào ngay tại cửa vào trước khi publish lên RabbitMQ. |
| 2 | `POST` JSON hỏng `{ abc` | API từ chối `400 Bad Request` | `400 Bad Request`, không vào hàng đợi | Minimal API từ chối khi đọc và deserialize JSON body. |
| 3 | Tắt RabbitMQ rồi `POST /api/submissions` | API lỗi `500` vì không nối được broker | `500 Internal Server Error` (`BrokerUnreachableException`) | Phụ thuộc thời gian được chuyển từ worker sang message broker. |
| 4 | Bật `Notification.Worker` nghe chung `edusubmit.grading.jobs` | Hai worker chia nhau thông điệp | `Notification.Worker` lấy mất một số bài, các bài đó kẹt `Processing` | Một hàng đợi = Competing Consumers (chia việc, không broadcast). |
| 5 | Đổi tên `GradingQueue` ở worker | Worker không nhận được việc | Worker chờ mãi; trên `15672` xuất hiện 2 hàng đợi khác nhau | Khai báo khác tên sẽ tạo hàng đợi mới trên RabbitMQ. |
| 6 | Khai báo lại queue với `durable: false` | Lỗi không khớp tham số | `406 PRECONDITION_FAILED` | Queue đã tồn tại bắt buộc khai báo lại với cùng tham số. |

# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service (RabbitMQ)

## 1. Cấu trúc thư mục
- `TaskQueueDemo/`: Solution minh họa phần 2 (`Messaging.Contracts`, `MessageSender`, `TaskProcessor`)
- `AsyncQueueSubmissionSystem/`: Solution áp dụng cho EduSubmit phần 3 (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `requests.http`)
- `screenshots/`: 7 ảnh chụp màn hình các cửa sổ câu lệnh làm minh chứng chạy thật.

---

## 2. Giải thích kiến trúc & luồng xử lý

### Vì sao API trả về `202 Accepted` thay vì `200 OK`?
- Chấm bài tự động là tác vụ mất nhiều thời gian (giả lập 2 giây, thực tế có thể tới 2 phút). Nếu xử lý đồng bộ như Bài 5, kết nối HTTP bị giữ mở, gây nghẽn luồng chính, dễ timeout và thất bại (503) khi dịch vụ chấm tạm tắt hoặc quá tải.
- Với hàng đợi, `Submission.Api` chỉ làm 3 việc nhanh (≈ 10 ms): cấp `submissionId`, đóng gói `GradingJobMessage` gửi vào RabbitMQ, và trả ngay `202 Accepted` kèm `status: "Processing"` và `statusUrl` (`/api/submissions/{id}`) để máy khách hỏi lại sau.

### Luồng 5 bước (Worker Pattern)
1. **Máy khách → `Submission.Api`**: Gửi `POST /api/submissions` với `SubmitAssignmentRequest`.
2. **`Submission.Api` → Máy khách**: Cấp `submissionId`, lưu trạng thái `"Processing"`, trả ngay `202 Accepted`.
3. **`Submission.Api` → RabbitMQ**: Đóng gói `GradingJobMessage` (JSON, `Persistent = true`) và publish qua default exchange `""` với `routingKey = "edusubmit.grading.jobs"`.
4. **RabbitMQ → `Grading.Worker`**: Đẩy thông điệp cho một worker đang rảnh (`BasicConsumeAsync`, `autoAck: false`, `prefetchCount: 1`).
5. **`Grading.Worker` → RabbitMQ**: Chấm xong (2 giây) mới gửi `BasicAckAsync` để broker xóa thông điệp. Nếu worker sập trước khi ack, broker giao lại (`GIAO LAI`) cho worker khác.

### Ý nghĩa `Ready` và `Unacked` trong RabbitMQ
- **`Ready`**: Số thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho worker nào. (Ví dụ: tắt worker rồi nộp 4 bài → `Ready = 4, Unacked = 0`).
- **`Unacked`**: Số thông điệp đã được giao cho worker nhưng worker chưa gửi `BasicAckAsync` (đang xử lý). Nếu worker sập trước khi ack, thông điệp tự quay lại trạng thái `Ready`.

---

## 3. Kết quả bài tập cuối chương (BT1 – BT4)

### BT1 (Bắt buộc): Thêm `Priority` và kiểm tra đầu vào
- Đã thêm `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts`.
- `Submission.Api` kiểm tra `studentId`, `answerText` không rỗng và `priority` trong khoảng `1..3`; nếu sai trả `400 Bad Request`.
- `Grading.Worker` đọc và in ra mức ưu tiên (`priority=3`).

### BT2: Chạy 3 `Grading.Worker` cùng lúc với 10 bài nộp
Thử nghiệm chạy thật 3 tiến trình `W1`, `W2`, `W3` (`prefetchCount: 1`) và gửi 10 bài (`1001` → `1010`):

| Worker | Các bài đã chấm | Số bài |
|---|---|---|
| **W1** | `1001`, `1004`, `1007`, `1010` | 4 |
| **W2** | `1002`, `1005`, `1008` | 3 |
| **W3** | `1003`, `1006`, `1009` | 3 |
| **Tổng** | **Không bài nào bị trùng** | **10** |

**Giải thích**: Mô hình *competing consumers* — nhiều worker cùng lắng nghe một hàng đợi `edusubmit.grading.jobs`, RabbitMQ giao mỗi thông điệp cho đúng một worker đang rảnh kết hợp `BasicQosAsync(prefetchCount: 1)` nên công việc được chia đều.

### BT3: Tắt worker trước khi `ack` và bật lại
- Chạy `W1` với `GRADING_DELAY_SECONDS=10`, nộp bài `#1001`. Khi `W1` đang chấm: `Ready = 0, Unacked = 1`.
- Tắt đột ngột `W1` (`Stop-Process`): `Ready = 1, Unacked = 0` (thông điệp quay lại hàng đợi).
- Bật `W2`: nhận lại `#1001` kèm cờ `Redelivered` (`GIAO LAI`) và chấm xong bình thường.

### BT4: `Notification.Worker` nghe cùng hàng đợi `edusubmit.grading.jobs`
- **Cả hai có cùng nhận không?** **Không.** Khi `Notification.Worker` và `Grading.Worker` nghe cùng một hàng đợi, RabbitMQ chia các thông điệp theo cơ chế *competing consumers* (mỗi bài chỉ vào một trong hai worker). Các bài rơi vào `Notification.Worker` sẽ không được chấm và kẹt ở trạng thái `Processing`.
- **Đề xuất cách sửa (Bài 7 – Fanout Exchange)**: Dùng **Fanout Exchange** (ví dụ sự kiện `SubmissionGraded`). `Grading.Worker` sau khi chấm xong sẽ phát sự kiện lên fanout exchange; `Notification.Worker` và `AuditLog.Worker` mỗi dịch vụ có **một hàng đợi riêng** bind vào exchange đó để mọi bên đều nhận được bản sao thông điệp.

---

## 4. Phá thử EduSubmit hàng đợi

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| **POST thiếu `answerText`** | API báo lỗi 400 (hoặc nếu không kiểm tra sẽ làm worker lỗi) | `400 Bad Request` `{"error":"studentId va answerText la bat buoc."}` (nếu bỏ qua validation ở API thì worker sẽ nack `requeue: false` hoặc kẹt Unacked nếu ném exception trước ack) | API đã kiểm tra đầu vào ở cửa vào; worker cũng kiểm tra `string.IsNullOrWhiteSpace(job.AnswerText)` để nack `requeue: false` |
| **POST `priority: 9`** | API từ chối 400 vì ngoài khoảng 1..3 | `400 Bad Request` `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}` | Kiểm tra hợp lệ `request.Priority is < 1 or > 3` trước khi publish |
| **POST JSON hỏng `{ abc`** | Minimal API từ chối ngay | `400 Bad Request`, không có thông điệp vào hàng đợi | ASP.NET Core Minimal API không deserialize được body nên trả 400 trước khi vào handler |
| **Đặt `autoAck: true`, tắt worker khi đang chấm** | Thông điệp bị mất | Thông điệp MẤT, không worker nào khác nhận lại | Với `autoAck: true`, RabbitMQ xóa thông điệp ngay khi giao; cần `autoAck: false` và chỉ ack sau khi chấm xong |
| **Tắt RabbitMQ rồi POST** | API không kết nối được broker và báo lỗi 500 | `500 Internal Server Error` (`BrokerUnreachableException`) | Phụ thuộc thời gian chuyển từ dịch vụ chấm sang message broker |

---

## 5. Danh sách ảnh minh chứng (`screenshots/`, tổng 15 ảnh)

### 5.1. Minh chứng cửa sổ câu lệnh từng bước (10 ảnh)
1. `01_B1_Docker_RabbitMQ.png`: Kiểm tra Docker, container `edusubmit-rabbitmq` đang chạy cổng `5672`/`15672` và danh sách hàng đợi `rabbitmqctl list_queues`.
   ![Buoc 1 Docker RabbitMQ](screenshots/01_B1_Docker_RabbitMQ.png)
2. `02_B2_TaskQueueDemo_Build.png`: Danh sách project trong `TaskQueueDemo.slnx`, gói `RabbitMQ.Client 7.2.2` và `dotnet build` 0 lỗi.
   ![Buoc 2 TaskQueueDemo Build](screenshots/02_B2_TaskQueueDemo_Build.png)
3. `03_B4_MessageSender_Send5.png`: Gửi 5 việc bằng `MessageSender` khi chưa có worker và kiểm tra `demo.task.queue` (`Ready = 5`, `Unacked = 0`).
   ![Buoc 4 MessageSender Send 5](screenshots/03_B4_MessageSender_Send5.png)
4. `04_B6_B7_2Workers_AckNack.png`: 2 worker `W1`, `W2` chia 5 việc, xử lý lỗi tạm (`nack, requeue=true` → `GIAO LAI`), thông điệp hỏng (`nack, requeue=false`) và mức ưu tiên 3 (delay 1s).
   ![Buoc 6-7 2 Workers Ack Nack](screenshots/04_B6_B7_2Workers_AckNack.png)
5. `05_E1_EduSubmit_Build.png`: Danh sách project trong `AsyncQueueSubmissionSystem.slnx`, gói `RabbitMQ.Client 7.2.2` và `dotnet build` 0 lỗi.
   ![Phan 3 E1 EduSubmit Build](screenshots/05_E1_EduSubmit_Build.png)
6. `06_E3_API_Post_202_Ready4.png`: `Submission.Api` cổng 5000 nhận 4 bài trả `202 Accepted`, `GET /api/submissions/1001` (`200`), `9999` (`404`), và `edusubmit.grading.jobs` (`Ready = 4`).
   ![Phan 3 E3 API Post 202](screenshots/06_E3_API_Post_202_Ready4.png)
7. `07_E5_Worker_Grading_Done.png`: `Grading.Worker` chấm 4 bài tồn đọng và hàng đợi về `0 0`.
   ![Phan 3 E5 Grading Worker](screenshots/07_E5_Worker_Grading_Done.png)
8. `08_BT1_Validation_Priority.png`: Kiểm thử BT1 (`priority: 3` → 202, `priority: 9` → 400, thiếu `answerText` → 400, JSON hỏng → 400) và log `Grading.Worker` in `priority=3`.
   ![BT1 Validation Priority](screenshots/08_BT1_Validation_Priority.png)
9. `09_BT2_3Workers_10Jobs.png`: 3 worker (`W1`, `W2`, `W3`) chia đều 10 bài (4/3/3), không trùng lặp.
   ![BT2 3 Workers 10 Jobs](screenshots/09_BT2_3Workers_10Jobs.png)
10. `10_BT3_KillWorker_Redeliver.png`: Tắt `W1` giữa lúc đang chấm (`Unacked 1` → `Ready 1`), `W2` nhận lại với cờ `GIAO LAI`.
    ![BT3 Kill Worker Redeliver](screenshots/10_BT3_KillWorker_Redeliver.png)

### 5.2. Minh chứng trang quản trị RabbitMQ `http://localhost:15672` (5 ảnh)
11. `11_RMQ_Overview.png`: Tab **Overview** hiển thị node `rabbit@e0dfdc281f17`, tổng thông điệp `Ready = 9`, `Queues = 2`, các cổng lắng nghe `5672`, `15672`.
    ![RabbitMQ Overview](screenshots/11_RMQ_Overview.png)
12. `12_RMQ_Queues_Ready.png`: Tab **Queues and Streams** hiển thị `demo.task.queue` (`Ready = 5`, `durable`) và `edusubmit.grading.jobs` (`Ready = 4`, `durable`).
    ![RabbitMQ Queues Ready](screenshots/12_RMQ_Queues_Ready.png)
13. `13_RMQ_GetMessage_Payload.png`: Xem nội dung thông điệp trong `edusubmit.grading.jobs` (**Get messages** chế độ `Nack message requeue true`): JSON payload + `content_type: application/json`, `delivery_mode: 2`, `message_id: 1001`.
    ![RabbitMQ Get Message Payload](screenshots/13_RMQ_GetMessage_Payload.png)
14. `14_RMQ_Connections_3Workers.png`: Tab **Connections** hiển thị 3 kết nối đồng thời từ `Grading.Worker-W1`, `Grading.Worker-W2`, `Grading.Worker-W3`.
    ![RabbitMQ Connections 3 Workers](screenshots/14_RMQ_Connections_3Workers.png)
15. `15_RMQ_Channels_Unacked1_Prefetch1.png`: Tab **Channels** hiển thị 3 kênh tương ứng của 3 worker, mỗi kênh có `Prefetch = 1` và `Unacked = 1` khi đang xử lý.
    ![RabbitMQ Channels Unacked 1](screenshots/15_RMQ_Channels_Unacked1_Prefetch1.png)

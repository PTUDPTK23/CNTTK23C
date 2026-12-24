# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service (EduSubmit)

- **Họ và tên:** Lê Sơn Bá
- **MSSV:** dtc245140150

---

## 1. Giải thích luồng xử lý bất đồng bộ

### Vì sao API trả về `202 Accepted` thay vì `200 OK`?
Vì việc chấm bài mất nhiều thời gian (mô phỏng 2 giây/bài). Thay vì bắt người dùng chờ chấm xong mới phản hồi, `Submission.Api` chỉ tạo mã bài nộp, đẩy thông điệp vào hàng đợi RabbitMQ rồi trả ngay `202 Accepted` để báo rằng *"đã tiếp nhận và đang xử lý nền"*.

### Luồng xử lý 5 bước
1. Client gửi `POST /api/submissions` đến `Submission.Api`.
2. `Submission.Api` tạo `SubmissionId` (trạng thái `Processing`) và đẩy `GradingJobMessage` vào hàng đợi `edusubmit.grading.jobs`.
3. `Submission.Api` trả về `202 Accepted` kèm `submissionId` và `statusUrl`.
4. `Grading.Worker` (chạy nền) lắng nghe hàng đợi `edusubmit.grading.jobs`, lấy từng bài ra chấm.
5. Chấm xong, Worker gửi `ack` cho RabbitMQ để xóa tin khỏi hàng đợi.

### Ý nghĩa của `Ready` và `Unacked`
- **Ready:** Số lượng thông điệp đang nằm chờ trong hàng đợi, chưa có worker nào nhận.
- **Unacked:** Số lượng thông điệp đã được giao cho worker nhưng worker chưa xử lý xong / chưa gửi xác nhận `ack`.

---

## 2. Ảnh minh chứng

### 2.1. Log `Grading.Worker` chấm bài 1001 và 1002
![Log Grading.Worker](anh/Screenshot_1.png)

### 2.2. Giao diện hàng đợi RabbitMQ (`localhost:15672/#/queues`)
![RabbitMQ Queues](anh/Screenshot_2.png)

### 2.3. Log chạy `Submission.Api` và `Grading.Worker`
![Log API và Worker](anh/Screenshot_3.png)

---

## 3. Kết quả kiểm thử mở rộng (BT2 - 3 Worker)

Gửi liên tiếp 10 bài nộp khi chạy song song 3 worker:

| Worker | Số bài đã xử lý | Ghi chú |
| :--- | :---: | :--- |
| **W1** | 3 | Không trùng lặp |
| **W2** | 3 | Không trùng lặp |
| **W3** | 4 | Không trùng lặp |
| **Tổng** | **10** | Đã xử lý đủ 10/10 bài |

---

## 4. Bảng Phá thử (Kiểm thử lỗi)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Gửi `POST /api/submissions` hợp lệ | Trả `202 Accepted`, `status: Processing` | `202 Accepted`, sinh `submissionId` mới | API đẩy job vào hàng đợi thành công, không chờ chấm. |
| Gửi `GET /api/submissions/9999` (ID không tồn tại) | Trả `404 Not Found` | `404 Not Found` | Không tìm thấy `submissionId` trong `SubmissionStore`. |
| Gửi `POST /api/submissions` thiếu `answerText` hoặc `priority: 9` | Trả `400 Bad Request` | `400 Bad Request` | Dữ liệu không hợp lệ bị chặn ngay ở API, không đẩy vào RabbitMQ. |
| Gửi `POST /api/submissions` với JSON hỏng `{ abc` | Trả `400 Bad Request` | `400 Bad Request` | API không parse được JSON nên từ chối yêu cầu. |
| Tắt RabbitMQ rồi gửi `POST /api/submissions` | Báo lỗi kết nối | `500 Internal Server Error` (`BrokerUnreachableException`) | API không thể kết nối tới broker RabbitMQ ở `localhost:5672`. |
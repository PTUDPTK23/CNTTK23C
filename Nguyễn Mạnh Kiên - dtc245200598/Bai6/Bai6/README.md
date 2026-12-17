# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service

- **Sinh viên:** Nguyễn Mạnh Kiên
- **MSSV:** dtc245200598
- **GitHub:** https://github.com/dtc245200598-alt

## 1. Vì sao POST /api/submissions trả 202 Accepted?
- Chấm bài mất thời gian (giả lập 2 giây); nếu chờ trong HTTP request sẽ nghẽn luồng và dễ timeout khi tải đột biến.
- \202 Accepted\ báo API đã tiếp nhận bài vào hàng đợi RabbitMQ; máy khách nhận \statusUrl\ để tra cứu sau.

## 2. Luồng 5 bước
1. Client gửi \POST /api/submissions\.
2. \Submission.Api\ cấp \submissionId\, lưu trạng thái \Processing\, trả \202 Accepted\.
3. \Submission.Api\ đóng gói \GradingJobMessage\ (JSON) và publish vào queue \edusubmit.grading.jobs\.
4. RabbitMQ giao thông điệp cho một \Grading.Worker\ đang rảnh (\prefetchCount: 1\).
5. \Grading.Worker\ chấm bài (2 giây), xong mới gọi \BasicAckAsync\ để broker xóa thông điệp.

## 3. Ready và Unacked
- **Ready:** số thông điệp đang nằm chờ trong hàng đợi, chưa có worker nhận.
- **Unacked:** số thông điệp đã giao cho worker nhưng worker chưa xác nhận ACK.

## 4. Bảng Phá thử
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| POST thiếu answerText | Báo lỗi | 400 (sau khi thêm validate BT1) | Chặn dữ liệu không hợp lệ ngay tại API |
| POST JSON hỏng \{ abc\ | 400 | 400, không vào hàng đợi | Minimal API từ chối khi đọc body |
| Tắt RabbitMQ rồi POST | Lỗi kết nối | 500 BrokerUnreachableException | API phụ thuộc broker để gửi việc |
| Đổi tên queue ở worker | Không nhận được việc | Worker chờ mãi, sinh thêm queue mới | Khai báo sai tên sẽ tự tạo hàng đợi khác |

## 5. Kết quả BT2 (3 worker, 10 bài)
Mỗi bài chỉ giao cho **đúng 1 worker** (competing consumers), không trùng lặp:

| Worker | Bài đã chấm | Số bài |
| --- | --- | --- |
| W1 | 1001, 1004, 1007, 1010 (priority=2) | 4 |
| W2 | 1002, 1005, 1008 (priority=3) | 3 |
| W3 | 1003, 1006, 1009 (priority=1) | 3 |

## 6. Trả lời BT4 (Notification.Worker nghe chung queue)
- Nếu \Notification.Worker\ và \Grading.Worker\ nghe chung một hàng đợi thì hai bên sẽ **chia nhau** thông điệp (lấy mất việc của nhau), không phải cùng nhận.
- **Cách sửa:** Dùng **fanout exchange** (Bài 7) để mỗi dịch vụ có một hàng đợi riêng nối vào cùng exchange và cùng nhận bản sao sự kiện \SubmissionGraded\.

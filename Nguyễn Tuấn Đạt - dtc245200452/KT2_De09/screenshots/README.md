# Minh chứng chạy & kiểm thử — KT2 Đề 09 (Chuẩn bị phòng thi)

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452`
- **Học phần:** Phát triển ứng dụng phân tán — CNTT K23C

## Danh sách ảnh minh chứng

1. **Build solution & Bộ kiểm thử tự động (10/10 PASS)** — Yêu cầu 1–10  
   ![Build and Automated Tests](01-build-and-tests.png)

2. **Chạy thực tế 3 tiến trình `Worker` (khởi động trước `Server`), `Server` gRPC và `Client` (phiếu hợp lệ + lỗi `InvalidArgument`)** — Yêu cầu 2, 3, 4, 5, 6, 7, 8  
   ![Live E2E Valid and InvalidArgument](02-e2e-valid-and-invalid.png)

3. **Kiểm thử phần nâng cao: Deadline 3 giây (`DeadlineExceeded`) & Manual Ack / từ chối JSON sai cú pháp (`requeue=false`) rồi tiếp tục nhận phiếu kế tiếp** — Yêu cầu 9, 10  
   ![Advanced Deadline and Manual Ack/Nack](03-advanced-deadline-and-nack.png)

4. **Giao diện RabbitMQ Management UI (`http://localhost:15672`) hiển thị hàng đợi `exam.rooms` (`durable: true`, `Ready: 0`, `Unacked: 0` sau khi Worker Ack)** — Yêu cầu 6, 7, 10  
   ![RabbitMQ Management UI exam.rooms](04-rabbitmq-exam-rooms-ui.png)

# BÀI 7 – EVENT-DRIVEN ARCHITECTURE

## 1. Thông tin sinh viên

- MSSV: dtc245200424
- Họ tên: [Ma Thị ]
- Bài thực hành: RabbitMQ, Topic Exchange, Event-Driven Notification và SignalR.

## 2. Nội dung thực hiện

### Phần 1 – PubSubDemo

- Tạo EventContracts để định nghĩa sự kiện.
- Xây dựng EventPublisher để phát sự kiện lên RabbitMQ.
- Xây dựng EventSubscriber để nhận sự kiện.
- Thực hành Topic Exchange với routing key.

### Phần 2 – EduSubmit 7.3

- Xây dựng Submission.Api để tiếp nhận bài nộp.
- Sử dụng RabbitMQ để gửi công việc đến Grading.Worker.
- Worker chấm bài và phát sự kiện submission.graded.
- Notification.Api nhận sự kiện và gửi thông báo qua SignalR.
- Submission.RealtimeClient kết nối và nhận thông báo kết quả.

### Phần 3 – Kiểm thử

- Kiểm tra các API bằng requests.http.
- Kiểm tra các trường hợp thành công và lỗi.
- Kiểm tra hoạt động của RabbitMQ và SignalR.

## 3. Phần 4 – Phá thử PT1–PT4

### PT1 – Thử nghiệm Topic với \* và

**Dự đoán:** Em dự đoán order.\* không nhận sự kiện order.created.v2, còn order.# nhận được sự kiện.

**Kết quả thực tế:** [Bổ sung sau khi kiểm thử.]

**Giải thích:** [Bổ sung sau khi kiểm thử.]

**Ảnh minh chứng:** anh/PT![PT1](image.png).png

### PT2 – Kiểm tra hàng đợi khi Notification.Api tắt

**Dự đoán:** Em dự đoán Worker vẫn chấm bài và RabbitMQ giữ sự kiện trong hàng đợi khi Notification.Api tắt.

**Kết quả thực tế:** [Bổ sung sau khi kiểm thử.]

**Giải thích:** [Bổ sung sau khi kiểm thử.]

**Ảnh minh chứng:**

- anh/PT![P2](image-1.png)a.png

### PT3 – Thử sai routing key

**Dự đoán:** Em dự đoán Worker vẫn chấm bài nhưng máy khách không nhận được thông báo do routing key không khớp.

**Kết quả thực tế:** [Bổ sung sau khi kiểm thử.]

**Giải thích:** [Bổ sung sau khi kiểm thử.]

**Ảnh minh chứng:** ![PT3](image-2.png)

### PT4 – Kiểm tra xử lý sự kiện trùng lặp

**Dự đoán:** Em dự đoán cơ chế kiểm tra EventId giúp ngăn xử lý trùng. Khi bỏ cơ chế này, cùng một sự kiện có thể được xử lý nhiều lần.

**Kết quả thực tế:** [Bổ sung sau khi kiểm thử.]

**Giải thích:** [Bổ sung sau khi kiểm thử.]

**Ảnh minh chứng:**

- ![alt text](image-3.png)
- anh/PT4b.png

## 4. Kết luận

Qua bài thực hành, em hiểu được cách sử dụng RabbitMQ trong kiến trúc hướng sự kiện, cách định tuyến thông điệp bằng Topic Exchange, xử lý sự kiện bất đồng bộ, chống xử lý trùng và gửi thông báo thời gian thực bằng SignalR.

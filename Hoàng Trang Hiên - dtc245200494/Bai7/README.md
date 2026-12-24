# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Hoàng Trang Hiên
- **MSSV:** `dtc245200494`
- **RabbitMQ hostname:** `rabbit@rmq-dtc245200494`

> Lưu ý: Nếu giảng viên có cung cấp tệp `README-mau_Bai7.md`, hãy chép nội dung từ tệp mẫu đó thay vào tệp này.

---

## 1. Cấu trúc thư mục

- `PubSubDemo/` – Phần 2: Một bên phát, nhiều bên nhận (`order.*`, `user.*`, `#`)
- `EventDrivenNotificationSystem/` – Phần 3: EduSubmit 7.3 (chấm bài → phát sự kiện → SignalR)
- `anh/` – Ảnh minh chứng (`B1.png` – `B6.png`, `B7.png` nếu làm BT1, và `PT1.png` – `PT4b.png`)

---

## 2. Ảnh minh chứng (B1 – B7)

### B1 – Bước 0: Kiểm tra máy và bật RabbitMQ mang MSSV (`rabbit@rmq-dtc245200494`)
![B1](anh/B1.png)

- **B2 (`anh/B2.png`):** PubSubDemo – 4 cửa sổ (3 subscriber `order.*`, `user.*`, `#` nhận 3 / 2 / 5 và publisher).
- **B3 (`anh/B3.png`):** Trang quản trị RabbitMQ cho PubSubDemo.
- **B4 (`anh/B4.png`):** EduSubmit 7.3 – 4 cửa sổ chạy end-to-end qua SignalR.
- **B5 (`anh/B5.png`):** Trang quản trị RabbitMQ cho EduSubmit 7.3.
- **B6 (`anh/B6.png`):** VS Code `requests.http` và phản hồi ca 5 (`200`, `"status": "Graded"`).
- **B7 (`anh/B7.png` – cộng điểm BT1):** `Analytics.Worker` nhận `submission.received` và `submission.graded`.

---

## 3. Phá thử PT1 – PT4

### PT1 – Wildcard `*` và `#` (`anh/PT1.png`)
- **Dự đoán trước khi chạy:** *(điền trước khi chạy)*
- **Kết quả thực tế:** *(điền sau khi chạy)*
- **Giải thích:** *(tự giải thích bằng lời của mình)*

### PT2 – Tắt `Notification.Api` khi worker đang chấm (`anh/PT2a.png`, `anh/PT2b.png`)
- **Dự đoán trước khi chạy:** *(điền trước khi chạy)*
- **Kết quả thực tế:** *(điền sau khi chạy)*
- **Giải thích:** *(tự giải thích bằng lời của mình)*

### PT3 – Sai routing key `submission.grade` (`anh/PT3.png`)
- **Dự đoán trước khi chạy:** *(điền trước khi chạy)*
- **Kết quả thực tế:** *(điền sau khi chạy)*
- **Giải thích:** *(tự giải thích bằng lời của mình)*

### PT4 – Chống xử lý trùng với `-- dup` (`anh/PT4a.png`, `anh/PT4b.png`)
- **Dự đoán trước khi chạy:** *(điền trước khi chạy)*
- **Kết quả thực tế:** *(điền sau khi chạy)*
- **Giải thích:** *(tự giải thích bằng lời của mình)*

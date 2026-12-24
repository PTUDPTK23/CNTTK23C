# Bài 7: Pub/Sub & Event-Driven Notification System

- **Họ và tên:** Cấn Văn Thái
- **MSSV:** `dtc245200867`
- **Lớp:** CNTTK23C
- **RabbitMQ Host:** `192.168.119.128` (`rabbit@rmq-dtc245200867`)

---

## 1. Cấu trúc thư mục

```text
Bai7/
├── Anh/                                # Toàn bộ ảnh minh chứng (B1–B7, PT1–PT4)
├── PubSubDemo/                         # Phần 1–2: Topic exchange & chống trùng lặp
└── EventDrivenNotificationSystem/      # Phần 3 & BT1: Hệ thống EduSubmit 7.3
    ├── EventDrivenNotificationSystem.slnx
    ├── requests.http
    └── src/
        ├── EduSubmit.Contracts/        # Messages.cs, StudentInfo.cs
        ├── Submission.Api/             # http://localhost:5200
        ├── Grading.Worker/             # Chấm điểm & phát event submission.graded
        ├── Notification.Api/           # http://localhost:5300 (SignalR Hub)
        ├── Submission.RealtimeClient/  # Client nộp bài & nhận thông báo real-time
        └── Audit.Subscriber/           # Subscriber thứ ba ghi log (BT1)
```

---

## 2. Kết quả chạy & ảnh minh chứng

### Chuẩn bị
- **B1 — RabbitMQ:** Chạy Docker trên Ubuntu VM (`192.168.119.128`) với hostname `rabbit@rmq-dtc245200867`.

![B1](Anh/B1.png)

### Phần 1–2: `PubSubDemo`
- **B2 — Kết quả chạy Pub/Sub:** Phát sự kiện qua topic exchange `demo.events`, các subscriber khớp pattern nhận đúng bản sao message.

![B2](Anh/B2.png)

- **B3 — Giao diện quản trị RabbitMQ:** Kiểm tra exchange và các queue đã bind theo routing key.

![B3](Anh/B3.png)

- **PT1 — Routing wildcard:** Kiểm thử phân tuyến theo pattern `order.*`, `user.*`, `#`.

![PT1](Anh/PT1.png)

- **PT4a — Bật chống xử lý trùng lặp (`TryAdd`):** Chỉ xử lý lần đầu và bỏ qua bản trùng.

![PT4a](Anh/PT4a.png)

- **PT4b — Tạm tắt chống xử lý trùng lặp:** `order.*` và `#` đều nhận 2 lần cùng mã `EVT-0867-3c99a5`.

![PT4b](Anh/PT4b.png)

### Phần 3: `EventDrivenNotificationSystem` (EduSubmit 7.3)

- **B4 — Luồng end-to-end (`86701`):** `Submission.Api` nhận bài → `Grading.Worker` chấm `score=8` và phát `submission.graded` → `Notification.Api` đẩy SignalR về `Submission.RealtimeClient` (~2 giây).

![B4](Anh/B4.png)

- **B5 — RabbitMQ Connections:** Đủ 2 kết nối `Notification.Api-dtc245200867` và `Grading.Worker-dtc245200867` đang `running`.

![B5](Anh/B5.png)

- **B6 — Kiểm thử bằng `requests.http` (`86702`):** Gửi `POST /api/submissions` và nhận kết quả `Graded` (`score: 8`) từ `Notification.Api`.

![B6](Anh/B6.png)

---

## 3. Các ca phá thử (PT2 & PT3)

### PT2 — Tắt `Notification.Api` (Durable Queue)
- **PT2a:** Tắt `Notification.Api`, nộp bài `86703` → `Grading.Worker` vẫn chấm xong, sự kiện nằm chờ an toàn trong `edusubmit.notifications.submission-graded` (`Ready = 1`, cờ `D`).

![PT2a](Anh/PT2a.png)

- **PT2b:** Bật lại `Notification.Api` → tự động nhận ngay sự kiện bài `86703` (`score=8`).

![PT2b](Anh/PT2b.png)

### PT3 — Tắt `Grading.Worker` (Bất đồng bộ)
- **PT3a:** Tắt `Grading.Worker`, nộp bài mới → API vẫn trả về `202 Accepted`, job nằm chờ trong `edusubmit.grading.jobs` (`Ready = 2`, cờ `D`).

![PT3a](Anh/PT3a.png)

- **PT3b:** Bật lại `Grading.Worker` → tự động lấy bài `86704` và `86705` ra chấm (`score=8`) và phát sự kiện sang `Notification.Api`.

![PT3b](Anh/PT3b.png)

---

## 4. Bài tập mở rộng (BT1)

- **BT1 — Subscriber thứ ba (`Audit.Subscriber`):** Thêm service dùng queue riêng (`edusubmit.audit.submission-graded`) cùng bind vào exchange `edusubmit.submission.events` với routing key `submission.graded`. Khi có bài được chấm, cả `Notification.Api` và `Audit.Subscriber` đều đồng thời nhận được bản sao sự kiện mà không cần sửa code của `Submission.Api`, `Grading.Worker` hay `Notification.Api`.

![B7](Anh/B7.png)

---

## 5. Lệnh chạy nhanh

```powershell
# Đứng tại thư mục Bai7\EventDrivenNotificationSystem
dotnet run --project src/Submission.Api
dotnet run --project src/Notification.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Audit.Subscriber
dotnet run --project src/Submission.RealtimeClient
```

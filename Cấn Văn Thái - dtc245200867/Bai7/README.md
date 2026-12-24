# Bài 7: Pub/Sub & Event-Driven Notification System

* **Họ và tên:** Cấn Văn Thái
* **MSSV:** `dtc245200867`
* **Lớp:** CNTTK23C
* **RabbitMQ Host:** `192.168.119.128` (`rabbit@rmq-dtc245200867`)

---

## 1. Cấu trúc thư mục

```text
Bai7/
├── Anh/                                # Toàn bộ ảnh minh chứng (B4–B6, PT1–PT4)
├── PubSubDemo/                         # Phần 1–2: Topic exchange & chống trùng lặp
│   └── src/
│       ├── EventContracts/
│       ├── EventPublisher/
│       └── EventSubscriber/
└── EventDrivenNotificationSystem/      # Phần 3: Hệ thống EduSubmit 7.3
    ├── EventDrivenNotificationSystem.slnx
    ├── requests.http
    └── src/
        ├── EduSubmit.Contracts/        # Messages.cs, StudentInfo.cs
        ├── Submission.Api/             # http://localhost:5200
        ├── Grading.Worker/             # Chấm điểm & phát event submission.graded
        ├── Notification.Api/           # http://localhost:5300 (SignalR Hub)
        └── Submission.RealtimeClient/  # Client nộp bài & nhận thông báo real-time
```

---

## 2. Kết quả thực hiện & ảnh minh chứng

### Phần 1–2: `PubSubDemo` (Topic Exchange & Chống xử lý trùng lặp)

* **PT1 (Routing wildcard):** Phát sự kiện qua topic exchange `demo.events`; các subscriber đăng ký pattern (`order.*`, `user.*`, `#`) chỉ nhận đúng các message khớp với routing key.
* **PT4a / PT4b (Chống xử lý trùng lặp):**
  * Khi bật `TryAdd`: chỉ xử lý lần đầu và bỏ qua bản tin trùng lặp.
  * Khi tạm tắt `TryAdd` (**PT4b**): `order.*` và `#` đều nhận 2 lần cùng mã `EVT-0867-3c99a5` (`lan 1` và `lan 2 - TRUNG`).

![PT4b](Anh/PT4b.png)

---

### Phần 3: `EventDrivenNotificationSystem` (EduSubmit 7.3)

* **B4 — Luồng end-to-end (mã bài `86701`):**
  * `Submission.Api` (`localhost:5200`) nhận bài `86701` và đẩy job vào queue `edusubmit.grading.jobs`.
  * `Grading.Worker` chấm điểm (`score=8`) và phát event `submission.graded` lên exchange `edusubmit.submission.events`.
  * `Notification.Api` (`localhost:5300`) nhận event và đẩy thông báo qua SignalR nhóm `submission:86701` về `Submission.RealtimeClient` (\~2 giây).

![B4](Anh/B4.png)

* **B5 — RabbitMQ Connections:** Ghi nhận đủ 2 kết nối đang ở trạng thái `running` là `Notification.Api-dtc245200867` và `Grading.Worker-dtc245200867` trên node `rabbit@rmq-dtc245200867`.

![B5](Anh/B5.png)

* **B6 — Kiểm thử qua `requests.http` (mã bài `86702`):** Gửi `POST /api/submissions` nhận `202 Accepted`, sau \~3 giây gọi `GET /api/submissions/86702/notifications` nhận kết quả `200 OK` (`studentId: "dtc245200867"`, `score: 8`, `status: "Graded"`).

![B6](Anh/B6.png)

---

## 3. Các ca phá thử (PT2 & PT3)

### PT2 — Tắt `Notification.Api` (Kiểm tra Durable Queue)

* **PT2a:** Tắt `Notification.Api`, nộp bài `86703` → `Grading.Worker` vẫn chấm xong (`score=8`), sự kiện được giữ an toàn trong hàng đợi durable `edusubmit.notifications.submission-graded` (`Ready = 1`, cờ `D`).

![PT2a](Anh/PT2a.png)

* **PT2b:** Bật lại `Notification.Api` → tự động nhận ngay sự kiện bài `86703` đang nằm chờ trong queue (`score=8`).

![PT2b](Anh/PT2b.png)

### PT3 — Tắt `Grading.Worker` (Kiểm tra xử lý bất đồng bộ)

* **PT3a:** Tắt `Grading.Worker`, nộp bài mới → `Submission.Api` vẫn trả về `202 Accepted` ngay lập tức, các job nằm chờ an toàn trong hàng đợi durable `edusubmit.grading.jobs` (`Ready = 2`, cờ `D`).

![PT3a](Anh/PT3a.png)

* **PT3b:** Bật lại `Grading.Worker` → tự động lấy lần lượt các bài `86704` và `86705` ra chấm (`score=8`) và phát event `submission.graded` sang `Notification.Api`.

![PT3b](Anh/PT3b.png)

---

## 4. Hướng dẫn chạy lại

### Chạy `EventDrivenNotificationSystem`

Mở 4 cửa sổ terminal tại thư mục `Bai7/EventDrivenNotificationSystem`:

```powershell
# Cửa sổ 1: Submission.Api (cổng 5200)
dotnet run --project src/Submission.Api

# Cửa sổ 2: Notification.Api (cổng 5300)
dotnet run --project src/Notification.Api

# Cửa sổ 3: Grading.Worker
dotnet run --project src/Grading.Worker

# Cửa sổ 4: Realtime Client (chạy sau khi 3 service trên đã sẵn sàng)
dotnet run --project src/Submission.RealtimeClient
```
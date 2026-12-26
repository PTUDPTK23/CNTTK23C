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
    ├── requests.http                   # Đủ 8 ca kiểm thử kèm mã HTTP mong đợi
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
- **B2 — Kết quả chạy Pub/Sub:** Phát 5 sự kiện qua topic exchange `demo.events`, các subscriber khớp pattern (`order.*` nhận 3, `user.*` nhận 2, `#` nhận 5) đều nhận đúng bản sao message.

![B2](Anh/B2.png)

- **B3 — Giao diện quản trị RabbitMQ:** Exchange `demo.events` (`topic`, `durable: true`) bind đúng 3 queue: `demo.subscriber.hash` (`#`), `demo.subscriber.order.star` (`order.*`), `demo.subscriber.user.star` (`user.*`).

![B3](Anh/B3.png)

### Phần 3: `EventDrivenNotificationSystem` (EduSubmit 7.3)
- **B4 — Luồng end-to-end (`86701`):** `Submission.Api` nhận bài → `Grading.Worker` chấm `score=8` và phát `submission.graded` → `Notification.Api` đẩy SignalR về `Submission.RealtimeClient` (~2 giây).

![B4](Anh/B4.png)

- **B5 — RabbitMQ Connections:** Đủ 2 kết nối `Notification.Api-dtc245200867` và `Grading.Worker-dtc245200867` đang `running`.

![B5](Anh/B5.png)

- **B6 — Kiểm thử bằng `requests.http` (`86702`):** Gửi `POST /api/submissions` nhận `202 Accepted` và tra cứu kết quả `Graded` (`score: 8`) từ `Notification.Api` nhận `200 OK`.

![B6](Anh/B6.png)

---

## 3. Các ca phá thử (Dự đoán → Thực tế → Giải thích)

### PT1 — Routing wildcard (`order.*` so với `order.#` và `#`)
- **Dự đoán:** Khi phát sự kiện có routing key 3 từ `order.created.v2`, subscriber dùng pattern `order.*` sẽ **không** nhận được vì dấu `*` chỉ khớp đúng **1 từ** sau `order.`. Trong khi đó, subscriber dùng pattern `order.#` và `#` sẽ **nhận được** vì dấu `#` khớp **0 hoặc nhiều từ**.
- **Thực tế:** Đúng như dự đoán. Chỉ `order.#` và `#` nhận được message `order.created.v2`, còn `order.*` và `user.*` không nhận được.
- **Giải thích:** Trên RabbitMQ **Topic Exchange**, routing key là các từ phân tách bởi dấu chấm (`.`). Wildcard `*` đại diện cho đúng 1 từ, còn `#` đại diện cho 0 hoặc nhiều từ. Nhờ vậy, publisher không cần biết danh sách người nhận mà chỉ cần gắn đúng routing key.

![PT1](Anh/PT1.png)

### PT2 — Tắt `Notification.Api` (Durable Queue)
- **Dự đoán:** Khi tắt `Notification.Api` rồi nộp bài mới (`86703`), `Submission.Api` vẫn nhận bài bình thường và `Grading.Worker` vẫn chấm xong rồi phát event `submission.graded`. Event sẽ không bị mất mà nằm chờ trong queue `edusubmit.notifications.submission-graded` (`Ready = 1`). Khi bật lại `Notification.Api`, service sẽ tự động lấy event cũ ra xử lý.
- **Thực tế:**
  - **PT2a:** `Submission.Api` trả `202 Accepted` cho bài `86703`, `Grading.Worker` chấm `score=8`. Trên RabbitMQ, queue `edusubmit.notifications.submission-graded` (có cờ `D` – durable) ghi nhận `Ready = 1`.
  - **PT2b:** Ngay khi bật lại `Notification.Api`, log lập tức nhận sự kiện `submission.graded` cho bài `86703` (`score=8`) và đẩy SignalR.
- **Giải thích:** Vì queue `edusubmit.notifications.submission-graded` được khai báo `durable: true` và **đã bind sẵn** vào exchange trước khi `Notification.Api` tắt, RabbitMQ lưu giữ tin nhắn an toàn thay vì hủy bỏ. Đây là cơ chế đảm bảo độ tin cậy và tính chịu lỗi (fault tolerance) khi một subscriber tạm ngưng.

![PT2a](Anh/PT2a.png)
![PT2b](Anh/PT2b.png)

### PT3 — Tắt `Grading.Worker` (Xử lý bất đồng bộ)
- **Dự đoán:** Khi tắt `Grading.Worker` rồi nộp bài mới, `Submission.Api` **không bị treo hay lỗi 500** mà vẫn trả về `202 Accepted` ngay lập tức. Job chấm bài sẽ nằm chờ trong queue `edusubmit.grading.jobs` (`Ready > 0`). Khi bật lại `Grading.Worker`, worker sẽ tự động lấy toàn bộ các job đang chờ ra chấm và phát event sang `Notification.Api`.
- **Thực tế:**
  - **PT3a:** Dù `Grading.Worker` đã tắt, `POST /api/submissions` vẫn trả `202 Accepted`. Queue `edusubmit.grading.jobs` (cờ `D` – durable) hiển thị `Ready = 2` (2 bài đang nằm chờ).
  - **PT3b:** Khi bật lại `Grading.Worker`, nó tự động rút lần lượt cả 2 bài `86704` và `86705` ra chấm (`score=8`, cách nhau ~2 giây) và phát event sang `Notification.Api`.
- **Giải thích:** `Submission.Api` và `Grading.Worker` được tách rời hoàn toàn (loose coupling) qua hàng đợi công việc `edusubmit.grading.jobs`. Người dùng không phải chờ quá trình chấm điểm tốn thời gian mới nhận được phản hồi HTTP (`202 Accepted`), đồng thời không bị mất bài nộp khi worker tạm dừng hoặc quá tải.

![PT3a](Anh/PT3a.png)
![PT3b](Anh/PT3b.png)

### PT4 — Chống xử lý trùng lặp (Idempotency)
- **Dự đoán:** Khi gửi trùng một event (cùng `EventId` `EVT-0867-3c99a5`):
  - Khi bật `TryAdd` (PT4a): Subscriber chỉ xử lý **1 lần** duy nhất và bỏ qua bản sao trùng lặp.
  - Khi tạm tắt `TryAdd` (PT4b): Subscriber sẽ xử lý **2 lần** cùng một mã sự kiện.
- **Thực tế:**
  - **PT4a:** Bật `TryAdd` → log ghi nhận chỉ xử lý lần đầu và bỏ qua bản trùng.
  - **PT4b:** Tắt `TryAdd` → cả `order.*` và `#` đều in ra 2 lần cùng mã `EVT-0867-3c99a5`.
- **Giải thích:** Trong hệ thống phân tán, RabbitMQ đảm bảo cơ chế **at-least-once delivery** (giao ít nhất một lần) nên tin nhắn có thể bị gửi lại khi có lỗi mạng hoặc retry. Do đó, consumer cần cài đặt **idempotent** (lưu tập `EventId` đã xử lý bằng `ConcurrentDictionary.TryAdd`) để tránh xử lý lặp gây sai lệch dữ liệu.

![PT4a](Anh/PT4a.png)
![PT4b](Anh/PT4b.png)

---

## 4. Bài tập mở rộng (BT1)

- **BT1 — Subscriber thứ ba (`Audit.Subscriber`):** Thêm service dùng queue riêng (`edusubmit.audit.submission-graded`) cùng bind vào exchange `edusubmit.submission.events` với routing key `submission.graded`. Khi có bài được chấm, cả `Notification.Api` và `Audit.Subscriber` đều đồng thời nhận được bản sao sự kiện mà không cần sửa code của `Submission.Api`, `Grading.Worker` hay `Notification.Api`.

![B7](Anh/B7.png)

---

## 5. Giải thích kiến trúc

1. **Tại sao dùng Pub/Sub (Topic Exchange) thay vì gọi HTTP trực tiếp?**
   - Giúp **tách rời (loose coupling)** giữa bên phát (`Grading.Worker`) và các bên nhận (`Notification.Api`, `Audit.Subscriber`). Khi muốn thêm dịch vụ mới (ví dụ gửi email, ghi audit log), chỉ cần tạo subscriber mới với queue riêng bind vào exchange mà không phải sửa code bên phát.
2. **Tại sao `Submission.Api` trả `202 Accepted` thay vì `200 OK`?**
   - Vì việc chấm bài diễn ra **bất đồng bộ** ở `Grading.Worker`. `202 Accepted` báo cho client biết hệ thống đã tiếp nhận bài nộp hợp lệ và đang đưa vào hàng đợi xử lý (`Processing`), tránh nghẽn kết nối HTTP.
3. **Vai trò của `durable: true` trên Exchange và Queue:**
   - Giữ lại cấu trúc exchange/queue và tin nhắn đang chờ ngay cả khi consumer tạm tắt (PT2, PT3) hoặc broker khởi động lại, giúp hệ thống không bị mất sự kiện.
4. **Tại sao mỗi Subscriber phải dùng một Queue riêng?**
   - Nếu nhiều subscriber dùng chung một queue, RabbitMQ sẽ chia tải theo kiểu Round-Robin (mỗi tin chỉ đến 1 subscriber). Dùng queue riêng cho mỗi subscriber giúp exchange **sao chép (fan-out)** cùng một sự kiện đến tất cả subscriber khớp pattern.
5. **Tại sao phải dùng `TryAdd` để chống trùng lặp?**
   - Cơ chế **at-least-once** của message broker không loại trừ khả năng một tin nhắn đến 2 lần. Kiểm tra `EventId` bằng `TryAdd` đảm bảo tính **idempotency** (xử lý 1 lần hay nhiều lần đều cho cùng một trạng thái dữ liệu đúng).

---

## 6. Lệnh chạy nhanh

```powershell
# Đứng tại thư mục Bai7\EventDrivenNotificationSystem
dotnet run --project src/Submission.Api
dotnet run --project src/Notification.Api
dotnet run --project src/Grading.Worker
dotnet run --project src/Audit.Subscriber
dotnet run --project src/Submission.RealtimeClient
```

# Bài 7 – Event-Driven Architecture & Pub/Sub với RabbitMQ

- **Sinh viên:** Phan Ngô Huy Hoàng
- **MSSV:** `dtc245200477`
- **Lớp:** CNTTK23C
- **Nhánh Git:** `bai7` (tách sạch từ `upstream/main`)

## Cấu trúc thư mục

```text
Bai7/
├── PubSubDemo/                       # Phần 2: Một bên phát, nhiều bên nhận theo topic
│   ├── PubSubDemo.slnx
│   └── src/
│       ├── EventContracts/           # Hợp đồng sự kiện + StudentInfo (dtc245200477)
│       ├── EventPublisher/           # Phát sự kiện vào exchange demo.events
│       └── EventSubscriber/          # Hàng đợi riêng + bind (*, #) + chống trùng
├── EventDrivenNotificationSystem/    # Phần 3 & 5: Hệ thống EduSubmit 7.3 + Analytics
│   ├── EventDrivenNotificationSystem.slnx
│   ├── requests.http                 # 9 ca kiểm thử REST Client
│   └── src/
│       ├── EduSubmit.Contracts/      # Hợp đồng chung + StudentInfo (47701+)
│       ├── Submission.Api/           # Nhận bài (202), đẩy job, phát submission.received
│       ├── Grading.Worker/           # Chấm bài, phát submission.graded
│       ├── Notification.Api/         # Nhận sự kiện, ghi notifications.jsonl, đẩy SignalR
│       ├── Submission.RealtimeClient/# Nộp bài qua REST, nhận kết quả qua SignalR
│       └── Analytics.Worker/         # BT1: Thống kê số bài đã nhận & đã chấm
├── anh/                              # Toàn bộ ảnh minh chứng B1–B7, PT1–PT4
└── README.md
```

---

## Phần 1 & 2 – Chuẩn bị và PubSubDemo

### 1. Bật RabbitMQ mang MSSV (`rmq-dtc245200477`)

Lệnh chạy:
```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200477 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

![B1 - RabbitMQ Overview](anh/B1.png)

### 2. PubSubDemo – Phát 5 sự kiện, nhận theo mẫu `order.*`, `user.*`, `#`

- `EventSubscriber` với `order.*` nhận **3** sự kiện (`order.created`, `order.paid`, `order.shipped`).
- `EventSubscriber` với `user.*` nhận **2** sự kiện (`user.registered`, `user.updated`).
- `EventSubscriber` với `#` nhận đủ **5** sự kiện (cùng `EventId` `EVT-0477-...` vì exchange chép bản sao tới từng hàng đợi).

![B2 - PubSubDemo 4 cửa sổ](anh/B2.png)

![B3 - RabbitMQ Bindings demo.events](anh/B3.png)

---

## Phần 3 – EduSubmit 7.3 (Event-Driven + SignalR)

### 1. Luồng End-to-End qua SignalR (E8)

- `Submission.RealtimeClient` kết nối SignalR tới `http://localhost:5300/hubs/submissions`, nộp bài qua `POST http://localhost:5200/api/submissions` nhận `202 Accepted` với `submissionId: 47701`.
- `Grading.Worker` chấm bài trong 2 giây (`score=8`) rồi phát sự kiện `submission.graded` lên topic exchange `edusubmit.submission.events`.
- `Notification.Api` nhận sự kiện từ hàng đợi bền `edusubmit.notifications.submission-graded` và đẩy SignalR `SubmissionGraded` tới đúng nhóm `submission:47701`.

![B4 - EduSubmit 7.3 4 cửa sổ](anh/B4.png)

![B5 - RabbitMQ Connections](anh/B5.png)

### 2. Kiểm thử 8 ca trong `requests.http` (E9)

| Ca | Yêu cầu | Mong đợi | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `200 Submission.Api (Bai 7) [dtc245200477] dang chay.` | ĐẠT |
| 2 | `GET http://localhost:5300/` | `200`, có MSSV | `200 {"service":"Notification.Api","student":"dtc245200477","status":"running"}` | ĐẠT |
| 3 | `POST /api/submissions` | `202 Processing` | `202 {"submissionId":47702,"status":"Processing",...}` | ĐẠT |
| 4 | `GET 5200/api/submissions/47701` | `200 Processing` | `200 {"submissionId":47701,"status":"Processing"}` | ĐẠT |
| 5 | `GET 5300/api/submissions/47701/notifications` | `200 Graded + score` | `200 {"submissionId":47701,"studentId":"dtc245200477","score":8,"status":"Graded",...}` | ĐẠT |
| 6 | `GET 5300/api/submissions/99999/notifications` | `404 Not Found` | `404` | ĐẠT |
| 7 | `GET 5200/api/submissions/99999` | `404 Not Found` | `404` | ĐẠT |
| 8 | `POST` JSON hỏng | `400 Bad Request` | `400` | ĐẠT |

![B6 - REST Client Ca 5](anh/B6.png)

---

## Phần 4 – Phá thử PT1–PT4

### PT1 – Phân biệt wildcard `*` và `#` với routing key 3 cấp (`order.created.v2`)

1. **Dự đoán trước khi chạy:** `order.*` chỉ khớp đúng 2 từ nên sẽ **không nhận** được `order.created.v2` (3 từ); còn `order.#` khớp 1 hoặc nhiều từ sau `order.` nên sẽ **nhận** được tin này.
2. **Ảnh chụp:**

![PT1 - order.* vs order.#](anh/PT1.png)

3. **Kết quả thật:**
   - Cửa sổ `order.*` không in dòng `Nhan:` nào.
   - Cửa sổ `order.#` in: `[dtc245200477] [16:45:03] Nhan: EVT-0477-b2c8a2 [order.created.v2] v1.0 - Su kien order.created.v2 #1`.
4. **Giải thích:** Trong Topic exchange của RabbitMQ, các từ trong routing key phân tách bởi dấu chấm `.`. Ký tự `*` chỉ khớp **đúng 1 từ**, còn `#` khớp **0 hoặc nhiều từ**. Vì `order.created.v2` có 3 từ nên chỉ khớp `order.#`, không khớp `order.*`.

---

### PT2 – Tắt `Notification.Api`, gửi 2 bài, bật lại `Notification.Api`

1. **Dự đoán trước khi chạy:** `Grading.Worker` vẫn chấm bình thường và không báo lỗi vì worker chỉ phát sự kiện lên exchange. Do `edusubmit.notifications.submission-graded` là hàng đợi **bền (durable)** đã được bind sẵn, 2 sự kiện sẽ nằm chờ trong hàng đợi khi `Notification.Api` tắt, và khi bật lại `Notification.Api` sẽ nhận và xử lý cả 2 sự kiện.
2. **Ảnh chụp:**

![PT2a - Queues Ready 2 Consumers 0](anh/PT2a.png)

![PT2b - Notification.Api bật lại nhận 2 sự kiện](anh/PT2b.png)

3. **Kết quả thật:**
   - Worker chấm xong `47701` và `47702`, phát `submission.graded` bình thường, không lỗi.
   - Tab Queues hiển thị `edusubmit.notifications.submission-graded` có `Ready: 2`, `Consumers: 0`.
   - Khi bật lại `Notification.Api`, dịch vụ ngay lập tức nhận cả 2 sự kiện (`submission 47701 score=8` và `submission 47702 score=8`).
4. **Giải thích:** Hàng đợi của `Notification.Api` khai báo với `durable: true, autoDelete: false` và đã bind vào `edusubmit.submission.events`, nên dù consumer tắt thì hàng đợi vẫn tồn tại để giữ tin (khác với P4-3 khi chưa có hàng đợi nào bind thì exchange sẽ làm mất tin).

---

### PT3 – Sửa sai routing key ở `Grading.Worker` thành `"submission.grade"`

1. **Dự đoán trước khi chạy:** Worker không báo lỗi khi phát vì `mandatory: false`, nhưng `Notification.Api` chỉ bind key `"submission.graded"` nên không nhận được sự kiện. Máy khách `Submission.RealtimeClient` sẽ chờ đủ 15 giây rồi báo quá thời gian.
2. **Ảnh chụp:**

![PT3 - Sai routingKey submission.grade](anh/PT3.png)

3. **Kết quả thật:**
   - Worker in bình thường: `[dtc245200477] [16:59:37] Da cham submission 47701: score=8. Da phat event submission.graded.` (không có lỗi).
   - Máy khách chờ 15 giây rồi in: `[dtc245200477] Qua thoi gian cho thong bao SubmissionGraded.`
4. **Giải thích:** Topic exchange đối chiếu chính xác routing key với binding key. `"submission.grade"` khác `"submission.graded"` nên exchange không chuyển tin vào hàng đợi của `Notification.Api` và bỏ tin đi (vì `mandatory: false`). Sau khi chụp ảnh đã khôi phục lại `MessagingNames.SubmissionGradedRoutingKey`.

---

### PT4 – Chống xử lý trùng (`Idempotency`) với `-- dup`

1. **Dự đoán trước khi chạy:**
   - Khi có khối `if (!processedIds.TryAdd(evt.EventId, 0))`: cùng một `EventId` gửi 2 lần thì lần 1 xử lý, lần 2 bị bỏ qua (`Bo qua trung lap`).
   - Khi comment bỏ khối đó: cả 2 lần đều bị xử lý như 2 sự kiện độc lập.
2. **Ảnh chụp:**

![PT4a - Có chống trùng](anh/PT4a.png)

![PT4b - Đã comment khối chống trùng](anh/PT4b.png)

3. **Kết quả thật:**
   - PT4a (có `TryAdd`): lần 1 `Nhan: EVT-0477-128ca8 ... (lan 1)`, lần 2 `Bo qua trung lap: EVT-0477-128ca8`.
   - PT4b (comment khối): in cả 2 dòng `Nhan:` cho cùng mã `EVT-0477-0bf85e` (`lan 1` và `lan 2 - TRUNG`).
4. **Giải thích:** RabbitMQ đảm bảo giao tin ít nhất một lần (*at-least-once*), nên bên nhận có thể nhận trùng khi mạng chập chờn hoặc crash trước lúc ack. Trong hệ thống thật, nếu không chống trùng với sự kiện `"đã thanh toán"`, khách hàng có thể bị trừ tiền hai lần hoặc xuất kho hai lần cho cùng một đơn hàng. Sau khi chụp ảnh đã bỏ comment để khôi phục kiểm tra trùng.

---

## Phần 5 – Bài tập mở rộng (BT1 & BT3)

### BT1 – `Analytics.Worker` (dịch vụ thứ ba độc lập)

- Thêm `SubmissionReceivedRoutingKey = "submission.received"`, `AnalyticsQueue = "edusubmit.analytics.submission-events"` và `SubmissionReceivedEvent` vào `EduSubmit.Contracts/Messages.cs`.
- `Submission.Api` phát thêm `submission.received` lên `edusubmit.submission.events` sau khi đẩy job.
- `Analytics.Worker` tạo hàng đợi bền riêng, bind cả `submission.received` và `submission.graded`, đếm số bài đã nhận và số bài đã chấm mà **không cần sửa `Grading.Worker` hay `Notification.Api`**.

![B7 - BT1 Analytics.Worker](anh/B7.png)

### BT3 – Ghi nhật ký thông báo (`notifications.jsonl`)

- `Notification.Api` ghi mỗi sự kiện nhận được thành một dòng JSON vào `notifications.jsonl` bằng `File.AppendAllTextAsync`. Nếu ghi tệp lỗi, gọi `BasicNackAsync(..., requeue: false)`.
- **Vì sao không để `requeue: true`?** Nếu lỗi mang tính bền vững (như thiếu quyền ghi tệp, đầy đĩa, hoặc dữ liệu hỏng), `requeue: true` sẽ đẩy tin quay lại đầu hàng đợi để xử lý lại ngay lập tức, tạo ra **vòng lặp vô tận (poison message)** làm nghẽn CPU/disk và chặn các tin hợp lệ phía sau.

### Thảo luận mở rộng (E6-5)

- Để `Submission.Api` cập nhật trạng thái `Processing` → `Graded` mà không để worker gọi HTTP tới API: cho `Submission.Api` đăng ký thêm một `BackgroundService` (consumer) với hàng đợi riêng bind vào `edusubmit.submission.events` (key `submission.graded`) để tự cập nhật `SubmissionStore` khi có sự kiện chấm xong.

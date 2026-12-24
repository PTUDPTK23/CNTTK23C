# Bài 7: Event-driven và Pub/Sub với RabbitMQ & SignalR

- **Họ tên:** Nguyễn Ngọc Chi
- **MSSV:** `dtc245200392` (4 số cuối: `0392`, mã bài nộp bắt đầu từ `39201`, RabbitMQ host: `rabbit@rmq-dtc245200392`)

---

## Cấu trúc thư mục
- `PubSubDemo/`: Demo cơ bản mô hình Pub/Sub với Topic Exchange `demo.events` và 3 hàng đợi riêng theo mẫu (`order.*`, `user.*`, `#`).
- `EventDrivenNotificationSystem/`: Hệ thống **EduSubmit 7.3** gồm 5 + 1 project: `EduSubmit.Contracts`, `Submission.Api` (`:5200`), `Grading.Worker`, `Notification.Api` (`:5300` + SignalR), `Submission.RealtimeClient` và `Analytics.Worker` (BT1).
- `anh/`: Ảnh minh chứng `B1.png` – `B7.png` và ảnh phá thử `PT1.png` – `PT4b.png`.

---

## 1. Minh chứng chạy thật (`B1` – `B7`)

### B1: RabbitMQ mang MSSV (`rabbit@rmq-dtc245200392`)
![B1](anh/B1.png)

### B2 & B3: `PubSubDemo` 4 cửa sổ (`order.*` nhận 3, `user.*` nhận 2, `#` nhận 5) & Bindings trên `demo.events`
![B2](anh/B2.png)
![B3](anh/B3.png)

### B4, B5 & B6: `EduSubmit 7.3` end-to-end với SignalR, tab Connections và `requests.http`
![B4](anh/B4.png)
![B5](anh/B5.png)
![B6](anh/B6.png)

---

## 2. Phá thử (`PT1` – `PT4`)

| # | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích vì sao | Ảnh minh chứng |
|---|---|---|---|---|---|
| **PT1** | Chạy `order.*` và `order.#`, phát sự kiện có routing key `order.created.v2` | `order.*` không nhận, chỉ `order.#` nhận | `order.*` không in gì; `order.#` nhận được `EVT-0392-... [order.created.v2]` | `order.created.v2` có 3 từ ngăn bằng dấu chấm. Ký tự `*` chỉ khớp **đúng 1 từ** sau `order.`, còn `#` khớp **0 hoặc nhiều từ** | ![PT1](anh/PT1.png) |
| **PT2** | Tắt `Notification.Api`, gửi ca 3 hai lần, kiểm tra hàng đợi; sau đó bật lại `Notification.Api` | Worker vẫn chấm và phát sự kiện, 2 sự kiện nằm chờ trong queue bền và được nhận bù khi bật lại | `Grading.Worker` không báo lỗi; `edusubmit.notifications.submission-graded` hiện `Ready = 2, Consumers = 0`. Khi bật lại `Notification.Api`, dịch vụ tự nhận bù cả 2 sự kiện | Hàng đợi thông báo khai báo `durable: true, autoDelete: false` nên vẫn giữ tin khi consumer tắt (khác P4-3 khi chưa có hàng đợi thì tin mất) | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| **PT3** | Sửa tạm `routingKey` ở `Grading.Worker` thành `"submission.grade"` (thiếu chữ `d`), chạy máy khách | Worker không báo lỗi, nhưng máy khách chờ mãi đến hết giờ | Worker vẫn phát lên exchange bình thường không lỗi; `Submission.RealtimeClient` chờ 15 giây rồi báo `Qua thoi gian cho thong bao SubmissionGraded.` | Exchange kiểu Topic chỉ chép tin sang hàng đợi khớp chính xác binding `submission.graded`; `submission.grade` không khớp nên bị bỏ qua thầm lặng (`mandatory: false`) | ![PT3](anh/PT3.png) |
| **PT4** | Phát `-- dup` (2 lần cùng `EventId`) khi **có** và khi **tạm comment** khối kiểm tra `processedIds.TryAdd(...)` | Có khối chống trùng chỉ xử lý 1 lần; bỏ khối chống trùng sẽ xử lý 2 lần | **PT4a:** Lần 1 `Nhan`, lần 2 `Bo qua trung lap`. **PT4b:** Cả 2 lần đều in `Nhan` cùng một `EventId` | RabbitMQ giao tin *at-least-once* nên có thể giao trùng; consumer phải tự lưu `EventId` để đảm bảo *idempotency*. Trong hệ thống thật, xử lý 2 lần sự kiện "đã thanh toán" sẽ gây trừ tiền/cộng đơn trùng lặp | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 3. Bài tập mở rộng (BT1 – `Analytics.Worker`)
- Đã thêm `SubmissionReceivedEvent` (`submission.received`) trong `EduSubmit.Contracts/Messages.cs` và phát từ `Submission.Api` sau khi đẩy job.
- Đã tạo project `Analytics.Worker` với hàng đợi bền riêng `edusubmit.analytics.submission-events`, bind cả `submission.received` và `submission.graded` mà **không sửa** `Grading.Worker` hay `Notification.Api`.

![B7](anh/B7.png)

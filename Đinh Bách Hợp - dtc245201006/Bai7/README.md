# Bài 7 – Event-driven và pub/sub với RabbitMQ

- Họ tên: Đinh Bách Hợp
- MSSV: dtc245201006

## Phá thử

Ghi **Dự đoán** trước khi chạy. Phần **Giải thích** viết bằng lời của mình.

### PT1 – `order.*` và `order.#` với routing key `order.created.v2`

- **Dự đoán:** Mình nghĩ cửa sổ `order.#` sẽ nhận được tin vì dấu `#` bắt được nhiều từ, còn cửa sổ `order.*` chắc sẽ không nhận được vì `order.created.v2` dài hơn 2 từ.
- **Kết quả thật:** Publisher phát `EVT-1006-5615e7` với `key=order.created.v2`. Cửa sổ `order.#` in dòng `Nhan: EVT-1006-5615e7 [order.created.v2] v1.0 - Su kien order.created.v2 #1`. Cửa sổ `order.*` không in gì.
- **Giải thích:** `order.created.v2` có 3 từ (ngăn cách bởi dấu chấm). Sau `"order."` còn 2 từ là `created` và `v2`, mà `*` chỉ khớp đúng 1 từ nên `order.*` không khớp và bỏ qua tin này. Còn `#` khớp được 0 hoặc nhiều từ nên `order.#` vẫn khớp bình thường với `order.created.v2`.

![PT1 – order.* và order.# với routing key order.created.v2](anh/PT1.png)

---

### PT2 – Tắt `Notification.Api` rồi nộp bài 2 lần

- **Dự đoán:** Khi tắt `Notification.Api`, `Grading.Worker` vẫn chấm bài bình thường và không bị lỗi vì nó chỉ phát sự kiện lên exchange. Do hàng đợi của `Notification.Api` đã tạo bền (`durable`) từ trước nên 2 sự kiện chắc vẫn nằm chờ trong queue chứ không bị mất, bật lại là sẽ nhận đủ.
- **Kết quả thật:** Sau khi nhấn `Ctrl+C` tắt `Notification.Api` (`Application is shutting down...`) và nộp bài 2 lần (`100601`, `100602`), `Grading.Worker` vẫn chấm cả 2 bài (`score=8`) và phát sự kiện bình thường, không báo lỗi. Trên trang quản trị RabbitMQ (tab **Queues**), hàng đợi `edusubmit.notifications.submission-graded` hiện `Consumers = 0`, `Ready = 2`, `Total = 2`. Khi bật lại `Notification.Api`, dịch vụ lập tức nhận và xử lý đủ cả 2 sự kiện đang chờ (`submission 100601` và `submission 100602`), hàng đợi về `Ready = 0`, `Unacked = 0`, `Consumers = 1`.
- **Giải thích:** Trong code của `Notification.Api`, hàng đợi `edusubmit.notifications.submission-graded` được khai báo với `durable: true`, `exclusive: false`, `autoDelete: false` và đã bind với routing key `submission.graded`. Vì thế dù dịch vụ tắt, hàng đợi vẫn tồn tại và RabbitMQ vẫn gom sự kiện vào đó chờ sẵn. Khi dịch vụ chạy lại thì tiêu thụ tiếp nên không mất tin. Điểm này khác hẳn với bước P4-3 (phát khi chưa từng có hàng đợi nào bind) — lúc đó exchange không tự giữ tin nên sự kiện bị mất luôn.

![PT2a – Tab Queues toàn màn hình khi Notification.Api tắt: Consumers = 0, Ready = 2](anh/PT2a.png)

![PT2b – Bật lại Notification.Api trên VS Code nhận đủ cả 2 sự kiện 100601 và 100602 cùng log Grading.Worker](anh/PT2b.png)

![PT2b (Queues) – Tab Queues toàn màn hình sau khi bật lại Notification.Api: Consumers = 1, Ready = 0, Unacked = 0](anh/PT2b_queues.png)

---

### PT3 – Worker phát sai routing key (`submission.grade`)

- **Dự đoán:** Sửa thiếu chữ `d` thì routing key không khớp với binding của `Notification.Api` nữa. Worker chắc vẫn chạy êm (không báo lỗi) vì publish với `mandatory: false`, còn máy khách sẽ ngồi chờ mãi tới khi hết giờ timeout.
- **Kết quả thật:** Sau khi sửa tạm ở `Grading.Worker/Program.cs` thành `routingKey: "submission.grade",` rồi chạy lại worker và máy khách (`Submission.RealtimeClient`), máy khách nộp `submission 100603` (`status=Processing`) và đăng ký theo dõi nhóm `submission:100603`. `Grading.Worker` vẫn chấm xong (`score=8`) và không hề báo lỗi (thậm chí dòng log trong console vẫn in cứng chữ `Da phat event submission.graded.`). Bên `Notification.Api` chỉ ghi nhận kết nối SignalR chứ không nhận được sự kiện chấm nào, còn máy khách chờ hết 15 giây thì in `Qua thoi gian cho thong bao SubmissionGraded.` *(Đã sửa lại `routingKey: MessagingNames.SubmissionGradedRoutingKey` ngay sau khi chụp ảnh.)*
- **Giải thích:** Topic exchange chỉ đẩy tin vào những hàng đợi có binding khớp với routing key. Ở đây worker phát `submission.grade` nhưng `Notification.Api` lại đang nghe `submission.graded`, nên không có hàng đợi nào khớp cả. Do `BasicPublishAsync` để `mandatory: false`, RabbitMQ sẽ âm thầm bỏ qua tin đó thay vì báo lỗi về cho worker. Đây là kiểu lỗi rất dễ sót vì log worker nhìn tưởng chạy thành công, chỉ đến khi client timeout mới biết tin bị rớt giữa chừng.

![PT3 – Sửa sai routingKey thành submission.grade trong Grading.Worker khiến máy khách timeout sau 15 giây](anh/PT3.png)

---

### PT4 – Bỏ đoạn chống xử lý trùng

- **Dự đoán:** Khi còn đoạn kiểm tra `processedIds`, phát `-- dup` thì tin thứ 2 sẽ bị nhận ra là trùng và bỏ qua (chỉ xử lý 1 lần). Khi comment đoạn đó đi, cả 2 tin cùng `EventId` đều sẽ được in `Nhan` và xử lý đủ 2 lần.
- **Kết quả thật:**
  - **Lần có khối chống trùng (`PT4a`):** Publisher phát 2 lần cùng `EventId` là `EVT-1006-247a85`. Cửa sổ `order.*` chỉ in dòng `Nhan` 1 lần (`Thanh toan don hang (lan 1)`), lần thứ 2 in `Bo qua trung lap: EVT-1006-247a85`.
  - **Lần đã comment khối (`PT4b`):** Sau khi comment bằng `//` cả khối `if (!processedIds.TryAdd(evt.EventId, 0)) { ... }` và phát `-- dup` (mã `EVT-1006-700268`), cửa sổ `order.*` in cả 2 dòng `Nhan` với cùng `EVT-1006-700268` (`Thanh toan don hang (lan 1)` và `Thanh toan don hang (lan 2 - TRUNG)`). *(Đã bỏ comment khôi phục khối chống trùng ngay sau khi chụp ảnh.)*
- **Giải thích:** RabbitMQ giao tin theo cơ chế _at-least-once_ (ít nhất một lần), nên khi mạng chập chờn hoặc consumer sập trước lúc gửi `ack`, một sự kiện hoàn toàn có thể bị gửi lại nhiều lần. Đoạn `processedIds.TryAdd(evt.EventId, 0)` giúp làm _idempotency_: nhớ mã sự kiện đã xử lý để bỏ qua tin trùng (nhưng vẫn phải `BasicAckAsync` để RabbitMQ xóa tin khỏi hàng đợi). Nếu bỏ đoạn này trong hệ thống thật, với các sự kiện như "đã thanh toán", việc xử lý 2 lần có thể gây trừ tiền hai lần, tạo đơn/hóa đơn trùng hoặc gửi thông báo lặp lại cho người dùng.

![PT4a – Còn khối chống trùng processedIds, tin lặp EVT-1006-247a85 bị bỏ qua](anh/PT4a.png)

![PT4b – Đã comment khối chống trùng, cùng mã EVT-1006-700268 bị xử lý 2 lần](anh/PT4b.png)

---

## Ảnh chạy đúng (B1 – B6)

| Ảnh | Nội dung |
| :--- | :--- |
| **B1** | ![B1 – RabbitMQ mang MSSV rmq-dtc245201006](anh/B1.png) |
| **B2** | ![B2 – PubSubDemo 4 cửa sổ: publisher, order.* (3), user.* (2), # (5)](anh/B2.png) |
| **B3** | ![B3 – Exchange demo.events và bảng Bindings 3 dòng](anh/B3.png) |
| **B4** | ![B4 – EduSubmit 7.3 chạy 4 cửa sổ end-to-end qua SignalR](anh/B4.png) |
| **B5** | ![B5 – Tab Connections trên RabbitMQ Management](anh/B5.png) |
| **B6** | ![B6 – Kiểm thử requests.http phản hồi ca 5 200 Graded](anh/B6.png) |

# Bài 7 – Event-driven & Pub/Sub với RabbitMQ

- **Sinh viên:** Nguyễn Đức Phúc
- **MSSV:** `dtc245200324`
- **Mã bài nộp bắt đầu:** `32401`

---

## 1. Bảng ảnh từng bước (B1–B6)

| Ảnh | Bước | Nội dung cần thấy | Ảnh chụp |
|---|---|---|---|
| B1 | Bước 0 – RabbitMQ | Lệnh `docker run --hostname rmq-dtc245200324` + trang Overview có `rabbit@rmq-dtc245200324` | ![B1](anh/B1.png) |
| B2 | PubSubDemo chạy | 4 cửa sổ: publisher + `order.*`, `user.*`, `#`; thấy `EVT-0324-...`, `[dtc245200324]` | ![B2](anh/B2.png) |
| B3 | Bindings | Exchanges → `demo.events` → bảng Bindings 3 dòng + `rabbit@rmq-dtc245200324` | ![B3](anh/B3.png) |
| B4 | EduSubmit 7.3 chạy | 4 cửa sổ, client in `SignalR: submission 32401 da cham xong` | ![B4](anh/B4.png) |
| B5 | Connections | Tab Connections có `Grading.Worker-dtc245200324`, `Notification.Api-dtc245200324` | ![B5](anh/B5.png) |
| B6 | requests.http | Ca 5: `200 Graded` (`32401`, `"studentId":"dtc245200324"`) | ![B6](anh/B6.png) |

---

## 2. Bảng phá thử (PT1–PT4)

| # | Thao tác | Dự đoán (TRƯỚC khi chạy) | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1 | PubSubDemo: thêm subscriber `order.#`, phát `order.created.v2` | `order.*` không nhận, `order.#` và `#` nhận | `order.*` không nhận; `order.#` và `#` đều nhận `order.created.v2` | `*` chỉ khớp đúng 1 từ giữa dấu chấm (`order.*` khớp khóa 2 cấp), còn `order.created.v2` có 3 cấp nên chỉ `#` (khớp 0 hoặc nhiều từ) mới nhận được. | ![PT1](anh/PT1.png) |
| PT2 | Tắt `Notification.Api`, nộp 2 bài (`32404`, `32405`), rồi bật lại | Sự kiện sẽ mất khi dịch vụ tắt | Tab Queues báo `Ready 2, Consumers 0`. Khi bật lại `Notification.Api` nhận đủ cả 2 sự kiện | Hàng đợi `edusubmit.notifications.submission-graded` khai báo `durable: true`, `autoDelete: false` nên vẫn tồn tại và giữ binding khi dịch vụ tắt; exchange tiếp tục đưa sự kiện vào chờ sẵn. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Worker gõ sai `routingKey: "submission.grade"`, chạy máy khách | Worker báo lỗi không tìm thấy hàng đợi | Worker vẫn in `Da phat`, không báo lỗi; client chờ 15s rồi báo `Qua thoi gian cho thong bao SubmissionGraded.` | Exchange không có binding nào khớp `submission.grade` nên bỏ qua sự kiện; vì `mandatory: false` nên publisher không nhận được lỗi (lỗi im lặng của EDA). | ![PT3](anh/PT3.png) |
| PT4 | PubSubDemo chế độ `dup`, có và không có khối `TryAdd` | Có `TryAdd` sẽ bỏ qua lần 2; bỏ `TryAdd` sẽ xử lý 2 lần | PT4a: lần 1 `Nhan`, lần 2 `Bo qua trung lap`. PT4b: xử lý và in cùng `EventId` 2 lần | RabbitMQ giao tin ít nhất một lần (*at-least-once*). Nếu không tự lưu `EventId` đã xử lý (idempotency), khi tin bị giao lại sẽ bị xử lý trùng (ví dụ trừ tiền 2 lần). | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 3. Ba câu giải thích

1. **Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP? Vẽ luồng với mã bài nộp thật (`32401`).**
   - **Yêu cầu (Request)** là mệnh lệnh ("hãy làm"), giao tiếp điểm–điểm, bên gửi phải biết URL/endpoint của bên nhận và thường chờ phản hồi. **Sự kiện (Event)** là sự thật đã xảy ra ở thì quá khứ (`SubmissionGraded`), giao tiếp một–nhiều, bên phát chỉ đẩy lên exchange kèm routing key mà không biết ai nhận.
   - `Grading.Worker` không gọi HTTP tới `Notification.Api` để giảm phụ thuộc: worker không cần biết `Notification.Api` chạy ở cổng nào hay có đang bật không; khi cần thêm dịch vụ mới (như `Analytics.Worker`), không phải sửa một dòng nào ở worker.
   - Luồng với mã bài `32401`:
     `RealtimeClient` $\xrightarrow{\text{POST :5200}}$ `Submission.Api` $\xrightarrow{\text{job 32401}}$ `queue edusubmit.grading.jobs` $\rightarrow$ `Grading.Worker` (chấm xong) $\xrightarrow{\text{submission.graded}}$ `exchange edusubmit.submission.events` $\rightarrow$ `queue edusubmit.notifications.submission-graded` $\rightarrow$ `Notification.Api` $\xrightarrow{\text{SignalR nhóm submission:32401}}$ `RealtimeClient`.

2. **Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.**
   - Trong Bài 7, mỗi subscriber có một hàng đợi riêng bind vào exchange để **mỗi bên nhận một bản sao** sự kiện độc lập, không tranh nhau. Ngược lại ở Bài 6, nhiều worker dùng **chung một hàng đợi** để **chia tải** (mỗi job chỉ giao cho đúng 1 worker).
   - Ở **B2**, khi phát 5 sự kiện, `order.*` nhận 3, `user.*` nhận 2 và `#` nhận đủ 5 (cùng `EventId` xuất hiện ở cả `order.*` và `#`). Ở **PT1**, khi phát `order.created.v2`, `order.#` và `#` đều nhận bản sao riêng, còn `order.*` không nhận.

3. **Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.**
   - Worker phải **phát sự kiện trước, ack job sau** để tránh mất kết quả: nếu worker sập giữa chừng sau khi phát nhưng chưa ack, RabbitMQ sẽ giao lại job cho worker khác chấm và phát lại (chấp nhận có thể trùng). Nếu ack trước rồi mới sập thì job bị xóa mất mà sự kiện chưa kịp phát.
   - Vì RabbitMQ giao ít nhất một lần (*at-least-once*), subscriber phải tự chống xử lý trùng (**idempotency**) bằng cách lưu `EventId` đã gặp (như dùng `ConcurrentDictionary` trong **PT4a**: lần 2 gặp lại `EventId` thì in `Bo qua trung lap` và vẫn ack để RabbitMQ xóa tin).

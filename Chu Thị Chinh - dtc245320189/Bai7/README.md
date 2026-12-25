# Bài 7: Event-driven và Pub/Sub với RabbitMQ

* **Sinh viên thực hiện:** dtc245320189
* **Môi trường:** .NET 10, RabbitMQ (Docker), VS Code, REST Client
* **Cấu trúc dự án:**
  * `PubSubDemo/`: Demo mô hình Publish/Subscribe với Topic Exchange, wildcard (`*`, `#`) và chống xử lý trùng lặp (Idempotency).
  * `EventDrivenNotificationSystem/`: Hệ thống EduSubmit 7.3 gồm `Submission.Api`, `Grading.Worker`, `Notification.Api` (SignalR) và `Submission.RealtimeClient`.

---

## Phần 2: Pub/Sub Demo (`PubSubDemo`)

### B1 – Chạy RabbitMQ trên Docker
![B1](anh/B1.png)

### B2 – Chạy Publisher & Subscribers theo routing key
![B2](anh/B2.png)

### B3 – Kiểm tra Exchanges / Queues / Connections trên RabbitMQ Management
![B3](anh/B3.png)

---

## Phần 3: Hệ thống EduSubmit 7.3 (`EventDrivenNotificationSystem`)

### B4 – Chạy toàn bộ 4 thành phần (Submission.Api, Notification.Api, Grading.Worker, RealtimeClient)
![B4](anh/B4.png)

### B5 – Kết nối của các service trên RabbitMQ Management
![B5](anh/B5.png)

### B6 – Kiểm thử API bằng `requests.http` (Ca 5 trả về `200 OK`, `status: Graded`)
![B6](anh/B6.png)

---

## Phần 4: Thử nghiệm phá thử (PT1 – PT4)

### PT1 – Phân biệt wildcard `*` và `#`
* **Dự đoán:** Khi phát sự kiện có routing key `order.created.v2` (gồm 3 từ), chỉ subscriber đăng ký `order.#` nhận được, còn subscriber đăng ký `order.*` sẽ không nhận được.
* **Kết quả thực tế:** Đúng như dự đoán. Ô `order.#` nhận được `EVT-0189-5d4212 [order.created.v2]`, ô `order.*` không nhận được tin nào.
* **Giải thích:** Trong Topic Exchange của RabbitMQ, ký tự `*` chỉ khớp chính xác **1 từ** sau `order.`, còn `#` khớp **0 hoặc nhiều từ**. Do `order.created.v2` có 2 từ sau `order.` nên chỉ khớp với `order.#`.

![PT1](anh/PT1.png)

---

### PT2 – Hàng đợi bền (`durable: true`) khi `Notification.Api` tắt
* **Dự đoán:** Khi tắt `Notification.Api` và nộp 2 bài liên tiếp, `Grading.Worker` vẫn chấm bài và phát sự kiện bình thường. Hai sự kiện sẽ nằm chờ trong hàng đợi bền `edusubmit.notifications.submission-graded` và được nhận bù ngay khi bật lại `Notification.Api`.
* **Kết quả thực tế:**
  * Lúc tắt `Notification.Api`: Tab **Queues** hiển thị hàng đợi `edusubmit.notifications.submission-graded` có `Ready = 2`, `Consumers = 0`.
  * Lúc bật lại `Notification.Api`: Service tự động nhận bù cả 2 sự kiện đang nằm chờ và xử lý đầy đủ.
* **Giải thích:** Nhờ khai báo queue với `durable: true` và message có `Persistent = true`, RabbitMQ lưu trữ sự kiện an toàn khi consumer tạm ngưng hoạt động, tránh mất mát dữ liệu.

![PT2a](anh/PT2a.png)
![PT2b](anh/PT2b.png)

---

### PT3 – Gõ sai `routingKey` ở `Grading.Worker`
* **Dự đoán:** Khi cố tình sửa `routingKey` từ `submission.graded` thành `submission.grade` (thiếu chữ `d`), worker vẫn phát tin không báo lỗi nhưng `Notification.Api` không nhận được, khiến client bị timeout.
* **Kết quả thực tế:** Worker vẫn chấm và in `Da phat event submission.graded`. Máy khách chờ đủ 15 giây rồi in `[dtc245320189] Qua thoi gian cho thong bao SubmissionGraded.`
* **Giải thích:** Publisher không biết ai là người nhận sự kiện. Khi routing key không khớp với bất kỳ binding nào trên exchange, RabbitMQ âm thầm loại bỏ message mà không trả lỗi về cho worker.

![PT3](anh/PT3.png)

---

### PT4 – Cơ chế chống xử lý trùng lặp (Idempotency)
* **Dự đoán:** Khi publisher phát 2 message trùng `EventId` (`dup`), nếu bật kiểm tra trùng thì lần 2 sẽ bị bỏ qua; nếu tắt kiểm tra thì cả 2 đều bị xử lý.
* **Kết quả thực tế:**
  * **Có chống trùng (`PT4a`):** Lần 1 in `Nhan: EVT-0189-...`, lần 2 in `Bo qua trung lap: EVT-0189-...`.
  * **Không chống trùng (`PT4b`):** Cùng một mã `EVT-0189-6835e0` bị in `Nhan:` 2 lần (`lan 1` và `lan 2 TRUNG`).
* **Giải thích:** Trong hệ thống hướng sự kiện (at-least-once delivery), message có thể bị gửi lặp. Subscriber cần lưu lại `EventId` đã xử lý để đảm bảo mỗi sự kiện chỉ thực thi logic nghiệp vụ một lần duy nhất.

![PT4a](anh/PT4a.png)
![PT4b](anh/PT4b.png)
# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Trương Thị Bích Ngọc
- **Mã sinh viên:** `dtc245200251`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Môi trường:** .NET 10, `RabbitMQ.Client 7.2.2`, `Microsoft.AspNetCore.SignalR.Client 10.0.15`, RabbitMQ `3.13.7` (Docker `rabbitmq:3-management`), VS Code + REST Client, PowerShell (Windows)

---

## 1. Dấu hiệu định danh MSSV `dtc245200251`

- **RabbitMQ Management:** `Cluster rabbit@rmq-dtc245200251` và node `rabbit@rmq-dtc245200251` (`B1`, `B3`, `B5`).
- **Tab Connections (`ClientProvidedName`):** `EventPublisher-dtc245200251`, `EventSubscriber-{pattern}-dtc245200251`, `Submission.Api-dtc245200251`, `Grading.Worker-dtc245200251`, `Notification.Api-dtc245200251`, `Analytics.Worker-dtc245200251`.
- **Mã sự kiện (`PubSubDemo`):** `EVT-0251-<6 ký tự ngẫu nhiên>` (4 số cuối MSSV là `0251`).
- **Mã bài nộp (`EduSubmit 7.3`):** `SubmissionIdBase = 0251 * 100 = 25100` → bài đầu tiên là `25101`, tiếp theo `25102`, `25103`, `25104`…
- **Tiền tố log:** mọi dòng log đều gắn `[dtc245200251]`.

---

## 2. Thứ tự chạy chương trình

1. **Bật RabbitMQ (Docker):**
   ```powershell
   docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200251 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
   ```
   Trang quản trị: `http://localhost:15672` (`guest` / `guest`).

2. **Phần 2 – `PubSubDemo`** (đứng trong `Bai7/PubSubDemo`):
   ```powershell
   dotnet build
   dotnet run --project src/EventSubscriber -- "order.*"
   dotnet run --project src/EventSubscriber -- "user.*"
   dotnet run --project src/EventSubscriber -- "#"
   dotnet run --project src/EventPublisher
   ```
   Chế độ bổ sung của `EventPublisher`: `-- dup`, `-- v2`, `-- order.created.v2`, `-- order.created 3`.

3. **Phần 3 & 5 – `EventDrivenNotificationSystem`** (đứng trong `Bai7/EventDrivenNotificationSystem`):
   ```powershell
   dotnet build
   dotnet run --project src/Submission.Api          # cổng 5200
   dotnet run --project src/Notification.Api        # cổng 5300
   dotnet run --project src/Grading.Worker
   dotnet run --project src/Analytics.Worker        # BT1
   dotnet run --project src/Submission.RealtimeClient
   ```
   Kiểm thử HTTP: mở [EventDrivenNotificationSystem/requests.http](EventDrivenNotificationSystem/requests.http) trong VS Code và bấm `Send Request` lần lượt từ ca 1 đến ca 9.

---

## 3. Bảng ảnh minh chứng từng bước (B1–B6)

| Ảnh | Bước | Nội dung kiểm tra | Minh chứng |
| --- | --- | --- | --- |
| B1 | Bước 0 – RabbitMQ | PowerShell chạy `docker run ... --hostname rmq-dtc245200251` và trang Overview hiển thị `rabbit@rmq-dtc245200251` | ![B1](anh/B1.jpg) |
| B2 | P6 – `PubSubDemo` | 4 cửa sổ terminal: Publisher phát 5 sự kiện (`EVT-0251-3f9160`, `c4666b`, `396143`, `2153ae`, `88ba2b`), `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 | ![B2](anh/B2.jpg) |
| B3 | P6 – Bindings | `Exchanges → demo.events → Bindings` có đủ 3 dòng (`demo.subscriber.hash` `#`, `demo.subscriber.order.star` `order.*`, `demo.subscriber.user.star` `user.*`), góc phải `rabbit@rmq-dtc245200251` | ![B3](anh/B3.jpg) |
| B4 | E8 – EduSubmit 7.3 | 4 cửa sổ terminal: `Submission.Api` nhận bài `25101`, `Grading.Worker` chấm `score=8` và phát `submission.graded`, `Notification.Api` đẩy SignalR nhóm `submission:25101`, `Submission.RealtimeClient` nhận sau ~2 giây (`16:26:49 → 16:26:51`) | ![B4](anh/B4.jpg) |
| B5 | E8 – Connections | Trang quản trị tab `Connections` hiển thị `Notification.Api-dtc245200251`, `Grading.Worker-dtc245200251` và `Cluster rabbit@rmq-dtc245200251` | ![B5](anh/B5.jpg) |
| B6 | E9 – `requests.http` | VS Code mở `requests.http` bên trái, phản hồi ca 5 bên phải: `HTTP/1.1 200 OK`, `submissionId: 25101`, `studentId: "dtc245200251"`, `score: 8`, `status: "Graded"` | ![B6](anh/B6.jpg) |

---

## 4. Bảng kiểm thử `requests.http` (E9)

| Ca | Yêu cầu | Mong đợi | Kết quả thực tế |
| --- | --- | --- | --- |
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `200 OK` – `Submission.Api (Bai 7) [dtc245200251] dang chay.` |
| 2 | `GET http://localhost:5300/` | `200`, có MSSV | `200 OK` – `{"service":"Notification.Api","student":"dtc245200251","status":"running"}` |
| 3 | `POST http://localhost:5200/api/submissions` | `202 Processing` | `202 Accepted` – `{"submissionId":25101,"status":"Processing","statusUrl":"/api/submissions/25101"}` |
| 4 | `GET http://localhost:5200/api/submissions/25101` | `200 Processing` | `200 OK` – `{"submissionId":25101,"status":"Processing"}` |
| 5 | `GET http://localhost:5300/api/submissions/25101/notifications` | `200 Graded` + điểm | `200 OK` – `{"submissionId":25101,"studentId":"dtc245200251","score":8,"status":"Graded","gradedAt":"2026-12-24T09:26:51.8621383+00:00"}` |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | `404` | `404 Not Found` |
| 7 | `GET http://localhost:5200/api/submissions/99999` | `404` | `404 Not Found` |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | `400` | `400 Bad Request` |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | `200`, có `connectionId` & 3 transport | `200 OK` – trả về `connectionId` và `WebSockets`, `ServerSentEvents`, `LongPolling` |

---

## 5. Bảng phá thử PT1–PT4

| Mã | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| **PT1** | Chạy `EventSubscriber` với `order.*` và `order.#`, sau đó phát `order.created.v2` | `order.*` không nhận vì `*` chỉ khớp đúng 1 từ sau `order.`, còn `order.#` sẽ nhận vì `#` khớp 0 hoặc nhiều từ | Publisher phát `EVT-0251-e16734` (`key=order.created.v2`, 164 byte) lúc `16:36:13`. Cửa sổ `order.*` không in gì; cửa sổ `order.#` nhận được `[16:36:13] Nhan: EVT-0251-e16734 [order.created.v2] v1.0 - Su kien order.created.v2 #1`. | Routing key `order.created.v2` gồm 3 từ ngăn bởi dấu chấm (`order`, `created`, `v2`). Trong Topic Exchange, `*` chỉ thay cho **đúng 1 từ** nên `order.*` không khớp; còn `#` thay cho **0 hoặc nhiều từ** nên `order.#` khớp và nhận được sự kiện. | ![PT1](anh/PT1.jpg) |
| **PT2** | Tắt `Notification.Api`, gửi ca 3 nhiều lần, xem tab `Queues`, rồi bật lại `Notification.Api` | Worker vẫn chấm bình thường không lỗi; các sự kiện `submission.graded` nằm chờ trong hàng đợi bền `edusubmit.notifications.submission-graded` với `Consumers: 0`; khi bật lại `Notification.Api` sẽ nhận bù hết các sự kiện đang chờ | Tắt `Notification.Api`, gửi 4 bài (`25101`–`25104`): `Grading.Worker` chấm xong không báo lỗi; tab `Queues` hiển thị `edusubmit.notifications.submission-graded` có `Ready: 4, Consumers: 0` (`PT2a`). Bật lại `Notification.Api` (`PT2b`): lập tức nhận đủ 4 sự kiện `25101`, `25102`, `25103`, `25104` (`score=8`). | Khác với bước P4 (phát khi chưa có hàng đợi/binding nên tin mất hẳn), ở đây `edusubmit.notifications.submission-graded` là hàng đợi **bền** (`durable: true`, `exclusive: false`, `autoDelete: false`) và đã bind sẵn vào exchange. Do đó khi `Notification.Api` tạm dừng, RabbitMQ vẫn giữ các sự kiện trong hàng đợi và giao lại khi dịch vụ hoạt động trở lại. | ![PT2a](anh/PT2a.jpg) ![PT2b](anh/PT2b.jpg) |
| **PT3** | Sửa tạm trong `Grading.Worker` thành `routingKey: "submission.grade"` (thiếu chữ `d`), chạy lại worker và chạy `Submission.RealtimeClient` | Worker vẫn chấm và không báo lỗi khi phát sự kiện, nhưng không có binding nào khớp `"submission.grade"` nên `Notification.Api` không nhận được, còn máy khách chờ hết 15 giây và báo quá thời gian | Worker chấm bài `25101` lúc `16:56:37` và in `Da cham submission 25101: score=8. Da phat event submission.graded.` mà không có lỗi. Máy khách nộp lúc `16:56:35` và sau 15 giây in `Qua thoi gian cho thong bao SubmissionGraded.`. Đã sửa lại đúng `MessagingNames.SubmissionGradedRoutingKey` sau khi chụp. | Do `mandatory: false`, khi phát lên exchange một routing key không khớp binding nào (`submission.grade` ≠ `submission.graded`), RabbitMQ lặng lẽ hủy bản tin mà không ném ngoại lệ về phía publisher. Vì vậy bắt buộc phải dùng hằng chung trong `EduSubmit.Contracts` để tránh gõ sai chuỗi tay. | ![PT3](anh/PT3.jpg) |
| **PT4** | Chạy `EventSubscriber` `order.*` khi có khối chống trùng `processedIds.TryAdd(...)` (`PT4a`), sau đó tạm comment khối chống trùng và chạy `-- dup` (`PT4b`) | Khi bật chống trùng, cùng một `EventId` gửi 2 lần chỉ xử lý 1 lần và lần 2 bỏ qua (vẫn ACK); khi tắt chống trùng, cùng một `EventId` sẽ bị xử lý cả 2 lần | `PT4a` (bật chống trùng): subscriber xử lý 1 lần duy nhất (`EVT-0251-da2954`). `PT4b` (comment khối `TryAdd`, chạy `-- dup`): publisher phát 2 lần `EVT-0251-91ba1b` (`order.paid`) lúc `17:13:55` và subscriber in `Nhan` cả 2 lần (`Thanh toan don hang (lan 1)` và `Thanh toan don hang (lan 2 - TRUNG)`). Đã bỏ comment để khôi phục chống trùng sau khi chụp. | RabbitMQ đảm bảo giao tin *ít nhất một lần* (at-least-once). Nếu bên nhận không kiểm tra trùng theo `EventId` (idempotency), trong hệ thống thực tế một sự kiện "đã thanh toán" bị giao lại có thể gây trừ tiền, cấp hàng hoặc cộng điểm hai lần. | ![PT4a](anh/PT4a.jpg) ![PT4b](anh/PT4b.jpg) |

---

## 6. Phần 5 – Bài tập (BT1, BT3 và thảo luận mở rộng)

### BT1 – `Analytics.Worker` (dịch vụ thứ ba đếm bài nhận & bài chấm)
- Thêm vào [Messages.cs](EventDrivenNotificationSystem/src/EduSubmit.Contracts/Messages.cs): `SubmissionReceivedRoutingKey = "submission.received"`, `AnalyticsQueue = "edusubmit.analytics.submission-events"`, và record `SubmissionReceivedEvent`.
- Cập nhật [Submission.Api/Program.cs](EventDrivenNotificationSystem/src/Submission.Api/Program.cs): sau khi đẩy job vào `edusubmit.grading.jobs`, phát thêm sự kiện `submission.received` lên exchange `edusubmit.submission.events` (không biết ai nhận). **Không sửa `Grading.Worker`**.
- Tạo project console [Analytics.Worker](EventDrivenNotificationSystem/src/Analytics.Worker/Program.cs): tạo hàng đợi bền riêng `edusubmit.analytics.submission-events`, bind cả `submission.received` và `submission.graded`, đặt `ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"`, đếm và in thống kê:
  ```text
  [dtc245200251] Analytics.Worker dang nghe submission.received + submission.graded
  [dtc245200251] [17:19:32] submission.received {"SubmissionId":25101,"AssignmentId":1,"StudentId":"dtc245200251","ReceivedAt":"2026-12-24T10:19:32.254309+00:00"}
  [dtc245200251] Thong ke: da nhan 1 bai, da cham 0 bai
  [dtc245200251] [17:19:34] submission.graded {"SubmissionId":25101,"AssignmentId":1,"StudentId":"dtc245200251","Score":8,"Status":"Graded","GradedAt":"2026-12-24T10:19:34.442068+00:00"}
  [dtc245200251] Thong ke: da nhan 1 bai, da cham 1 bai
  ```

### BT3 – Ghi nhật ký thông báo (`notifications.jsonl`)
- Trong [Notification.Api/Program.cs](EventDrivenNotificationSystem/src/Notification.Api/Program.cs), mỗi sự kiện `SubmissionGradedEvent` nhận được sẽ được ghi thêm một dòng JSON vào tệp `notifications.jsonl` bằng `File.AppendAllTextAsync`. Nếu xảy ra lỗi ghi tệp, dịch vụ log lỗi và gọi `BasicNackAsync(..., requeue: false)`.
- **Vì sao không để `requeue: true`?** Nếu đặt `requeue: true`, RabbitMQ sẽ lập tức đưa tin trở lại đầu hàng đợi và giao lại ngay. Khi lỗi I/O (thiếu quyền ghi, đầy ổ đĩa, tệp bị khóa) chưa được khắc phục, consumer sẽ lặp vô hạn chu trình *nhận → lỗi → requeue → nhận lại*, làm nghẽn toàn bộ hàng đợi và tốn tài nguyên CPU/log. Đặt `requeue: false` giúp thoát vòng lặp tin độc (và đẩy sang Dead Letter Exchange nếu hệ thống có cấu hình DLX).

### Gợi ý mở rộng – Cập nhật trạng thái `Processing` → `Graded` ở `Submission.Api` mà không để worker gọi API
- Cho `Submission.Api` chạy thêm một `BackgroundService` đóng vai trò **subscriber** thứ tư: tự khai báo một hàng đợi bền riêng (ví dụ `edusubmit.submissions.submission-graded`), bind vào exchange `edusubmit.submission.events` với routing key `submission.graded`. Khi nhận được `SubmissionGradedEvent`, `BackgroundService` cập nhật trạng thái trong `SubmissionStore` (hoặc CSDL) từ `"Processing"` sang `"Graded"` rồi ACK. Nhờ đó `Grading.Worker` vẫn hoàn toàn độc lập, không cần gọi HTTP ngược về `Submission.Api`.

---

## 7. Trả lời 3 câu hỏi giải thích

### Câu 1: Sự kiện (Event) khác yêu cầu/mệnh lệnh (Request/Command) thế nào? Vì sao `Grading.Worker` không gọi thẳng HTTP tới `Notification.Api`?
- **Yêu cầu / mệnh lệnh** hướng tới một đích cụ thể và ra lệnh làm một việc (ví dụ `POST /api/submissions` tới `Submission.Api` hay đẩy `GradingJobMessage` vào hàng đợi công việc `edusubmit.grading.jobs`).
- **Sự kiện** thông báo một **sự thật đã xảy ra** ở thì quá khứ (`order.created`, `submission.graded`) lên bảng tin (exchange). Bên phát chỉ mô tả dữ kiện kèm đầy đủ thông tin cần thiết mà không biết có bao nhiêu dịch vụ sẽ lắng nghe.
- Nếu `Grading.Worker` gọi thẳng HTTP tới `Notification.Api` (`localhost:5300`), hai dịch vụ bị gắn chặt (tight coupling): khi `Notification.Api` tắt để bảo trì hoặc đổi địa chỉ, worker bị lỗi hoặc làm mất thông báo; khi thêm dịch vụ mới như `Analytics.Worker` (BT1), ta buộc phải sửa lại code của worker. Nhờ pub/sub qua topic exchange `edusubmit.submission.events`, `Grading.Worker` không cần sửa dòng nào khi thêm `Analytics.Worker`, và `Notification.Api` có thể tạm dừng mà không mất dữ liệu (như đã kiểm chứng ở PT2).

### Câu 2: Vì sao mỗi subscriber tạo một hàng đợi riêng? So sánh với Bài 6 (nhiều worker dùng chung một hàng đợi)
- Ở **Bài 6 (Work Queue / Competing Consumers)**, nhiều worker đọc **chung một hàng đợi** (`edusubmit.grading.jobs`) để **chia việc**: mỗi bài nộp chỉ giao cho đúng 1 worker chấm, tránh chấm trùng.
- Ở **Bài 7 (Pub/Sub)**, mỗi subscriber tạo **hàng đợi riêng** và bind vào exchange để **nhận bản sao độc lập**: exchange sao chép mỗi sự kiện sang tất cả các hàng đợi có binding khớp mẫu. Minh chứng rõ nhất ở ảnh `B2.jpg`: `EventPublisher` chỉ phát 5 sự kiện nhưng 3 subscriber (`order.*`, `user.*`, `#`) nhận tổng cộng `3 + 2 + 5 = 10` bản tin, trong đó cùng một mã `EVT-0251-3f9160` xuất hiện ở cả `order.*` lẫn `#`.

### Câu 3: Vì sao worker phải phát sự kiện trước rồi mới ACK job? Với cơ chế giao tin ít nhất một lần (at-least-once) của RabbitMQ, bên nhận cần làm gì?
- Nếu **ACK trước rồi mới phát sự kiện**, khi worker sập ở giữa hai bước đó, job đã bị xóa khỏi `edusubmit.grading.jobs` còn sự kiện `submission.graded` chưa kịp phát → **mất kết quả vĩnh viễn**.
- Khi **phát sự kiện trước rồi mới ACK job**, nếu worker sập trước khi ACK, RabbitMQ sẽ giao lại job để chấm và phát lại → xấu nhất là gây **nhận trùng sự kiện**, nhưng **không bị mất kết quả**.
- Vì RabbitMQ giao tin *ít nhất một lần* (at-least-once), bên nhận (subscriber) bắt buộc phải thiết kế **chống xử lý trùng (idempotent)** theo `EventId` (như `ConcurrentDictionary` trong `EventSubscriber`, và trong thực tế cần lưu vào CSDL/Redis để không mất khi khởi động lại tiến trình). Khi gặp `EventId` đã xử lý, bên nhận bỏ qua bước nghiệp vụ nhưng **vẫn phải gọi `BasicAckAsync`** để RabbitMQ xóa tin khỏi hàng đợi.

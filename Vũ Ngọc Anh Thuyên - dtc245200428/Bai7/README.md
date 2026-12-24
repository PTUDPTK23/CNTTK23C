# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Vũ Ngọc Anh Thuyên
- **Mã sinh viên:** `dtc245200428`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Công nghệ:** C#, .NET 10 (`10.0.405`), `RabbitMQ.Client 7.2.2`, `Microsoft.AspNetCore.SignalR.Client 10.0.15`, RabbitMQ `3.13.7` (Erlang `26.2.5.16`), VS Code + REST Client (`humao.rest-client`), PowerShell (Windows)

> **Lưu ý môi trường:** Máy thực hành không cài Docker Desktop nên dùng RabbitMQ `3.13.7` + Erlang `26.2.5.16` cục bộ (thư mục dữ liệu riêng `%LOCALAPPDATA%\Bai7-RabbitMQ\data`) qua script [`bat-rabbitmq-local.ps1`](bat-rabbitmq-local.ps1) với `RABBITMQ_NODENAME=rabbit@rmq-dtc245200428` và `erl_inetrc` ánh xạ `127.0.0.1 -> rmq-dtc245200428`. Trên máy có Docker Desktop, có thể thay bằng lệnh:
> ```powershell
> docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200428 --rm -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management
> ```

## Thứ tự chạy chương trình

1. **Terminal 1 – RabbitMQ** (giữ mở suốt buổi): `.\bat-rabbitmq-local.ps1` (hoặc lệnh `docker run` ở trên). Trang quản trị: `http://localhost:15672` (`guest` / `guest`).
2. **Phần 2 – `PubSubDemo`** (chạy từ `Bai7/PubSubDemo`):
   - `dotnet run --project src/EventSubscriber -- "order.*"`
   - `dotnet run --project src/EventSubscriber -- "user.*"`
   - `dotnet run --project src/EventSubscriber -- "#"`
   - `dotnet run --project src/EventPublisher` (hoặc thêm `-- dup`, `-- v2`, `-- order.created.v2`)
3. **Phần 3 – `EventDrivenNotificationSystem`** (chạy từ `Bai7/EventDrivenNotificationSystem`):
   - `dotnet run --project src/Submission.Api` (cổng `5200`)
   - `dotnet run --project src/Notification.Api` (cổng `5300`)
   - `dotnet run --project src/Grading.Worker`
   - `dotnet run --project src/Submission.RealtimeClient`

## Bảng ảnh minh chứng từng bước

| Ảnh | Bước | Nội dung kiểm tra | Trạng thái |
| --- | --- | --- | --- |
| B1 | B0 – RabbitMQ | Node `rabbit@rmq-dtc245200428` tại Overview (góc phải & bảng Nodes) và terminal khởi động broker | ![B1](anh/B1.png) |
| B2 | P6 – PubSubDemo | 4 terminal: publisher phát 5 (`EVT-0428-31e887`, `d93d48`, `536783`, `b254c0`, `6a2b1f`), `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 | ![B2](anh/B2.png) |
| B3 | P6 – Bindings | `Exchanges -> demo.events -> Bindings` đủ 3 dòng (`#`, `order.*`, `user.*`), góc phải `Cluster rabbit@rmq-dtc245200428` | ![B3](anh/B3.png) |
| B4 | E8 – EduSubmit 7.3 | 4 terminal: API (`15:30:28`), Worker (`15:30:30`), Notification (`15:30:30`), Client nhận SignalR bài `42801`, `score=8` | ![B4](anh/B4.png) |
| B5 | E8 – Connections | `Grading.Worker-dtc245200428`, `Notification.Api-dtc245200428`, `Cluster rabbit@rmq-dtc245200428` | ![B5](anh/B5.png) |
| B6 | E9 – `requests.http` | Ca 5 trả `200 Graded`, `submissionId: 42801`, `studentId: "dtc245200428"`, `score: 8` | ![B6](anh/B6.png) |
| B6-phụ | E9 – Ca 4 (`Processing`) | `GET :5200/api/submissions/42801` vẫn trả `200 Processing` sau khi đã chấm | ![B6-phu](anh/B6-phu.png) |
| CD1 | Chạy đúng sau PT | Chạy lại luồng EduSubmit đầy đủ sau khi khôi phục phá thử: bài `42801` (`15:49:15 -> 15:49:17`, `score=8`) | ![CD1](anh/CD1.png) |
| B7 | BT1 – Analytics.Worker | Nghe `submission.received` và `submission.graded` (cộng điểm) | Chờ cập nhật |

## Bảng kiểm thử `requests.http` (E9)

| Ca | Yêu cầu | Mong đợi | Kết quả thực tế |
| --- | --- | --- | --- |
| 1 | `GET http://localhost:5200/` | `200`, có MSSV | `200 OK` — `Submission.Api (Bai 7) [dtc245200428] dang chay.` |
| 2 | `GET http://localhost:5300/` | `200`, có `"student":"dtc245200428"` | `200 OK` — `{"service":"Notification.Api","student":"dtc245200428","status":"running"}` |
| 3 | `POST http://localhost:5200/api/submissions` | `202 Processing` | `202 Accepted` — `{"submissionId":42802,"status":"Processing","statusUrl":"/api/submissions/42802"}` (lần chạy E8 trả `42801`) |
| 4 | `GET http://localhost:5200/api/submissions/42801` | `200 Processing` | `200 OK` — `{"submissionId":42801,"status":"Processing"}` |
| 5 | `GET http://localhost:5300/api/submissions/42801/notifications` | `200 Graded`, đúng ID & điểm | `200 OK` — `{"submissionId":42801,"studentId":"dtc245200428","score":8,"status":"Graded","gradedAt":"2026-12-24T08:30:30.876756+00:00"}` |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | `404` | `404 Not Found` |
| 7 | `GET http://localhost:5200/api/submissions/99999` | `404` | `404 Not Found` |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | `400` | `400 Bad Request` |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | `200`, có `connectionId` & 3 transport | `200 OK` — `connectionId: UwpUbt1vhO3Bair1mOCRAA`, `availableTransports`: WebSockets, ServerSentEvents, LongPolling |

## Bảng phá thử PT1–PT4

| Mã | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| PT1 | Thêm subscriber `order.#`, phát `order.created.v2` | Dự đoán: `order.*` không nhận vì khóa có 3 từ còn `*` chỉ khớp đúng 1 từ; `order.#` và `#` đều nhận vì `#` khớp 0 hoặc nhiều từ. | Publisher phát `EVT-0428-3b1452` (`key=order.created.v2`, 164 byte) lúc `15:12:59`. `order.*` không nhận; `order.#` và `#` đều nhận cùng `EVT-0428-3b1452` lúc `15:13:00`. | `order.created.v2` có 3 từ ngăn bởi dấu chấm (`order`, `created`, `v2`). Ký tự `*` chỉ khớp đúng **1 từ** nên `order.*` chỉ nhận khóa 2 cấp và bỏ lỡ sự kiện âm thầm; `#` khớp **0 hoặc nhiều từ** nên cả `order.#` và `#` đều nhận bản sao. | ![PT1](anh/PT1.png) |
| PT2 | Tắt `Notification.Api`, nộp 2 bài, chờ worker chấm, bật lại | Dự đoán: do hàng đợi `edusubmit.notifications.submission-graded` khai báo `durable: true, autoDelete: false`, 2 sự kiện sẽ nằm chờ (`Ready 2, Consumers 0`) khi `Notification.Api` tắt; bật lại sẽ nhận đủ cả 2 và `Ready` về `0`. | Tắt `Notification.Api`, gửi 2 bài `42803` (`15:39:34`) và `42804` (`15:39:37`). Worker vẫn chấm bình thường, không lỗi; `edusubmit.notifications.submission-graded` giữ `Ready: 2, Consumers: 0, Persistent: 2`. Bật lại `Notification.Api` lúc `15:42:17`: nhận đủ cả `42803` và `42804` (`score=8`), `Ready` về `0`, `Consumers: 1`. | Khác hoàn toàn bước P4 (phát khi **chưa có binding/queue** nên tin mất hẳn): ở đây `edusubmit.notifications.submission-graded` là hàng đợi **bền** (`durable: true`, `exclusive: false`, `autoDelete: false`) và đã bind trước, nên dù `Notification.Api` tắt, exchange vẫn chép sự kiện vào hàng đợi giữ chờ. Đây là cách pub/sub RabbitMQ tách được cả chiều **thời gian**. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Sửa tạm `routingKey` worker thành `"submission.grade"`, chạy client | Dự đoán: worker vẫn in `Da phat` không báo lỗi (do `mandatory: false` và chuỗi log viết cứng), nhưng không có binding nào khớp nên sự kiện bị bỏ và client hết giờ chờ 15 giây (`Qua thoi gian cho thong bao SubmissionGraded.`). | Worker chấm `42805` (`score=8`) lúc `15:45:03` và vẫn in `Da phat event submission.graded.` mà không báo lỗi. Client nộp `42805` lúc `15:45:01`, chờ đủ 15 giây và in `Qua thoi gian cho thong bao SubmissionGraded.`. `Notification.Api` không nhận được sự kiện. | Vì `mandatory: false`, khi không có binding nào khớp khóa `"submission.grade"` (khác `"submission.graded"`), RabbitMQ **lặng lẽ hủy** sự kiện và không báo lỗi cho worker. Chuỗi log in cứng trong worker còn gây hiểu nhầm rằng đã phát thành công. Cách phòng tránh: luôn dùng hằng chung `MessagingNames.SubmissionGradedRoutingKey`, không gõ chuỗi tay. | ![PT3](anh/PT3.png) |
| PT4 | Chạy `-- dup` khi có và không có khối `TryAdd` | Dự đoán: khi có `TryAdd`, tin lần 1 được xử lý và tin lần 2 trùng `EventId` bị bỏ qua (`Bo qua trung lap`) nhưng vẫn ACK; khi comment khối `TryAdd`, cả 2 tin trùng `EventId` đều bị xử lý. | PT4a (có `TryAdd`): phát 2 lần `EVT-0428-8b5fe4` lúc `15:09:52`, subscriber nhận 1 lần và in `Bo qua trung lap: EVT-0428-8b5fe4` lúc `15:09:53`. PT4b (đã bỏ `TryAdd`): phát 2 lần `EVT-0428-6fdd86` lúc `15:15:30`, subscriber xử lý **cả 2 lần** (`lan 1` và `lan 2 - TRUNG`). | RabbitMQ giao tin *ít nhất một lần* (at-least-once). Không có cơ chế idempotency (`TryAdd(EventId)`), hệ thống thanh toán có thể trừ tiền / cộng điểm / tạo đơn **hai lần** cho cùng một giao dịch khi ACK bị thất lạc hoặc consumer sập giữa chừng. Lưu ý `ConcurrentDictionary` trong RAM sẽ mất khi restart tiến trình; hệ thống thật cần lưu vào CSDL hoặc Redis có TTL. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

## Ba câu giải thích

*Sẽ hoàn thiện sau khi có đầy đủ số liệu thật từ B2, B4 và PT1–PT4.*

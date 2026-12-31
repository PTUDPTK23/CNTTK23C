# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

## Thông tin sinh viên
- **MSSV:** `dtc245340007`
- **4 chữ số cuối MSSV:** `0007`
- **RabbitMQ node name:** `rabbit@rmq-dtc245340007` (`http://localhost:15672`, `guest` / `guest`)
- **Mã sự kiện (PubSubDemo):** `EVT-0007-<6 ký tự ngẫu nhiên>`
- **Mã bài nộp (EduSubmit 7.3):** bắt đầu từ `701`, `702`, ... (`SubmissionIdBase = 700`)

## Cấu trúc thư mục
- `PubSubDemo/` – Phần 2 (3 project: `EventContracts`, `EventPublisher`, `EventSubscriber`), hoàn chỉnh tới Bước 7 (đủ chế độ `all`, `dup`, `v2`, routing key tùy ý + chống trùng bằng `ConcurrentDictionary`).
- `EventDrivenNotificationSystem/` – Phần 3 + Phần 5 (6 project: `EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Api`, `Submission.RealtimeClient`, và `Analytics.Worker` của BT1).
- `images/` – Ảnh chụp màn hình kiểm thử (nên đổi tên/chép sang `anh/` theo đúng tên `B1.png` ... `B7.png`, `PT1.png` ... `PT4b.png` khi nộp).

## Kết quả chạy kiểm thử (đã xác minh trên máy)

### EduSubmit 7.3 (`EventDrivenNotificationSystem`)
| Ca | Kiểm tra | Mong đợi | Thực tế | Đánh giá |
|---|---|---|---|---|
| 1 | `GET http://localhost:5200/` | 200, có MSSV | `Submission.Api (Bai 7) [dtc245340007] dang chay.` | ĐẠT |
| 2 | `GET http://localhost:5300/` | 200, có MSSV | `{"service":"Notification.Api","student":"dtc245340007","status":"running"}` | ĐẠT |
| 3 + SignalR | `Submission.RealtimeClient` nộp bài | 202 `Processing`, sau ~2s nhận SignalR `score=8` | `[17:06:20] Da nop submission 701, status=Processing` → `[17:06:22] SignalR: submission 701 da cham xong, score=8` | ĐẠT |
| 4 | `GET http://localhost:5200/api/submissions/701` | 200 `Processing` | `{"submissionId":701,"status":"Processing"}` | ĐẠT |
| 5 | `GET http://localhost:5300/api/submissions/701/notifications` | 200 `Graded` + `score` | `{"submissionId":701,"studentId":"dtc245340007","score":8,"status":"Graded","gradedAt":"..."}` | ĐẠT |
| 6 | `GET http://localhost:5300/api/submissions/99999/notifications` | 404 | `404 Not Found` | ĐẠT |
| 7 | `GET http://localhost:5200/api/submissions/99999` | 404 | `404 Not Found` | ĐẠT |
| 8 | `POST http://localhost:5200/api/submissions` (JSON hỏng) | 400 | `400 Bad Request` | ĐẠT |
| 9 | `POST http://localhost:5300/hubs/submissions/negotiate?negotiateVersion=1` | 200, có `connectionId` & 3 transport | 200 (`WebSockets`, `ServerSentEvents`, `LongPolling`) | ĐẠT |
| BT1 | `Analytics.Worker` nghe `submission.received` + `submission.graded` | Đếm đủ cả 2 loại sự kiện | Nhận `submission.received` (`701`) và `submission.graded` (`701`), in thống kê | ĐẠT |
| BT3 | `Notification.Api` ghi `notifications.jsonl` | Mỗi sự kiện là 1 dòng JSON | File `src/Notification.Api/notifications.jsonl` có đủ các dòng JSON | ĐẠT |

## Phá thử PT1–PT4
> Lưu ý: Kiểm tra lại phần giải thích bằng lời văn của em trước khi nộp.

| # | Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|---|
| **PT1** | Chạy subscriber `order.*` và `order.#`, phát `-- order.created.v2` | `order.*` không nhận, `order.#` nhận được | *(Điền/chụp ảnh `PT1.png` xác nhận)* | Routing key `order.created.v2` có 3 từ. Ký tự `*` chỉ khớp **đúng 1 từ** sau `order.`, nên `order.*` không khớp; còn `#` khớp **0 hoặc nhiều từ**, nên `order.#` khớp và nhận được tin. |
| **PT2** | Tắt `Notification.Api`, gửi ca 3 hai lần, xem tab Queues, rồi bật lại `Notification.Api` | Worker không lỗi; 2 sự kiện nằm chờ trong hàng đợi bền `edusubmit.notifications.submission-graded` (`Ready 2`, `Consumers 0`); bật lại thì nhận hết cả 2 | *(Điền/chụp ảnh `PT2a.png`, `PT2b.png`)* | Hàng đợi của `Notification.Api` khai báo `durable: true`, `autoDelete: false`, `exclusive: false` nên khi tắt dịch vụ hàng đợi vẫn tồn tại và giữ tin chờ. Khác với P4-3: khi chưa từng có hàng đợi/binding nào thì exchange không giữ tin nên tin bị mất hẳn. |
| **PT3** | Sửa tạm `Grading.Worker` thành `routingKey: "submission.grade"`, chạy lại worker + máy khách | Worker không báo lỗi nhưng máy khách hết giờ chờ SignalR (15s) | Submission `702` → máy khách in `Qua thoi gian cho thong bao SubmissionGraded.` (xem ảnh **PT3** bên dưới; đã sửa lại `MessagingNames.SubmissionGradedRoutingKey` sau khi test) | Publisher chỉ gửi vào exchange với `mandatory: false` và không biết ai nghe. Do routing key `submission.grade` không khớp binding `submission.graded`, RabbitMQ lặng lẽ bỏ tin nên `Notification.Api` không nhận được sự kiện. |
| **PT4** | Phát `-- dup` khi có và khi tạm comment khối `if (!processedIds.TryAdd(...))` | Có khối: in 1 lần `Nhan` và 1 lần `Bo qua trung lap`. Comment khối: in 2 lần `Nhan` cùng `EventId` | Có khối: lần 1 `Nhan: EVT-0007-f3aef5`, lần 2 `Bo qua trung lap: EVT-0007-f3aef5` (xem ảnh **PT4a** bên dưới). *(Cần comment khối và chụp lại **PT4b** vì ảnh `165748.png` vẫn chưa comment khối.)* | RabbitMQ đảm bảo giao tin *at-least-once*, nên cùng một `EventId` có thể đến 2 lần. Nếu không chống xử lý trùng (idempotency), sự kiện kiểu “đã thanh toán” có thể bị trừ tiền hoặc gửi thông báo hai lần. |

## Trả lời câu hỏi Phần 5

### BT3 – Vì sao lỗi ghi `notifications.jsonl` nên `BasicNackAsync(..., requeue: false)`?
Nếu để `requeue: true`, RabbitMQ sẽ đưa tin đó quay lại hàng đợi và giao lại ngay lập tức cho consumer; nếu nguyên nhân lỗi vẫn còn (ổ đĩa đầy, sai quyền ghi, đường dẫn lỗi...), tin sẽ lặp vô hạn (vòng lặp tin độc / poison message), chiếm CPU và nghẽn toàn bộ các sự kiện khác phía sau. Với `requeue: false`, tin lỗi bị loại khỏi vòng lặp (hoặc chuyển sang Dead-Letter Exchange nếu có cấu hình) để hệ thống tiếp tục xử lý ổn định.

### Gợi ý mở rộng E6-5 – Làm sao để `Submission.Api` đổi trạng thái `Processing` → `Graded` mà không để worker gọi API?
Cho `Submission.Api` đóng vai trò **một subscriber nữa** giống `Notification.Api`: thêm một `BackgroundService` khai báo **hàng đợi bền riêng** (ví dụ `edusubmit.submissions.submission-graded`), bind vào cùng exchange `edusubmit.submission.events` với routing key `submission.graded`, khi nhận được sự kiện thì cập nhật `SubmissionStore` từ `Processing` sang `Graded` (kèm điểm nếu cần). `Grading.Worker` hoàn toàn không cần sửa và không cần biết đến `Submission.Api`.

## Ảnh chụp minh chứng (`images/`)

### B1 – Docker chạy RabbitMQ & trang Overview mang MSSV (`P0-1`)
![B1 - RabbitMQ Overview rabbit@rmq-dtc245340007](<images/Ảnh chụp màn hình 2026-12-24 142356.png>)

### P0-2 – Tab Exchanges mặc định ban đầu
![P0-2 - RabbitMQ default exchanges](<images/Ảnh chụp màn hình 2026-12-24 142409.png>)

### Khởi tạo solution ban đầu (`Bai7`, `PubSubDemo`, `EventDrivenNotificationSystem`)
![Khoi tao solution ban dau](<images/Ảnh chụp màn hình 2026-12-24 143124.png>)

### P2 – Kiểm tra hợp đồng `EventContracts` & MSSV (`EVT-0007-7420f1`)
![P2 - EventPublisher kiem tra EventContracts va MSSV](<images/Ảnh chụp màn hình 2026-12-24 144542.png>)

### B3 – Exchange `demo.events` và 3 binding (`#`, `order.*`, `user.*`)
![B3 - Exchange demo.events bindings](<images/Ảnh chụp màn hình 2026-12-24 151617.png>)

### P5 / P6 – 3 subscriber đang lắng nghe *(chưa đủ B2: chưa chạy publisher)*
![P5-P6 - Ba EventSubscriber dang lang nghe](<images/Ảnh chụp màn hình 2026-12-24 152015.png>)

### B4 – EduSubmit 7.3 chạy 4 cửa sổ, SignalR nhận `submission 701, score=8`
![B4 - EduSubmit 7.3 end-to-end 4 cua so](<images/Ảnh chụp màn hình 2026-12-24 160731.png>)

### B5 – Tab Connections (`Notification.Api-dtc245340007`, `Grading.Worker-dtc245340007`)
![B5 - RabbitMQ Connections](<images/Ảnh chụp màn hình 2026-12-24 161130.png>)

### PT3 – Sửa sai routing key `submission.grade` → máy khách quá thời gian chờ
![PT3 - Sai routing key may khach timeout](<images/Ảnh chụp màn hình 2026-12-24 165040.png>)

### PT4a – Có khối chống trùng (`Nhan` 1 lần, `Bo qua trung lap` 1 lần)
![PT4a - Co chong trung lap](<images/Ảnh chụp màn hình 2026-12-24 165316.png>)

### PT4b *(cần chụp lại — ảnh này vẫn chưa comment khối chống trùng)*
![PT4b chua comment khoi chong trung](<images/Ảnh chụp màn hình 2026-12-24 165748.png>)

> Lưu ý: Trong ảnh trên, dòng `if (!processedIds.TryAdd(evt.EventId, 0))` ở `EventSubscriber/Program.cs` chưa được comment nên vẫn in `Bo qua trung lap`. Cần comment khối đó, chạy lại subscriber, phát `-- dup` để thấy 2 dòng `Nhan` cùng `EventId`, chụp lại ảnh `PT4b`, rồi bỏ comment.

### Danh sách ảnh còn thiếu / cần chụp lại
- **B2**: 4 cửa sổ PubSubDemo (`EventPublisher` + 3 subscriber `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5).
- **B6**: VS Code mở `requests.http` bên trái, kết quả phản hồi ca 5 (`200`, `"status":"Graded"`) bên phải.
- **B7** *(cộng điểm BT1)*: Cửa sổ `Analytics.Worker` in đủ `submission.received` và `submission.graded` với mã bài nộp `701`.
- **PT1**: 3 cửa sổ `EventPublisher -- order.created.v2`, `order.*` (không nhận), `order.#` (nhận).
- **PT2a / PT2b**: Tắt `Notification.Api`, gửi ca 3 hai lần → tab Queues hiện `Ready 2`, `Consumers 0` (`PT2a`); bật lại `Notification.Api` nhận đủ 2 tin (`PT2b`).
- **PT4b**: Chụp lại sau khi tạm comment khối `if (!processedIds.TryAdd(...))`.

## Gợi ý Commit (nếu cần nộp kèm lịch sử git ≥ 8 commit)
Hiện thư mục `C:\Code_demo\Bai7` chưa có `.git` riêng. Khi nộp git, nên chạy `git init` trong thư mục bài và commit theo Phụ lục 2 của tài liệu (`Bai7 - B0`, `P1..P7`, `E1..E9`, `PT`, `BT1/BT3`).

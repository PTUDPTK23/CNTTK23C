# Bài 7: Event-driven và Pub/Sub với RabbitMQ

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452` (4 số cuối: `0452`, mã bài nộp đầu tiên: `45201`)
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai7/`

```text
Bai7/
├── PubSubDemo/                       # Phần 2: topic exchange demo.events (order.*, user.*, #)
├── EventDrivenNotificationSystem/    # Phần 3 + Phần 5: EduSubmit 7.3 (5200 / 5300 / SignalR / Worker)
├── anh/                              # B1..B7, PT1, PT2a/b, PT3, PT4a/b
└── README.md
```

---

## 2. Lệnh chuẩn bị & chạy RabbitMQ (Bước 0)

```powershell
docker rm -f edusubmit-rabbitmq
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200452 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

- Trang quản trị: `http://localhost:15672` (`guest` / `guest`), node hiển thị: `rabbit@rmq-dtc245200452`.

---

## 3. Ảnh minh chứng (B1–B6)

| Ảnh | Nội dung theo hướng dẫn | Trạng thái |
| :--- | :--- | :--- |
| `anh/B1.png` | PowerShell/Terminal chạy `docker run ... --hostname rmq-dtc245200452` + Overview có `rabbit@rmq-dtc245200452` | Đã hoàn thành (`P0-1`, `P0-2` đạt) |
| `anh/B2.png` | 4 cửa sổ `PubSubDemo`: publisher + `order.*` (3) + `user.*` (2) + `#` (5) | Đã chụp (`EVT-0452-...`, `P6-1`..`P6-4` đạt) |
| `anh/B3.png` | Exchanges → `demo.events` → bảng Bindings 3 dòng + `rabbit@rmq-dtc245200452` | Đã chụp (`P6-5` đạt) |
| `anh/B4.png` | 4 cửa sổ `EduSubmit 7.3` in `SignalR: submission 45201 da cham xong, score=8` | Đã chụp (`E8-1`..`E8-2` đạt) |
| `anh/B5.png` | Tab Connections có `Grading.Worker-dtc245200452` và `Notification.Api-dtc245200452` | Đã chụp (`E8-3` đạt) |
| `anh/B6.png` | VS Code `requests.http` bên trái + phản hồi ca 5 (`200`, `"status":"Graded"`) bên phải | Đã chụp (`45201`, `score=8`, 8/8 ca đạt) |
| `anh/B7.png` | `Analytics.Worker` in đủ `submission.received` + `submission.graded` (BT1 cộng điểm) | Đã chụp (`45201`, `1 bài nhận / 1 bài chấm`) |

---

## 4. Phá thử PT1–PT4 (dự đoán trước khi chạy → kết quả thật → giải thích)

| Mã | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Tự giải thích vì sao | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | `PubSubDemo`: đang chạy `order.*`, bật thêm `order.#`, phát `-- order.created.v2` | Cửa sổ `order.#` sẽ nhận được tin còn `order.*` thì không, vì `order.created.v2` có 3 từ ngăn bằng dấu chấm (`*` chỉ khớp đúng 1 từ sau `order.`, còn `#` khớp 0 hoặc nhiều từ) | Đúng như dự đoán: `order.*` không in dòng nào; `order.#` nhận `[16:56:34] Nhan: EVT-0452-e48603 [order.created.v2] v1.0 - Su kien order.created.v2 #1` | Trong topic exchange, dấu chấm tách từ: `order.created.v2` có 3 từ (`order`, `created`, `v2`). Mẫu `order.*` bắt buộc đúng 2 từ nên không khớp; mẫu `order.#` cho phép theo sau `order.` là 0 hoặc nhiều từ nên khớp được | ![PT1](anh/PT1.png) |
| **PT2** | `EduSubmit`: `Ctrl+C` `Notification.Api`, gửi ca 3 hai lần, xem Queues rồi bật lại `Notification.Api` | Worker vẫn chấm bình thường không báo lỗi; 2 sự kiện sẽ nằm chờ trong hàng đợi bền `edusubmit.notifications.submission-graded` (`Ready=2, Consumers=0`); khi bật lại `Notification.Api` sẽ nhận và lưu đủ cả 2 sự kiện (khác P4-3 vì hàng đợi bền đã tồn tại sẵn) | Đúng như dự đoán: `Grading.Worker` chấm đủ `45201` và `45202` bình thường (`PT2a`); tab `Queues` hiện `edusubmit.notifications.submission-graded` với `Ready=2`, `Consumers=0`. Khi bật lại `Notification.Api` (`PT2b`), dịch vụ nhận ngay cả `45201` và `45202` (`score=8`) | `Notification.Api` tạo hàng đợi **bền** (`durable: true`, `autoDelete: false`) đã bind sẵn vào `edusubmit.submission.events`, nên dù tắt tiến trình, RabbitMQ vẫn giữ bản sao sự kiện trong hàng đợi để giao bù khi bật lại. Khác hoàn toàn `P4-3` (khi chưa ai tạo hàng đợi và bind thì sự kiện phát lên exchange bị mất hẳn) | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| **PT3** | `EduSubmit`: sửa tạm `Grading.Worker` thành `routingKey: "submission.grade"`, chạy lại worker + máy khách | Worker vẫn chấm và phát xong không báo lỗi gì (`mandatory: false`), nhưng `Notification.Api` chỉ bind đúng `submission.graded` nên không nhận được sự kiện; máy khách chờ hết 15 giây sẽ báo quá thời gian | Đúng như dự đoán: `Grading.Worker` vẫn in `Da cham submission 45201: score=8. Da phat event submission.graded.` không lỗi; `Notification.Api` im lặng; `Submission.RealtimeClient` chờ hết 15 giây rồi in `Qua thoi gian cho thong bao SubmissionGraded.` (sau khi chụp đã khôi phục lại `MessagingNames.SubmissionGradedRoutingKey`) | Vì worker phát với `mandatory: false`, RabbitMQ chỉ đơn giản bỏ qua tin khi không khớp bất kỳ binding nào thay vì trả lỗi cho bên phát. Kết quả chấm biến mất âm thầm cho tới khi hết thời gian chờ ở máy khách, nên tên routing key là hợp đồng bắt buộc hai bên phải dùng hằng chung trong `EduSubmit.Contracts` | ![PT3](anh/PT3.png) |
| **PT4** | `PubSubDemo`: chạy `order.*`, phát `-- dup`; sau đó comment khối `if (!processedIds.TryAdd(...))` rồi phát `-- dup` lần nữa | Lần 1 (có khối `TryAdd`): cùng 1 `EventId` chỉ in `Nhan` 1 lần và lần 2 in `Bo qua trung lap`. Lần 2 (đã comment khối): cùng `EventId` bị in `Nhan` 2 lần; trong thực tế sẽ gây trừ tiền/thanh toán trùng lặp | Đúng như dự đoán: ở `PT4a` (`TryAdd` bật), `EVT-0452-46e602` in `Nhan` lần 1 rồi `Bo qua trung lap` lần 2; ở `PT4b` (đã comment khối), `EVT-0452-a18a95` bị in `Nhan` cả `lan 1` lẫn `lan 2 - TRUNG` (sau khi chụp đã bỏ comment lại) | RabbitMQ đảm bảo giao ít nhất một lần (*at-least-once*), nên tin hoàn toàn có thể bị giao lặp khi mạng chập chờn hoặc worker sập trước khi ack. Nếu bên nhận không lưu mã `EventId` đã xử lý (idempotency), một sự kiện "đã thanh toán" có thể kích hoạt giao hàng/cộng điểm/trừ tiền hai lần | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 5. Trả lời câu hỏi mở rộng (E6-5)

- **Vì sao ở ca 4 (`GET /api/submissions/45201`), `Submission.Api` vẫn trả `"status": "Processing"` dù `Notification.Api` đã báo `"Graded"`?**
  - Vì `Grading.Worker` chỉ phát sự kiện `submission.graded` lên exchange `edusubmit.submission.events` và không gọi ngược lại `Submission.Api`. Trong Bài 7, mới chỉ có `Notification.Api` đăng ký nghe sự kiện đó.
- **Làm thế nào để `Submission.Api` tự đổi trạng thái `Processing -> Graded` mà không để worker gọi HTTP về API?**
  - `Submission.Api` tự đăng ký làm **một subscriber nữa** trên cùng exchange `edusubmit.submission.events`: tạo một **hàng đợi bền riêng** (ví dụ `edusubmit.submissions.submission-graded`), bind theo `submission.graded`, chạy một `BackgroundService` nghe hàng đợi đó và cập nhật `SubmissionStore` (hoặc CSDL dùng chung) từ `Processing` sang `Graded`. Nhờ vậy kiến trúc vẫn giữ nguyên tính tách rời (*decoupled*) hướng sự kiện: worker vẫn không cần biết `Submission.Api` tồn tại.

---

## 6. Phần 5 – Bài tập mở rộng (BT1 & BT3)

### BT1 – `Analytics.Worker` (dịch vụ thứ ba đếm bài nhận và bài chấm)
- `EduSubmit.Contracts/Messages.cs` bổ sung `SubmissionReceivedRoutingKey` (`"submission.received"`), `AnalyticsQueue` (`"edusubmit.analytics.submission-events"`) và `SubmissionReceivedEvent`.
- `Submission.Api` phát thêm `submission.received` lên exchange `edusubmit.submission.events` mà không biết ai sẽ nhận.
- `Analytics.Worker` khai báo hàng đợi bền riêng `edusubmit.analytics.submission-events`, bind cả `submission.received` và `submission.graded`, không chỉnh sửa `Grading.Worker` và `Notification.Api`.
- Kết quả chạy thật (`anh/B7.png`): `submission.received` tăng bộ đếm `da nhan 1 bai, da cham 0 bai` → `submission.graded` tăng bộ đếm `da nhan 1 bai, da cham 1 bai`.

![B7 - Analytics.Worker](anh/B7.png)

### BT3 – Ghi nhật ký thông báo (`notifications.jsonl`)
- `Notification.Api` ghi mỗi sự kiện `SubmissionGradedEvent` nhận được thành một dòng JSON vào tệp `notifications.jsonl` bằng `File.AppendAllTextAsync` (bảo vệ ghi đồng thời bằng `SemaphoreSlim`).
- Nếu ghi tệp bị lỗi (`catch`), hệ thống gọi `BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false)` rồi thoát hàm.
- **Vì sao không để `requeue: true` khi lỗi ghi tệp?**
  - Lỗi I/O cục bộ (đĩa đầy, thiếu quyền ghi, tệp bị khóa kéo dài hoặc đường dẫn hỏng) thường không tự biến mất sau vài mili-giây. Nếu đặt `requeue: true`, RabbitMQ sẽ đưa tin quay lại đầu hàng đợi và giao lại ngay lập tức cho cùng worker đó, tạo thành **vòng lặp vô hạn (*infinite redelivery loop*)** gây đầy log, nghẽn CPU/I/O và chặn các thông điệp hợp lệ phía sau. Dùng `requeue: false` giúp loại bỏ/đẩy sang Dead-Letter Queue (nếu có cấu hình DLX) để kiểm tra mà không làm treo hệ thống.

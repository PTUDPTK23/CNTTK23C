# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

**Dương Minh Quang** · DTC245200225 · CNTT K23C<br>
Phát triển ứng dụng phân tán – ICTU

## Dự đoán trước khi chạy

| Ca | Thao tác | Dự đoán |
|---|---|---|
| PT1 | Phát `order.created.v2` | Chỉ `order.#` và `#` nhận. |
| PT2 | Tắt Notification.Api sau khi đã đăng ký, nộp hai bài | Hai kết quả nằm trong hàng đợi đến khi API chạy lại. |
| PT3 | Đổi khóa thành `submission.grade` | Worker vẫn phát, máy khách hết thời gian chờ sau 15 giây. |
| PT4 | Phát hai lần cùng EventId | Bật kiểm tra trùng thì xử lý một lần, tắt đi thì xử lý hai lần. |

## Kết quả chạy ngày 24/12/2026

Môi trường chạy gồm .NET 10 và RabbitMQ 3.13.7 trên Windows, không dùng Docker. Ảnh lấy từ RabbitMQ Management và cửa sổ kiểm thử `kiemthu/run.py`. B6 dùng các yêu cầu trong `requests.http`.

| Bước | Kết quả | Ảnh |
|---|---|---|
| B1 | RabbitMQ chạy với tên `rabbit@rmq-dtc245200225`. | ![B1](anh/B1.png) ![Khởi động](anh/B1a.png) |
| B2 | Phát 5 tin. `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5. | ![B2](anh/B2.png) |
| B3 | Ba hàng đợi cùng đăng ký với topic exchange `demo.events`. | ![B3](anh/B3.png) ![Ba binding](anh/B3a.png) |
| B4 | Nộp bài 22501 lúc 15:59:52. Lúc 15:59:54, máy khách nhận 8 điểm qua SignalR. | ![B4](anh/B4.png) |
| B5 | Grading.Worker, Notification.Api và Analytics.Worker đều có MSSV trong tên kết nối. | ![B5](anh/B5.png) ![Kết nối](anh/B5a.png) |
| B6 | Cùng bài 22502, cổng 5200 trả `Processing`, cổng 5300 trả `Graded` và 8 điểm. | ![B6](anh/B6.png) |
| B7 | Với bài 22501, Analytics đếm được 1 bài đã nhận và 1 bài đã chấm. | ![B7](anh/B7.png) |
| CD1 | Subscriber cũ đọc được bản v2. Mở thêm một subscriber cùng mẫu thì gặp `RESOURCE_LOCKED`. | ![CD1](anh/CD1.png) |

## Kết quả phá thử

| Ca | Quan sát | Giải thích | Ảnh |
|---|---|---|---|
| PT1 | `order.#` và `#` nhận `EVT-0225-c8b9d0`, còn `order.*` không nhận. | Sau `order` còn hai từ là `created` và `v2`. Dấu `*` khớp đúng một từ. Dấu `#` khớp cả khi không có từ nào hoặc có nhiều từ. | ![PT1](anh/PT1.png) |
| PT2 | Khi tắt API, Ready = 2 và Consumers = 0. Bật lại, API nhận bài 22503 và 22504, Ready về 0. | Hàng đợi bền đã liên kết với exchange từ trước nên vẫn nhận tin khi API dừng. | ![PT2a](anh/PT2a.png) ![Hàng đợi](anh/PT2-Queues.png) ![PT2b](anh/PT2b.png) |
| PT3 | Nộp bài 22505 lúc 16:00:23. Worker phát lúc 16:00:25, máy khách ngừng chờ lúc 16:00:38. | Khóa thiếu chữ `d` nên không khớp `submission.graded`. Với `mandatory=false`, worker không được báo khi tin không đến hàng đợi nào. | ![PT3](anh/PT3.png) |
| PT4 | Bật `TryAdd` thì xử lý `EVT-0225-3508cf` một lần. Tắt đi thì xử lý `EVT-0225-845962` hai lần. | Mỗi lần chạy `dup` tạo một ID rồi gửi hai bản cùng ID. `TryAdd` trả về false ở lần thứ hai. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

## Câu hỏi

### 1. Yêu cầu và sự kiện khác nhau thế nào? Vì sao worker không gọi thẳng API thông báo?

Khi nộp bài 22501, máy khách yêu cầu hệ thống tiếp nhận bài và nhận phản hồi HTTP 202. Hai giây sau, sự kiện `submission.graded` báo bài đã được chấm 8 điểm. Worker chỉ cần phát kết quả một lần. Cả dịch vụ thông báo và thống kê đều nhận được mà worker không cần biết địa chỉ của từng dịch vụ.

```mermaid
flowchart TD
  C["Máy khách"] -->|"POST bài nộp"| A["Submission.Api · 5200"]
  A -->|"202 · mã 22501"| C
  A -->|"GradingJobMessage"| Q["edusubmit.grading.jobs"]
  Q --> W["Grading.Worker"]
  W -->|"submission.graded · 8 điểm"| X["edusubmit.submission.events"]
  A -->|"submission.received"| X
  X -->|"Hàng đợi thông báo"| N["Notification.Api · 5300"]
  X -->|"Hàng đợi thống kê"| T["Analytics.Worker"]
  N -->|"SignalR · nhóm submission:22501"| C
```

### 2. Vì sao mỗi subscriber cần một hàng đợi riêng?

Ở Bài 6, các worker dùng chung hàng đợi để chia việc. Mỗi lần giao, chỉ một worker nhận job. Ở Bài 7, mỗi hàng đợi khớp khóa đều nhận một bản sao. Vì vậy B2 có 5 lần phát nhưng 10 lượt nhận (3 + 2 + 5). Ở PT1, hai subscriber nhận cùng mã sự kiện.

### 3. Vì sao phát kết quả trước rồi mới ack job?

Nếu ack trước rồi worker dừng, RabbitMQ đã xóa job trong khi kết quả chưa được gửi. Nếu dừng sau khi phát nhưng trước khi ack, RabbitMQ có thể giao lại job. PT4 cho thấy kiểm tra EventId giúp tránh xử lý trùng. Danh sách ID trong RAM mất khi tắt chương trình nên muốn chống trùng qua nhiều lần chạy thì phải lưu ID vào cơ sở dữ liệu.

## Bài tập

**BT1 – Thống kê.** Analytics.Worker đếm mã bài riêng cho `submission.received` và `submission.graded`. Submission.Api phát thêm sự kiện nhận bài. Grading.Worker và Notification.Api giữ nguyên khi thêm thống kê. Kết quả ở B7.

**BT2 – Tắt dịch vụ thông báo.** Cả hai bài vẫn được chấm. Khi bật lại, Notification.Api đọc đủ hai kết quả đang chờ (PT2).

**BT3 – Ghi nhật ký.** Mỗi thông báo được ghi thành một dòng trong `notifications.jsonl`. Nếu ổ đĩa đầy, đưa tin trở lại hàng đợi ngay sẽ lặp lỗi. Vì vậy chương trình dùng `nack` với `requeue: false`. Tin bị từ chối sẽ mất nếu chưa cấu hình hàng đợi lưu lỗi.

![BT3](anh/BT3.png)

**BT4 – So sánh với REST.** Worker gọi `POST /notify` cho bài 22506 và nhận HTTP 200. Khi tắt Notification.Api, bài 22507 gặp lỗi kết nối. Với REST, muốn gửi điểm cho Analytics thì worker phải gọi thêm một địa chỉ. Với Pub/Sub, Analytics chỉ cần đăng ký nhận sự kiện chấm điểm đã có.

![BT4](anh/BT4.png)

## Cách chạy

Mở thư mục `Bai7` trong VS Code. Nếu dùng Docker, chạy `.\RabbitMQ.ps1` trong một terminal riêng. Nếu RabbitMQ đã chạy trên Windows, chuyển thẳng sang bước build. Trang quản trị ở [localhost:15672](http://localhost:15672).

```powershell
dotnet build PubSubDemo
dotnet build EventDrivenNotificationSystem
```

### PubSubDemo

Chạy mỗi lệnh ở một terminal. Đợi cả ba subscriber sẵn sàng rồi mới phát tin.

```powershell
dotnet run --no-build --project PubSubDemo/src/EventSubscriber -- "order.*"
dotnet run --no-build --project PubSubDemo/src/EventSubscriber -- "user.*"
dotnet run --no-build --project PubSubDemo/src/EventSubscriber -- "#"
dotnet run --no-build --project PubSubDemo/src/EventPublisher
```

- **PT1** mở thêm subscriber `"order.#"` rồi thêm `-- order.created.v2` vào lệnh publisher.
- **PT4** phát bằng `-- dup`. Dừng subscriber `order.*`, mở lại với `-- "order.*" --no-dedup` rồi phát lại.

### EduSubmit

Trong mỗi terminal, chạy `cd EventDrivenNotificationSystem` rồi chạy một lệnh dưới đây. Mở máy khách sau cùng.

```powershell
dotnet run --no-build --project src/Submission.Api
dotnet run --no-build --project src/Notification.Api
dotnet run --no-build --project src/Grading.Worker
dotnet run --no-build --project src/Analytics.Worker
dotnet run --no-build --project src/Submission.RealtimeClient
```

Mở `requests.http` bằng REST Client. Đặt `@id` theo mã trả về ở ca 3 và đợi khoảng 3 giây trước ca 5.

| Ca | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|---|
| HTTP | 200 | 200 | 202 | 200 | 200 | 404 | 404 | 400 | 200 |

Ca 4 vẫn trả `Processing` vì Submission.Api chỉ lưu trạng thái lúc nhận bài. Muốn cập nhật điểm ở đây, API có thể dùng hàng đợi riêng để nhận `submission.graded` và cập nhật theo mã bài.

- **PT2** tắt Notification.Api, gửi ca 3 hai lần, đợi 5 giây rồi mở lại API.
- **PT3** khởi động lại Grading.Worker với `-- --wrong-key` rồi chạy máy khách.
- **BT4** khởi động lại Notification.Api với `-- --EnableRestDemo=true` và Grading.Worker với `-- --rest`. Gửi bài khi API thông báo đang chạy rồi thử lại khi API đã tắt.

### Kiểm thử tự động

Trên Windows, dùng Python 3 có Tkinter và Pillow. Để trống cổng 5200, 5300 và dùng broker riêng `rabbit@rmq-dtc245200225` có hàng đợi rỗng. Sau khi build, chạy `python kiemthu/run.py demo edu` từ thư mục `Bai7`. Ảnh mới lưu vào `anh-chay-lai`. Để chụp thêm trang quản trị, cài Node.js, Playwright và Edge rồi đặt `$env:B7_BROWSER = "1"`.

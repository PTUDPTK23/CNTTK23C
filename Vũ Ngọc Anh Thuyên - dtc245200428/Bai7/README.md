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
| B6 | E9 – `requests.http` | Ca 5 trả `200 Graded`, đúng `submissionId`, `studentId`, `score` | Chờ cập nhật |
| CD1 | Chạy đúng sau PT | Chạy lại luồng EduSubmit đầy đủ sau khi khôi phục phá thử | Chờ cập nhật |
| B7 | BT1 – Analytics.Worker | Nghe `submission.received` và `submission.graded` (cộng điểm) | Chờ cập nhật |

## Bảng kiểm thử `requests.http` (E9)

*Sẽ cập nhật ở bước E9.*

## Bảng phá thử PT1–PT4

| Mã | Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích | Ảnh |
| --- | --- | --- | --- | --- | --- |
| PT1 | Thêm subscriber `order.#`, phát `order.created.v2` | Dự đoán: `order.*` không nhận vì khóa có 3 từ còn `*` chỉ khớp đúng 1 từ; `order.#` và `#` đều nhận vì `#` khớp 0 hoặc nhiều từ. | Publisher phát `EVT-0428-3b1452` (`key=order.created.v2`, 164 byte) lúc `15:12:59`. `order.*` không nhận; `order.#` và `#` đều nhận cùng `EVT-0428-3b1452` lúc `15:13:00`. | `order.created.v2` có 3 từ ngăn bởi dấu chấm (`order`, `created`, `v2`). Ký tự `*` chỉ khớp đúng **1 từ** nên `order.*` chỉ nhận khóa 2 cấp và bỏ lỡ sự kiện âm thầm; `#` khớp **0 hoặc nhiều từ** nên cả `order.#` và `#` đều nhận bản sao. | ![PT1](anh/PT1.png) |
| PT2 | Tắt `Notification.Api`, nộp 2 bài, chờ worker chấm, bật lại | *Sẽ ghi trước khi chạy ở PT2* | - | - | - |
| PT3 | Sửa tạm `routingKey` worker thành `"submission.grade"`, chạy client | *Sẽ ghi trước khi chạy ở PT3* | - | - | - |
| PT4 | Chạy `-- dup` khi có và không có khối `TryAdd` | Dự đoán: khi có `TryAdd`, tin lần 1 được xử lý và tin lần 2 trùng `EventId` bị bỏ qua (`Bo qua trung lap`) nhưng vẫn ACK; khi comment khối `TryAdd`, cả 2 tin trùng `EventId` đều bị xử lý. | PT4a (có `TryAdd`): phát 2 lần `EVT-0428-8b5fe4` lúc `15:09:52`, subscriber nhận 1 lần và in `Bo qua trung lap: EVT-0428-8b5fe4` lúc `15:09:53`. PT4b (đã bỏ `TryAdd`): phát 2 lần `EVT-0428-6fdd86` lúc `15:15:30`, subscriber xử lý **cả 2 lần** (`lan 1` và `lan 2 - TRUNG`). | RabbitMQ giao tin *ít nhất một lần* (at-least-once). Không có cơ chế idempotency (`TryAdd(EventId)`), hệ thống thanh toán có thể trừ tiền / cộng điểm / tạo đơn **hai lần** cho cùng một giao dịch khi ACK bị thất lạc hoặc consumer sập giữa chừng. Lưu ý `ConcurrentDictionary` trong RAM sẽ mất khi restart tiến trình; hệ thống thật cần lưu vào CSDL hoặc Redis có TTL. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

## Ba câu giải thích

*Sẽ hoàn thiện sau khi có đầy đủ số liệu thật từ B2, B4 và PT1–PT4.*

# Bài 7 – Hoàn thiện luồng hệ thống với Event-driven và Pub/Sub

**Họ tên:** `<điền họ tên>` · **MSSV:** `dtc245120051` · **4 số cuối:** `0051` · **Bài nộp đầu tiên:** `5101`

> Mã nguồn trong thư mục này đã được đặt sẵn MSSV `dtc245120051` ở cả hai solution.
> Máy tạo mã chưa có .NET SDK và Docker daemon đang tắt, nên phần **chạy thử + chụp ảnh B1–B7, PT1–PT4** em tự thực hiện trên máy của mình theo hướng dẫn bên dưới rồi đưa ảnh vào `Bai7/anh/`.

---

## 1. Cấu trúc nộp

```
Bai7/
├── PubSubDemo/                          # Mã nguồn 7.1 – 7.6 (topic exchange, wildcard, dup, version)
│   ├── PubSubDemo.sln
│   └── src/EventContracts, EventPublisher, EventSubscriber
├── EventDrivenNotificationSystem/       # Kiến trúc 7.3 – 5 project, 2 cổng HTTP, 1 job queue, 1 topic exchange
│   ├── EventDrivenNotificationSystem.sln
│   ├── requests.http                    # 8 ca kiểm thử (200, 202, 400, 404)
│   ├── src/EduSubmit.Contracts, Submission.Api (:5200), Grading.Worker,
│   │       Notification.Api (:5300), Submission.RealtimeClient
│   └── LoiGiai/Analytics.Worker         # BT1: nghe submission.received + submission.graded
├── anh/                                 # Ảnh chụp B1..B6, B7, PT1, PT2a/b, PT3, PT4a/b, CD1
└── README.md
```

**4 chỗ mang MSSV (không được trùng MSSV khác trong ảnh):**
1. Node broker: `rabbit@rmq-dtc245120051` (góc phải trang quản trị).
2. Tên kết nối: `EventPublisher-dtc245120051`, `EventSubscriber-dtc245120051`, `Submission.Api-dtc245120051`, `Grading.Worker-dtc245120051`, `Notification.Api-dtc245120051`.
3. Mã sự kiện `EVT-0051-xxxxxx` và `MessageId` của job/sự kiện.
4. Mã bài nộp `5101`, `5102`, ... (`4 số cuối × 100 + 1`) và mọi dòng log bắt đầu bằng `[dtc245120051]`.

Nếu đổi MSSV: sửa `StudentInfo.Mssv` trong **cả hai** `PubSubDemo/src/EventContracts/StudentInfo.cs` và `EventDrivenNotificationSystem/src/EduSubmit.Contracts/StudentInfo.cs`, rồi đổi `--hostname rmq-<MSSV>` trong lệnh docker.

---

## 2. Chuẩn bị (Bước 0)

Cài **.NET 8 SDK** và bật **Docker Desktop**, rồi chạy trong PowerShell:

```powershell
# Đã có container Bài 6 thì xóa trước
docker rm -f edusubmit-rabbitmq
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245120051 `
  --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Trang quản trị: http://localhost:15672 (`guest` / `guest`), góc phải trên phải hiện `rabbit@rmq-dtc245120051`.

**Chụp B1.png:** trình duyệt trang Overview (thấy `rabbit@rmq-dtc245120051`) + cửa sổ PowerShell đã chạy lệnh `docker run`, có đồng hồ trên thanh tác vụ.

---

## 3. PubSubDemo – 3 subscriber, wildcard, trùng lặp, phiên bản

Mở PowerShell tại `Bai7\PubSubDemo`:

```powershell
dotnet build
dotnet run --project src/EventSubscriber -- "order.*"   # cửa sổ 1
dotnet run --project src/EventSubscriber -- "user.*"    # cửa sổ 2
dotnet run --project src/EventSubscriber -- "#"         # cửa sổ 3
dotnet run --project src/EventPublisher                 # cửa sổ 4
```

5 sự kiện phát một lần: `order.*` nhận 3, `user.*` nhận 2, `#` nhận 5 (tổng 10), mọi dòng log có `[dtc245120051]` và `EVT-0051-...`.

**Chụp B2.png:** 4 cửa sổ trên cùng một màn hình, thấy `EVT-0051-...` ở cả publisher lẫn subscriber.

**Chụp B3.png:** http://localhost:15672 → **Exchanges → demo.events** (Type `topic`, Features `D`) → bảng **Bindings** có 3 dòng `order.*`, `user.*`, `#` + góc phải `rabbit@rmq-dtc245120051`. Tab **Queues** thấy 3 hàng đợi có `Excl` và `AD`, `Consumers = 1`; tắt `user.*` rồi F5 thấy hàng đợi `demo.subscriber.user.star` biến mất.

Các lệnh thí nghiệm khác:

```powershell
# PT1: khóa 3 cấp
dotnet run --project src/EventSubscriber -- "order.#"
dotnet run --project src/EventPublisher -- order.created.v2

# Phiên bản 2.0 (thêm trường Priority, subscriber v1 bỏ qua trường lạ)
dotnet run --project src/EventPublisher --v2

# PT4a: phát trùng EventId -> subscribers in "Bo qua trung lap: EVT-0051-..."
dotnet run --project src/EventPublisher --dup
# PT4b: xóa/kh comment khối TryAdd trong EventSubscriber/Program.cs,
#        hoặc chạy subscriber với -- "order.*" --no-dedup rồi chạy lại --dup

# Phát khi chưa có subscriber: 3 sự kiện biến mất, không ai báo lỗi
dotnet run --project src/EventPublisher -- order.created 3
```

---

## 4. EventDrivenNotificationSystem – khép vòng EduSubmit

Mở PowerShell tại `Bai7\EventDrivenNotificationSystem`:

```powershell
dotnet build
dotnet run --project src/Submission.Api            # cửa sổ 1 (:5200)
dotnet run --project src/Notification.Api          # cửa sổ 2 (:5300)
dotnet run --project src/Grading.Worker            # cửa sổ 3
dotnet run --project src/Submission.RealtimeClient # cửa sổ 4
```

Sau ~2 giây, cửa sổ 4 in `[dtc245120051] [HH:mm:ss] SignalR: submission 5101 da cham xong, score=...`.

**Chụp B4.png:** 4 cửa sổ trong một ảnh, client in `SignalR: submission 5101 da cham xong`, worker + Notification.Api cùng in mã `5101`, có đồng hồ.

**Chụp B5.png:** tab **Connections** thấy `Submission.Api-dtc245120051`, `Grading.Worker-dtc245120051`, `Notification.Api-dtc245120051` + góc phải `rabbit@rmq-dtc245120051`. Tab **Exchanges → edusubmit.submission.events** thấy binding `edusubmit.notifications.submission-graded ← submission.graded`; tab **Queues** thấy 2 hàng đợi `D` (`edusubmit.grading.jobs`, `edusubmit.notifications.submission-graded`).

**Chụp B6.png:** VS Code, trái `requests.http`, phải phản hồi ca 5 (`200 Graded`, `submissionId: 5101`, `student: "dtc245120051"`); đối chiếu ca 4 (`200 Processing`).

**Chụp CD1.png:** ảnh chạy đúng toàn hệ thống (có thể dùng lại B4 sau khi làm xong các ca phá thử và sửa code về đúng).

### PT2 – tắt Notification.Api
1. `Ctrl+C` cửa sổ `Notification.Api`.
2. Nộp 2 bài (chạy client 2 lần hoặc bấm request 3 hai lần trong `requests.http`).
3. Tab **Queues**: `edusubmit.notifications.submission-graded` có `Ready 2`, `Consumers 0` → **PT2a.png** (kèm cửa sổ worker đã "Da phat event").
4. Chạy lại `Notification.Api` → nhận đủ 2 sự kiện → **PT2b.png**.

### PT3 – gõ sai routing key
Trong `src/Grading.Worker/Program.cs`, đổi tạm:
```csharp
private const string RoutingKeyToPublish = "submission.grade"; // PT3: thiếu chữ d
```
Chạy lại worker + client: worker vẫn in `Da phat event submission.graded` (log "nói dối"), Notification.Api không có dòng `Nhan event`, client in `Qua thoi gian 15s...` → **PT3.png** (cả dòng code đã sửa + cửa sổ worker + client). **Sửa lại đúng hằng số sau khi chụp!**

### BT1 (cộng điểm) – Analytics.Worker
```powershell
dotnet run --project LoiGiai/Analytics.Worker
```
Chạy client 1 lần: Analytics in đủ 2 loại sự kiện (`submission.received` và `submission.graded`) với mã bài nộp theo MSSV (`5101`), dạng `Thong ke: da nhan 1 bai, da cham 1 bai` → **B7.png**. Số dòng sửa ở `Submission.Api`: +1 sự kiện `submission.received`; ở `Grading.Worker` và `Notification.Api`: **0**.

### BT3 / BT4 (tùy chọn)
- **BT3:** chạy Notification.Api với `$env:NOTIFICATIONS_JSONL="notifications.jsonl"` để ghi mỗi sự kiện 1 dòng JSONL; lỗi ghi tệp chỉ log và ack (không `requeue:true` → tránh lặp vô hạn, thực tế dùng dead-letter queue).
- **BT4:** thử thay worker bằng bản gọi `POST :5300/notify` trực tiếp rồi đối chiếu: thêm Analytics phải sửa worker, Notification tắt thì worker lỗi/mất kết quả, worker phụ thuộc trực tiếp vào Notification.Api.

---

## 5. Bảng ảnh bắt buộc (điền đường dẫn sau khi chụp)

| Ảnh | Bước | Phải thấy trong ảnh | Dấu hiệu chính chủ |
|---|---|---|---|
| B1 | Bước 0 – RabbitMQ | `docker run --hostname rmq-dtc245120051` + Overview | `rabbit@rmq-dtc245120051` |
| B2 | PubSubDemo 4 cửa sổ | publisher + `order.*`, `user.*`, `#` | `EVT-0051-...`, `[dtc245120051]` |
| B3 | Bindings | `demo.events` → 3 dòng binding | `rabbit@rmq-dtc245120051` |
| B4 | EduSubmit 7.3 chạy | 4 cửa sổ, client `SignalR: ... da cham xong` | bài `5101`, `[dtc245120051]` |
| B5 | Connections | `Grading.Worker-...`, `Notification.Api-...` | tên kết nối mang `dtc245120051` |
| B6 | `requests.http` | ca 5 `200 Graded`, ca 4 `Processing` | `5101` + `"student":"dtc245120051"` |
| B7 *(BT1)* | Analytics.Worker | 2 loại sự kiện, 1 dòng thống kê | mã bài `510x` theo MSSV |

![B1](anh/B1.png)
![B2](anh/B2.png)
![B3](anh/B3.png)
![B4](anh/B4.png)
![B5](anh/B5.png)
![B6](anh/B6.png)
![B7](anh/B7.png)

> Chụp `Win + Shift + S` cả cửa sổ / cả màn hình, PNG/JPG ≤ 1 MB, **không cắt mất thanh tác vụ có đồng hồ**, không chụp từ slide hay README.

---

## 6. Bảng 4 ca phá thử (dự đoán TRƯỚC → chạy → ảnh → giải thích)

| # | Thao tác | Dự đoán (ghi trước khi chạy) | Kết quả cần thấy | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1 | PubSubDemo: thêm `order.#`, phát `order.created.v2` | `order.*` **không** nhận vì `*` chỉ khớp đúng 1 từ; `order.#` và `#` nhận | Cửa sổ `order.*` và `user.*` không có dòng mới; `order.#` và `#` in `EVT-0051-... key=order.created.v2` | `#` khớp 0 hoặc nhiều từ. Đổi cấu trúc routing key có thể âm thầm cắt subscriber cũ, không lỗi, không cảnh báo | ![PT1](anh/PT1.png) |
| PT2 | Tắt Notification.Api, nộp 2 bài (`5103`, `5104`), bật lại | Sự kiện **không mất** vì hàng đợi bền vẫn tồn tại và vẫn được bind | `PT2a`: `edusubmit.notifications.submission-graded` `Ready 2`, `Consumers 0`; `PT2b`: bật lại nhận đủ 2 sự kiện | `durable: true`, `exclusive: false`, `autoDelete: false` → queue giữ tin khi dịch vụ tắt (khác PubSubDemo dùng hàng đợi tạm → mất) | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Worker đổi tạm `routingKey = "submission.grade"` | Không có binding khớp → `mandatory: false` bỏ tin, **không lỗi**; client hết 15s | Worker vẫn in `Da phat event submission.graded`, Notification.Api im lặng, client `Qua thoi gian 15s` | Exchange định tuyến theo binding, không có binding nào khớp `submission.grade` → tin biến mất. Phòng tránh: dùng hằng trong Contracts, không gõ chuỗi tay | ![PT3](anh/PT3.png) |
| PT4 | `--dup` có / không có khối `TryAdd(EventId)` | Có `TryAdd`: lần 2 bị bỏ qua; bỏ `TryAdd`: xử lý 2 lần | `PT4a`: `Bo qua trung lap: EVT-0051-...`; `PT4b`: in `Nhan` 2 lần cùng EventId | RabbitMQ giao **ít nhất một lần** (ack thất lạc, mất mạng, broker khởi động lại) → subscriber tự nhớ `EventId`; thực tế lưu CSDL/Redis có TTL | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 7. Ba câu giải thích (dẫn số liệu của chính em)

**1. Sự kiện khác yêu cầu thế nào? Vì sao Grading.Worker không gọi Notification.Api bằng HTTP? Vẽ luồng với mã bài nộp thật.**

Yêu cầu (*request*) là mệnh lệnh điểm–điểm, biết hỏi ai (URL/endpoint), chờ phản hồi, tên ở thì hiện tại (`POST /api/submissions`, `GradeSubmission`). Sự kiện (*event*) là sự thật **đã xảy ra**, phát một lần tới exchange theo routing key, bên phát không biết ai nghe, không chờ, tên ở thì quá khứ (`SubmissionGraded`).

Luồng thật của em (mã bài `5101`, `EVT-0051-xxxxxx`):
```
RealtimeClient --POST /api/submissions (:5200)--> Submission.Api
    -> tạo 5101 (Status = Processing) -> đưa job vào edusubmit.grading.jobs
    -> phát submission.received lên edusubmit.submission.events (cho BT1)
Grading.Worker <- lấy job, chấm ~2 giây ->
    -> BasicPublish(exchange: edusubmit.submission.events,
                    routingKey: submission.graded, EventId: EVT-0051-xxxxxx)
    -> BasicAck(job)
edusubmit.notifications.submission-graded (durable, bind submission.graded)
    -> Notification.Api (submission.graded) -> lưu -> SignalR nhóm submission:5101
    -> RealtimeClient: "SignalR: submission 5101 da cham xong, score=..." (~2 giây)
```
Worker không gọi HTTP vì nếu gọi thì nó phải biết địa chỉ Notification.Api, phải chờ/sửa mỗi khi thêm bên nhận (SMS, Analytics, Đạo văn) và lỗi khi Notification tắt. Với pub/sub, thêm bên nhận chỉ cần tạo hàng đợi riêng và bind → **0 dòng sửa ở worker** (B7/BT1 chứng minh). Điểm không quay về API: `GET :5200/api/submissions/5101` vẫn trả `Processing` (nhất quán cuối cùng), điểm đọc ở `GET :5300/api/submissions/5101/notifications` → `Graded`.

**2. Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.**

Bài 6 là *competing consumers*: nhiều worker **chung** `edusubmit.grading.jobs` → mỗi job chỉ được **một** worker lấy, mục đích là chia việc. Bài 7 là *pub/sub*: mỗi dịch vụ **riêng một hàng đợi** bind vào `demo.events` → RabbitMQ **sao chép** mỗi sự kiện tới từng hàng đợi khớp, mục đích là thông báo cho mọi bên quan tâm.

Dẫn chứng **B2**: 5 sự kiện phát một lần → `order.*` nhận 3 (`order.created`, `order.paid`, `order.shipped`), `user.*` nhận 2 (`user.registered`, `user.updated`), `#` nhận cả 5 → tổng 10 lượt nhận; nếu dùng chung hàng đợi thì 5 sự kiện chỉ được chia nhau đúng 5 lượt.

Dẫn chứng **PT1**: phát `order.created.v2` → `order.*` không nhận (khớp đúng 1 từ), `order.#` và `#` nhận. Routing key và mẫu bind quyết định "ai nghe được gì"; sai mẫu thì mất sự kiện mà không báo lỗi. Nếu bỏ `exclusive: true` và cho 2 cửa sổ cùng mẫu `order.*` dùng chung tên hàng đợi `demo.subscriber.order.star`, sẽ quay về Bài 6 (chia nhau sự kiện), thậm chí lỗi `405 RESOURCE_LOCKED` khi vẫn còn `exclusive`.

**3. Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.**

`publish → ack`: nếu tiến trình sập sau khi phát nhưng trước khi ack, job quay lại `edusubmit.grading.jobs`, được chấm và phát lại → **có thể trùng sự kiện**, nhưng **không mất kết quả**. Ngược lại `ack → publish`: sập giữa hai bước thì job đã bị xóa mà sự kiện chưa kịp phát → **mất kết quả** ("chấm rồi mà không ai biết"). Chọn "có thể trùng" rồi xử lý trùng ở bên nhận là hướng đúng (giải pháp đầy đủ về sau là transactional outbox).

Vì RabbitMQ chỉ đảm bảo *at-least-once* (ack thất lạc do mất mạng, consumer quá thời gian, broker khởi động lại), subscriber phải **idempotent**: nhớ `EventId` đã xử lý bằng `ConcurrentDictionary.TryAdd` rồi vẫn `BasicAck` (PT4a in `Bo qua trung lap: EVT-0051-...` thay vì gửi SignalR lần 2). Khi comment bỏ khối `TryAdd` (PT4b), cùng một `EVT-0051-...` bị xử lý **hai lần** → học sinh nhận trùng thông báo. `ConcurrentDictionary` chỉ nằm trong RAM; hệ thống thật lưu `EventId` vào CSDL/Redis có TTL. Notification.Api còn chống trùng ở `NotificationStore.Save` (`TryAdd` theo `SubmissionId`).

---

## 8. Git & Pull Request

Tối thiểu 8 commit theo bước, ảnh của bước nào commit cùng bước đó, **không commit `bin/` `obj/`** (đã có `.gitignore`):

```
Bai7 - B0: doi MSSV, chay RabbitMQ           (kèm B1.png)
Bai7 - B1: contract su kien + MSSV
Bai7 - B2: publisher                          (kèm B2.png, PT1.png, PT4a.png, PT4b.png)
Bai7 - B3: subscriber                         (kèm B3.png)
Bai7 - B4: worker phat su kien
Bai7 - B5: Notification.Api                   (kèm B5.png, PT2a.png, PT2b.png)
Bai7 - B6: client + requests.http             (kèm B4.png, B6.png, PT3.png, CD1.png)
Bai7 - BT1: Analytics.Worker                  (kèm B7.png)
Bai7 - README: bang anh, pha thu, giai thich
```

Tạo Pull Request tên: **`Bai7 - dtc245120051 - <Họ tên>`**.

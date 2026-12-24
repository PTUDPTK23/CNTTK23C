# Bài 7: Kiến trúc hướng sự kiện (Event-driven) và Pub/Sub với RabbitMQ

- **Sinh viên:** Hoàng Đức Việt
- **MSSV:** `dtc245200377`
- **Nhánh Git:** `bai7-dtc245200377`
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục

- `PubSubDemo/`: Solution `PubSubDemo.slnx` gồm 3 project (`EventContracts`, `EventPublisher`, `EventSubscriber`), minh họa topic exchange `demo.events`, routing key phân cấp, wildcard `*` / `#`, tương thích tiến (v2.0) và chống xử lý trùng lặp (`ConcurrentDictionary.TryAdd`).
- `EventDrivenNotificationSystem/`: Solution `EventDrivenNotificationSystem.slnx` gồm 6 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Api`, `Submission.RealtimeClient`, và `Analytics.Worker` cho BT1) cùng tệp `requests.http` (9 ca kiểm thử có `# Mong đợi:`).
- `anh/`: Bộ 13 ảnh minh chứng toàn màn hình (`B1.png`–`B7.png`, `PT1.png`, `PT2a.png`, `PT2b.png`, `PT3.png`, `PT4a.png`, `PT4b.png`) hiển thị rõ đồng hồ máy tính, dấu nhắc PowerShell và MSSV `dtc245200377` / `0377` / `377xx`.

---

## 2. Ảnh minh chứng từng bước (`B1`–`B7`)

| Bước | Nội dung | Dấu hiệu chính chủ | Ảnh |
|---|---|---|---|
| **B1** | Bật RabbitMQ container `edusubmit-rabbitmq` với hostname `rmq-dtc245200377` | `rabbit@rmq-dtc245200377` ở góc phải trên trang Overview | ![B1](anh/B1.png) |
| **B2** | `PubSubDemo` chạy 4 cửa sổ: `order.*` (nhận 3), `user.*` (nhận 2), `#` (nhận 5), `EventPublisher` (phát 5 sự kiện) | `[dtc245200377]` và mã sự kiện `EVT-0377-6440be`, `EVT-0377-298b51`, `EVT-0377-c79c20`, `EVT-0377-b477c6`, `EVT-0377-06e3e0` | ![B2](anh/B2.png) |
| **B3** | Trang quản trị `Exchanges -> demo.events -> Bindings` hiển thị đủ 3 hàng đợi bind theo `order.*`, `user.*`, `#` | `rabbit@rmq-dtc245200377` ở góc phải trên | ![B3](anh/B3.png) |
| **B4** | `EventDrivenNotificationSystem` chạy 4 cửa sổ: `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient` | Mã bài nộp `37701`, `[dtc245200377]`, client nhận `SignalR: submission 37701 da cham xong, score=8` | ![B4](anh/B4.png) |
| **B5** | Tab `Connections` trên RabbitMQ Management khi hệ thống đang chạy | `Grading.Worker-dtc245200377`, `Notification.Api-dtc245200377` và `rabbit@rmq-dtc245200377` | ![B5](anh/B5.png) |
| **B6** | Kiểm thử `requests.http` trong VS Code với REST Client (ca 1–9) | Ca 5 trả `200 OK` với `submissionId: 37701`, `"studentId": "dtc245200377"`, `"score": 8`, `"status": "Graded"` | ![B6](anh/B6.png) |
| **B7** | **BT1 (mở rộng):** `Analytics.Worker` nghe cả `submission.received` và `submission.graded` mà không sửa `Grading.Worker` hay `Notification.Api` | `[dtc245200377]` in thống kê `da nhan 1 bai, da cham 0 bai` → `da nhan 1 bai, da cham 1 bai` cho bài `37701` | ![B7](anh/B7.png) |

---

## 3. Bảng Phá thử (`PT1`–`PT4`)

| Ca | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1** | `PubSubDemo`: chạy `order.*`, `order.#` và phát `order.created.v2` | `order.*` sẽ **không nhận** vì `*` chỉ khớp đúng 1 từ sau `order.`, còn `order.#` sẽ **nhận** vì `#` khớp nhiều từ. | Lúc `15:28:26`, `EventPublisher` phát `EVT-0377-d343df key=order.created.v2 (164 byte)`. Cửa sổ `order.#` in `[dtc245200377] [15:28:26] Nhan: EVT-0377-d343df [order.created.v2] v1.0 - Su kien order.created.v2 #1`; cửa sổ `order.*` **không nhận** gì. | Trong topic exchange, dấu `.` tách các từ của routing key (`order.created.v2` gồm 3 từ). `*` chỉ khớp **đúng 1 từ** (2 cấp `order.<x>`), còn `#` khớp **0 hoặc nhiều từ** nên `order.#` khớp được `order.created.v2`. | ![PT1](anh/PT1.png) |
| **PT2** | Tắt `Notification.Api` (`Ctrl+C`), gửi `POST :5200/api/submissions` 2 lần, xem tab `Queues`, rồi bật lại `Notification.Api` | Vì `edusubmit.notifications.submission-graded` khai báo `durable: true, autoDelete: false`, 2 sự kiện vẫn nằm chờ trong hàng đợi và sẽ được xử lý đủ khi `Notification.Api` bật lại. | Gửi 2 bài `37703` và `37704`; `Grading.Worker` vẫn chấm xong bình thường. Trên tab `Queues` (`PT2a`), `edusubmit.notifications.submission-graded` hiển thị **`Ready = 2, Consumers = 0`**. Khi bật lại `Notification.Api` (`PT2b`), dịch vụ nhận đủ cả 2 sự kiện `37703` và `37704` (`score=3`). | Hàng đợi bền (`durable: true`, `autoDelete: false`) giữ nguyên binding với exchange `edusubmit.submission.events` và lưu trữ thông điệp trên broker ngay cả khi subscriber tắt, giúp tách rời hoàn toàn về thời gian giữa bên phát và bên nhận. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| **PT3** | Sửa tạm `Grading.Worker` thành `routingKey: "submission.grade"` (thiếu chữ `d`), chạy lại worker và `Submission.RealtimeClient` | `Grading.Worker` vẫn publish thành công (không báo lỗi vì `mandatory: false`), nhưng không có hàng đợi nào bind `"submission.grade"` nên sự kiện bị bỏ, client chờ hết 15 giây sẽ timeout. | Worker in `"Da phat event submission.graded."` (không có ngoại lệ), nhưng `Notification.Api` không nhận được sự kiện nào. Sau 15 giây, `Submission.RealtimeClient` in `[dtc245200377] Qua thoi gian cho thong bao SubmissionGraded.` *(Đã sửa lại đúng `MessagingNames.SubmissionGradedRoutingKey` ngay sau khi chụp ảnh.)* | Khi `mandatory: false`, nếu không có binding nào khớp routing key mà exchange nhận được, RabbitMQ âm thầm loại bỏ thông điệp và không báo lỗi cho publisher. Đây là nhược điểm khó lần lỗi của kiến trúc hướng sự kiện; cần dùng hằng số dùng chung trong `Contracts` thay vì gõ tay. | ![PT3](anh/PT3.png) |
| **PT4** | `PubSubDemo`: chạy `order.*`, phát chế độ `-- dup` khi **có** `TryAdd` (`PT4a`) và khi **tạm comment** khối `TryAdd` (`PT4b`) | Khi có `TryAdd`, lần 1 xử lý bình thường, lần 2 trùng `EventId` sẽ in `"Bo qua trung lap"` và vẫn ack. Khi bỏ `TryAdd`, subscriber xử lý cả 2 lần giống nhau. | `PT4a` (`15:30:00`): phát 2 lần `EVT-0377-3684f1`; subscriber in `Nhan: EVT-0377-3684f1` rồi `Bo qua trung lap: EVT-0377-3684f1`. `PT4b` (`15:33:28`–`15:33:29`): phát 2 lần `EVT-0377-bc42b0`; subscriber in `Nhan` cả `(lan 1)` và `(lan 2 - TRUNG)`. *(Đã bỏ comment khối `TryAdd` lại như cũ sau khi chụp.)* | RabbitMQ đảm bảo giao hàng ít nhất một lần (*at-least-once*), nên một sự kiện có thể tới subscriber hơn 1 lần. Subscriber phải lưu `EventId` đã xử lý để đảm bảo tính lũy đẳng (*idempotency*) và vẫn gọi `BasicAckAsync` cho bản trùng để broker xóa tin khỏi hàng đợi. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 4. Trả lời 3 câu giải thích trọng tâm

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP?

- **Sự kiện (Event) khác Yêu cầu (Request):**
  - **Yêu cầu** là một mệnh lệnh/đề nghị điểm-điểm hướng tới một dịch vụ cụ thể (ví dụ `POST /api/submissions` gửi tới `:5200` hoặc `GradingJobMessage` đẩy vào `edusubmit.grading.jobs` để yêu cầu chấm bài). Bên gửi biết rõ bên nhận và thường chờ kết quả hoặc biết địa chỉ đích.
  - **Sự kiện** là một **sự thật đã xảy ra** ở thì quá khứ (ví dụ `SubmissionGradedEvent` với routing key `submission.graded` cho bài `37701`, điểm `8`). Bên phát chỉ công bố sự kiện lên exchange `edusubmit.submission.events` theo kiểu *bắn và quên*, không biết và không phụ thuộc vào việc có bao nhiêu dịch vụ đang lắng nghe (0, 1 hay nhiều).
- **Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP:**
  - Nếu gọi HTTP trực tiếp (`POST http://localhost:5300/...`), `Grading.Worker` sẽ bị **ràng buộc chặt** vào địa chỉ và trạng thái sống/chết của `Notification.Api`: khi `Notification.Api` tắt (như ca `PT2`), worker sẽ gặp lỗi kết nối hoặc làm mất thông báo.
  - Khi thêm dịch vụ mới quan tâm đến kết quả chấm (như `Analytics.Worker` ở `BT1` hoặc dịch vụ chống đạo văn/gửi email), cách gọi HTTP buộc phải **sửa code của `Grading.Worker`**. Ngược lại, dùng RabbitMQ topic exchange giúp `Grading.Worker` giữ nguyên 0 dòng sửa khi mở rộng hệ thống.
- **Sơ đồ luồng thực tế với bài nộp `37701` (`B4.png`):**
```text
[Submission.RealtimeClient]
   │ 1. Kết nối SignalR (/hubs/submissions) tới Notification.Api (:5300)
   │ 2. POST http://localhost:5200/api/submissions  ──► [Submission.Api :5200]
   │◄── 202 Accepted (submissionId=37701, Processing)       │
   │ 3. WatchSubmission(37701)                              │ 4. BasicPublish (exchange="")
   │    -> vào nhóm "submission:37701"                      ▼
   │                                           [Queue: edusubmit.grading.jobs]
   │                                                        │ 5. Consume + chấm (2s -> score=8)
   │                                                        ▼
   │                                                [Grading.Worker]
   │                                                        │ 6. Publish "submission.graded"
   │                                                        ▼
   │                                       [Exchange: edusubmit.submission.events]
   │                                             │                     │
   │                        7a. Bind "submission.graded"         7b. Bind (BT1)
   │                                             ▼                     ▼
   │                [Queue: edusubmit.notifications.submission-graded]  [Analytics.Worker]
   │                                             │
   │                                             ▼
   │                                   [Notification.Api :5300]
   │ 8. SignalR SendAsync("SubmissionGraded", 37701, score=8)
   ◄─────────────────────────────────────────────┘
```

### Câu 2: Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả `B2` và `PT1`.

- Trong **Bài 6** (mô hình *Competing Consumers* trên hàng đợi công việc), nhiều worker cùng lắng nghe **một hàng đợi chung** (`edusubmit.grading.jobs`) để **chia việc**: mỗi thông điệp chỉ được giao cho **1 worker duy nhất** xử lý.
- Trong **Bài 7** (mô hình *Pub/Sub*), nhiều dịch vụ có chức năng khác nhau (ví dụ thông báo và thống kê) cùng quan tâm tới một sự kiện. Nếu dùng chung một hàng đợi thì các dịch vụ sẽ **tranh nhau lấy tin** và mỗi bên chỉ nhận được một phần dữ liệu. Vì vậy, **mỗi subscriber phải tạo một hàng đợi riêng** rồi bind vào topic exchange theo mẫu routing key mình quan tâm; RabbitMQ sẽ **sao chép** sự kiện tới tất cả các hàng đợi khớp mẫu.
- **Minh chứng thực nghiệm:**
  - Ở **`B2.png`** (`15:14:24`–`15:14:26`), `EventPublisher` phát 5 sự kiện (`EVT-0377-6440be` `order.created`, `EVT-0377-298b51` `order.paid`, `EVT-0377-c79c20` `order.shipped`, `EVT-0377-b477c6` `user.registered`, `EVT-0377-06e3e0` `user.updated`). Nhờ mỗi subscriber có hàng đợi riêng (`demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash`), `order.*` nhận đủ **3** sự kiện đơn hàng, `user.*` nhận đủ **2** sự kiện người dùng, còn `#` nhận bản sao của cả **5** sự kiện (cùng `EventId`).
  - Ở **`PT1.png`** (`15:28:26`), khi phát `EVT-0377-d343df` với routing key 3 cấp `order.created.v2`, hàng đợi của `order.#` khớp mẫu và nhận được sự kiện, trong khi hàng đợi của `order.*` không khớp nên không nhận.

### Câu 3: Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn `PT4`.

- **Vì sao `Grading.Worker` phải phát sự kiện `submission.graded` TRƯỚC rồi mới `BasicAckAsync` job SAU:**
  - Nếu làm ngược lại (*ack trước, phát sau*), khi worker vừa `BasicAckAsync` xong thì RabbitMQ đã xóa job `edusubmit.grading.jobs` khỏi hàng đợi; nếu tiến trình worker sập ngay trước lúc gọi `PublishGradedEventAsync`, công việc đã bị xóa nhưng sự kiện kết quả chưa bao giờ được phát — dẫn đến **mất kết quả vĩnh viễn**.
  - Khi **phát sự kiện trước, ack sau**, nếu worker sập ở giữa hai bước, RabbitMQ chưa nhận được ack nên sẽ giao lại job cho worker khác chấm lại và phát lại sự kiện. Nhờ vậy không bao giờ bị mất kết quả, chỉ đánh đổi bằng khả năng sự kiện bị phát trùng.
- **RabbitMQ giao "ít nhất một lần" (*at-least-once*) thì subscriber phải làm gì:**
  - Do cơ chế phát trước – ack sau hoặc sự cố mạng/mất ack, cùng một sự kiện (`EventId` giống nhau) có thể được giao tới subscriber nhiều hơn 1 lần. Do đó subscriber phải thiết kế xử lý **lũy đẳng (idempotent)** bằng cách lưu lại `EventId` đã xử lý; khi gặp lại `EventId` cũ thì bỏ qua bước nghiệp vụ nhưng **vẫn phải gọi `BasicAckAsync`** để broker xóa thông điệp khỏi hàng đợi.
- **Minh chứng từ `PT4`:**
  - Ở **`PT4a.png`** (`15:30:00`), khi `EventPublisher -- dup` phát 2 lần cùng `EVT-0377-3684f1` (`order.paid`), `EventSubscriber` dùng `ConcurrentDictionary.TryAdd` nên chỉ xử lý lần 1 và in `Bo qua trung lap: EVT-0377-3684f1` ở lần 2.
  - Ở **`PT4b.png`** (`15:33:28`–`15:33:29`), khi tạm bỏ khối kiểm tra `TryAdd`, cùng một mã `EVT-0377-bc42b0` bị xử lý **2 lần** (`(lan 1)` và `(lan 2 - TRUNG)`), minh họa rõ rủi ro nếu subscriber không chống trùng lặp.

---

## 5. Bài tập mở rộng BT1 (`Analytics.Worker`)

- Đã bổ sung `SubmissionReceivedEvent` (`submission.received`) được phát từ `Submission.Api` lên exchange `edusubmit.submission.events` và tạo mới project `Analytics.Worker` bind hàng đợi bền `edusubmit.analytics.submission-events` vào cả `submission.received` và `submission.graded`.
- `Grading.Worker` và `Notification.Api` giữ nguyên **0 dòng sửa**; khi nộp bài `37701`, `Analytics.Worker` nhận và thống kê chính xác `da nhan 1 bai, da cham 0 bai` → `da nhan 1 bai, da cham 1 bai` (xem ảnh `B7.png`).


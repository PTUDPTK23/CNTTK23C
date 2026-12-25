# Bài 7 – Event-driven và Pub/Sub với RabbitMQ (PI 7.2 – 7.3)

## 1. Thông tin sinh viên

- **Họ và tên:** Phàn Ngọc Anh
- **MSSV:** `dtc245200964`
- **Tên máy RabbitMQ:** `rabbit@rmq-dtc245200964`
- **Tiền tố mã sự kiện (PubSubDemo):** `EVT-0964-...`
- **Mã bài nộp (EduSubmit 7.3):** `96401`, `96402`, ...

Lệnh khởi chạy RabbitMQ:
```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200964 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

---

## 2. Ảnh minh chứng kết quả (B1 – B7)

| Mã ảnh | Nội dung | Tệp ảnh |
| :--- | :--- | :--- |
| **B1** | Docker chạy RabbitMQ `--hostname rmq-dtc245200964` + trang Overview có `rabbit@rmq-dtc245200964` | `anh/B1.png` |
| **B2** | PubSubDemo 4 cửa sổ: publisher + `order.*` (3) + `user.*` (2) + `#` (5), có `EVT-0964-...` và `[dtc245200964]` | `anh/B2.png` |
| **B3** | Trang quản trị RabbitMQ -> `Exchanges` -> `demo.events` -> `Bindings` 3 dòng + `rabbit@rmq-dtc245200964` | `anh/B3.png` |
| **B4** | EduSubmit 7.3 (4 cửa sổ): `Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient` nhận SignalR mã `96401` | `anh/B4.png` |
| **B5** | Tab `Connections` có `Grading.Worker-dtc245200964`, `Notification.Api-dtc245200964` và `rabbit@rmq-dtc245200964` | `anh/B5.png` |
| **B6** | VS Code: `requests.http` bên trái, kết quả ca 5 (`200 OK`, `"status": "Graded"`, `submissionId: 96401`) bên phải | `anh/B6.png` |
| **B7** | *(BT1 cộng điểm)* Cửa sổ `Analytics.Worker` in đủ `submission.received` và `submission.graded` kèm thống kê | `anh/B7.png` |

---

## 3. Kết quả phá thử (PT1 – PT4)

### PT1 – Khác biệt giữa wildcard `*` và `#` với routing key 3 cấp (`order.created.v2`)

- **Thao tác:** Chạy 2 subscriber trong `PubSubDemo` với mẫu `"order.*"` và `"order.#"`, sau đó phát sự kiện bằng `dotnet run --project src/EventPublisher -- order.created.v2`.
- **Ảnh minh chứng:** `anh/PT1.png`
- **Dự đoán trước khi chạy:** Chỉ cửa sổ `order.#` nhận được tin `order.created.v2`, còn cửa sổ `order.*` không nhận được.
- **Kết quả quan sát thực tế:**
  - Cửa sổ `EventPublisher` in đã phát `EVT-0964-... key=order.created.v2`.
  - Cửa sổ `order.#` in dòng `Nhan: EVT-0964-... [order.created.v2] v1.0 - Su kien order.created.v2 #1`.
  - Cửa sổ `order.*` không in thêm dòng nào.
- **Giải thích:** Routing key `order.created.v2` gồm **3 từ** ngăn cách bằng dấu chấm (`order`, `created`, `v2`). Trong topic exchange của RabbitMQ, ký tự `*` chỉ khớp **đúng 1 từ** sau `order.` (tức chỉ khớp các khóa 2 từ như `order.created`), còn `#` khớp **0 hoặc nhiều từ** nên khớp được cả `order.created.v2`.

---

### PT2 – Tắt `Notification.Api` khi hệ thống đang chấm bài (Hàng đợi bền)

- **Thao tác:** Nhấn `Ctrl+C` dừng `Notification.Api`, gửi ca 3 (`POST /api/submissions`) hai lần trong `requests.http`, quan sát `Grading.Worker` và tab `Queues` trên RabbitMQ (`PT2a.png`), sau đó bật lại `Notification.Api` (`PT2b.png`).
- **Ảnh minh chứng:** `anh/PT2a.png`, `anh/PT2b.png`
- **Dự đoán trước khi chạy:** `Grading.Worker` vẫn chấm bình thường và không báo lỗi; 2 sự kiện `submission.graded` nằm chờ trong hàng đợi `edusubmit.notifications.submission-graded` (`Ready = 2`, `Consumers = 0`); khi bật lại `Notification.Api`, dịch vụ nhận và xử lý nốt cả 2 sự kiện đó.
- **Kết quả quan sát thực tế:**
  - `Grading.Worker` chấm xong cả 2 bài và phát `submission.graded` bình thường, không phát sinh lỗi nào.
  - Trên tab `Queues`, hàng đợi `edusubmit.notifications.submission-graded` hiển thị `Ready = 2`, `Consumers = 0`.
  - Khi chạy lại `Notification.Api`, cửa sổ terminal lập tức nhận và xử lý cả 2 sự kiện còn tồn, đồng thời hàng đợi giảm về `Ready = 0`, `Consumers = 1`.
- **Giải thích:** Nhờ mô hình pub/sub tách rời (decoupling), `Grading.Worker` chỉ gửi sự kiện lên exchange mà không gọi trực tiếp `Notification.Api`, nên `Notification.Api` tắt cũng không làm gián đoạn quá trình chấm bài. Khác với ca `P4-3` (phát khi chưa có hàng đợi nào bind nên sự kiện mất hẳn), hàng đợi `edusubmit.notifications.submission-graded` đã được khai báo với `durable: true`, `autoDelete: false` và đã bind sẵn vào exchange, nên RabbitMQ giữ lại an toàn mọi sự kiện chờ `Notification.Api` hoạt động trở lại.

---

### PT3 – Gõ sai routing key (`"submission.grade"` thiếu chữ `d`) ở `Grading.Worker`

- **Thao tác:** Tạm sửa `routingKey` trong `Grading.Worker/Program.cs` thành `"submission.grade"`, khởi động lại worker, chạy `Submission.RealtimeClient`, sau đó hoàn trả code về `MessagingNames.SubmissionGradedRoutingKey`.
- **Ảnh minh chứng:** `anh/PT3.png`
- **Dự đoán trước khi chạy:** Worker vẫn chấm xong và không báo lỗi (vì `mandatory: false`), nhưng `Notification.Api` không nhận được sự kiện nào và máy khách `Submission.RealtimeClient` sẽ chờ hết 15 giây rồi báo quá thời gian.
- **Kết quả quan sát thực tế:**
  - `Grading.Worker` chấm xong bài và in log như bình thường, không hề báo ngoại lệ hay cảnh báo.
  - `Notification.Api` không nhận được sự kiện nào.
  - `Submission.RealtimeClient` chờ đủ 15 giây rồi in `[dtc245200964] Qua thoi gian cho thong bao SubmissionGraded.`
- **Giải thích:** Routing key là hợp đồng giữa bên phát và bên nhận. `Notification.Api` chỉ bind hàng đợi với khóa chính xác `submission.graded`, nên tin mang khóa `submission.grade` không khớp binding nào và bị exchange loại bỏ âm thầm (do `mandatory: false`). Đây là lý do thực tế luôn phải định nghĩa tên exchange và routing key thành hằng số dùng chung trong project `Contracts` thay vì gõ chuỗi thủ công.

---

### PT4 – Chống xử lý trùng lặp (Idempotency) với chế độ phát `dup`

- **Thao tác:** Trong `PubSubDemo`, chạy subscriber `"order.*"`, phát `dotnet run --project src/EventPublisher -- dup` (`PT4a.png`). Sau đó comment khối `if (!processedIds.TryAdd(...))` trong `EventSubscriber/Program.cs`, chạy lại subscriber và phát `dup` lần nữa (`PT4b.png`), rồi bỏ comment trả về ban đầu.
- **Ảnh minh chứng:** `anh/PT4a.png`, `anh/PT4b.png`
- **Dự đoán trước khi chạy:** Khi bật khối chống trùng, `EventId` đó chỉ xử lý 1 lần và lần 2 in `Bo qua trung lap`; khi tắt (comment) khối chống trùng, cùng một `EventId` sẽ bị xử lý 2 lần.
- **Kết quả quan sát thực tế:**
  - Lần 1 (có khối chống trùng): In 1 dòng `Nhan: EVT-0964-... [order.paid] v1.0 - Thanh toan don hang (lan 1)` và 1 dòng `Bo qua trung lap: EVT-0964-...` cùng mã.
  - Lần 2 (đã comment khối chống trùng): Cả 2 tin có cùng `EventId` đều in `Nhan:` và được xử lý cả hai lần.
- **Giải thích:** RabbitMQ đảm bảo cơ chế giao tin ít nhất một lần (*at-least-once delivery*), nghĩa là khi mạng gián đoạn hoặc consumer sập trước lúc gửi `ack`, cùng một sự kiện có thể được giao lại. Trong hệ thống thực tế, nếu xử lý hai lần một sự kiện như "đã thanh toán" (`order.paid`) mà không kiểm tra trùng theo `EventId`, hệ thống có thể trừ tiền khách hàng hai lần, tạo trùng hóa đơn hoặc xuất kho hai lần. Khi bỏ qua tin trùng, subscriber vẫn phải gọi `BasicAckAsync` để RabbitMQ xóa tin khỏi hàng đợi thay vì gửi lại mãi.

---

## 4. Bài tập mở rộng (BT1, BT3 & Thảo luận)

### BT1 – Dịch vụ thứ ba `Analytics.Worker`
- Đã thêm hằng `SubmissionReceivedRoutingKey`, `AnalyticsQueue` và record `SubmissionReceivedEvent` vào `EduSubmit.Contracts/Messages.cs`.
- Đã bổ sung phát sự kiện `submission.received` trong `Submission.Api` lên exchange `edusubmit.submission.events` (không sửa `Grading.Worker` và `Notification.Api`).
- Đã tạo project `src/Analytics.Worker` lắng nghe cả hai sự kiện `submission.received` và `submission.graded` trên hàng đợi bền riêng `edusubmit.analytics.submission-events`, thống kê số bài đã nhận và số bài đã chấm theo thời gian thực.

### BT3 – Ghi nhật ký thông báo `notifications.jsonl`
- Trong `Notification.Api`, mỗi sự kiện `SubmissionGradedEvent` nhận được được ghi thêm một dòng JSON vào tệp `notifications.jsonl` bằng `File.AppendAllTextAsync`.
- Nếu ghi tệp gặp lỗi, subscriber gọi `BasicNackAsync(..., requeue: false)` thay vì `requeue: true`.
- **Giải thích vì sao không để `requeue: true`:** Nếu nguyên nhân lỗi là lỗi cố định (hết dung lượng đĩa, thiếu quyền ghi tệp, đường dẫn bị khóa...), việc đẩy tin ngược lại đầu hàng đợi (`requeue: true`) sẽ khiến RabbitMQ giao lại ngay lập tức tin đó vô hạn lần, tạo thành vòng lặp tin độc (*poison message loop*) làm ngốn CPU/I/O và chặn các tin hợp lệ khác. Trong hệ thống thật, nên đẩy tin lỗi sang Dead Letter Exchange (DLX) / Dead Letter Queue để kiểm tra sau.

### Câu hỏi thảo luận – Cập nhật trạng thái `Processing` -> `Graded` tại `Submission.Api` mà worker không gọi API
- Giữ nguyên nguyên tắc event-driven: `Grading.Worker` vẫn chỉ phát sự kiện `submission.graded` lên exchange `edusubmit.submission.events`, không gọi HTTP/gRPC tới `Submission.Api`.
- Tại `Submission.Api`, đăng ký thêm một `BackgroundService` đóng vai trò subscriber với **hàng đợi bền riêng** (ví dụ `edusubmit.submission-api.submission-graded`) bind vào exchange `edusubmit.submission.events` theo routing key `submission.graded`.
- Khi nhận được `SubmissionGradedEvent`, `BackgroundService` cập nhật trạng thái của `submissionId` trong `SubmissionStore` từ `"Processing"` sang `"Graded"` (và có thể lưu thêm `Score`) rồi `ack`. Khi đó `GET /api/submissions/{id}` sẽ tự động phản ánh trạng thái mới mà không tạo phụ thuộc ngược từ worker về API.

---

## 5. Trả lời 3 câu hỏi giải thích kiến trúc (PI 7.1 – 7.3)

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP? Vẽ luồng với mã bài nộp thật (`96401`)

1. **Khác biệt giữa Yêu cầu (Request) và Sự kiện (Event):**
   - **Yêu cầu (Request)** (như `POST /api/submissions`, `GET /api/submissions/96401`): giao tiếp điểm–điểm, bên gửi phải biết rõ URL/endpoint của bên nhận, thường đồng bộ và chờ phản hồi, mang tính mệnh lệnh (*"hãy thực hiện"*).
   - **Sự kiện (Event)** (như `SubmissionReceivedEvent` với routing key `submission.received`, `SubmissionGradedEvent` với routing key `submission.graded`): giao tiếp một–nhiều, bất đồng bộ (bắn và quên), bên phát chỉ gửi vào topic exchange `edusubmit.submission.events` mà không biết có bao nhiêu bên nhận (0, 1 hay nhiều), mang tính khai báo sự thật đã xảy ra (thì quá khứ).

2. **Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP:**
   - **Giảm phụ thuộc chặt:** Nếu gọi HTTP trực tiếp sang cổng `5300`, `Grading.Worker` sẽ phụ thuộc vào địa chỉ và trạng thái sống/chết của `Notification.Api`; khi `Notification.Api` tạm dừng bảo trì (như ca **PT2**), worker bị lỗi hoặc làm mất thông báo.
   - **Dễ mở rộng không cần sửa code cũ:** Khi phát sinh thêm bên quan tâm mới (như `Analytics.Worker` trong **BT1** hoặc dịch vụ kiểm tra đạo văn), dịch vụ mới chỉ cần tạo hàng đợi bền riêng và bind vào exchange `edusubmit.submission.events`, **không phải sửa 0 dòng nào** trong `Grading.Worker` hay `Notification.Api`.

3. **Sơ đồ luồng sự kiện với mã bài nộp thật `96401` (`dtc245200964`):**

```text
[Submission.RealtimeClient]
        │  (1) Kết nối SignalR tới http://localhost:5300/hubs/submissions & đăng ký On("SubmissionGraded")
        │  (2) POST http://localhost:5200/api/submissions (studentId: "dtc245200964")
        ▼
[Submission.Api :5200] ──(3) Cấp submissionId = 96401, trả 202 Accepted ("Processing")──▶ [Client]
        │                                                                                    │
        ├──(4a) Publish job 96401 ──▶ Queue: edusubmit.grading.jobs                          │ (5) WatchSubmission(96401)
        │                                  │                                                 │     -> vào nhóm "submission:96401"
        └──(4b) Publish submission.received ──▶ Exchange: edusubmit.submission.events        ▼
                                                     │                               [Notification.Api :5300]
                                                     ├──▶ Queue: edusubmit.analytics.submission-events ──▶ [Analytics.Worker]
                                                     ▲
        (6) Grading.Worker lấy job 96401, chấm ~2 giây,
            phát submission.graded (SubmissionId=96401, Status="Graded") lên exchange rồi BasicAck job
                                                     │
                                                     ├──▶ Queue: edusubmit.notifications.submission-graded
                                                     │         └──▶ [Notification.Api] lưu Store + ghi notifications.jsonl
                                                     │              + đẩy SignalR "SubmissionGraded" tới nhóm "submission:96401"
                                                     │                   └──▶ [Submission.RealtimeClient] nhận điểm
                                                     └──▶ Queue: edusubmit.analytics.submission-events ──▶ [Analytics.Worker]
```

---

### Câu 2: Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1

- **Vì sao mỗi subscriber cần một hàng đợi riêng:** Trong RabbitMQ, một hàng đợi sẽ chia thông điệp cho các consumer đang lắng nghe nó (mỗi tin chỉ đến một consumer). Muốn nhiều dịch vụ khác nhau cùng nhận **bản sao** của sự kiện, mỗi subscriber phải khai báo **hàng đợi riêng có tên khác nhau** (ví dụ `demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash` trong `PubSubDemo`, hoặc `edusubmit.notifications.submission-graded` và `edusubmit.analytics.submission-events` trong EduSubmit) rồi bind vào cùng topic exchange.
- **So sánh với Bài 6:**
  - **Bài 6 (Competing Consumers — chung hàng đợi):** Các worker (`W1`, `W2`, `W3`) lắng nghe **cùng một hàng đợi** `edusubmit.grading.jobs` để **chia việc** — mỗi job chỉ được chấm đúng 1 lần bởi 1 worker.
  - **Bài 7 (Pub/Sub — mỗi dịch vụ một hàng đợi riêng):** Các dịch vụ có vai trò khác nhau lắng nghe **hàng đợi riêng** để đều nhận đủ sự kiện phù hợp với binding pattern của mình. (Chỉ khi chạy nhiều bản sao của *cùng một dịch vụ* thì các bản sao đó mới dùng chung tên hàng đợi để chia tải, tránh xử lý trùng).
- **Dẫn chứng từ B2 và PT1:**
  - **B2 (`PubSubDemo`):** Khi `EventPublisher` phát 5 sự kiện (`order.created`, `order.paid`, `order.shipped`, `user.registered`, `user.updated` với mã `EVT-0964-...`), subscriber `order.*` nhận **3** sự kiện, `user.*` nhận **2** sự kiện, còn `#` nhận cả **5** sự kiện cùng lúc mà không tranh nhau.
  - **PT1:** Khi thêm subscriber `order.#` và phát khóa 3 cấp `order.created.v2`, `order.#` và `#` cùng nhận được bản sao vì `#` khớp 0 hoặc nhiều từ, còn `order.*` không nhận vì `*` chỉ khớp đúng 1 từ sau `order.`.

---

### Câu 3: Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4

- **Vì sao `Grading.Worker` phát sự kiện trước, `ack` job sau:**
  - Nếu `BasicAckAsync` job trước khi phát `submission.graded` và worker bị sập ở giữa, job đã bị xóa khỏi `edusubmit.grading.jobs` nhưng sự kiện chưa được phát -> **mất kết quả vĩnh viễn** ("chấm xong nhưng không ai biết").
  - Khi phát sự kiện trước rồi mới `BasicAckAsync` job, nếu worker sập trước khi `ack`, RabbitMQ sẽ giao lại job đó cho worker khác chấm lại và phát lại sự kiện -> chấp nhận **"có thể trùng"** để đảm bảo **"không bao giờ mất"**.
- **RabbitMQ giao "ít nhất một lần" (*at-least-once delivery*) -> subscriber phải làm gì:**
  - Subscriber có thể nhận cùng một sự kiện nhiều hơn 1 lần (khi mất mạng, `ack` thất lạc hoặc worker sập trước `ack`), nên bắt buộc phải xử lý theo nguyên tắc **idempotent (chống xử lý trùng lặp)** theo mã định danh duy nhất (`EventId` trong `PubSubDemo`, hoặc kiểm tra `SubmissionId` đã xử lý trong hệ thống thật).
  - Khi gặp sự kiện trùng `EventId`, subscriber bỏ qua việc thực thi lại nghiệp vụ nhưng **vẫn phải gọi `BasicAckAsync`** để RabbitMQ xóa thông điệp khỏi hàng đợi.
- **Dẫn chứng từ PT4:**
  - Khi chạy `dotnet run --project src/EventPublisher -- dup`, publisher phát 2 thông điệp có cùng `EventId` (`EVT-0964-...`, khóa `order.paid`).
  - Ở **PT4a** (bật kiểm tra `processedIds.TryAdd(evt.EventId, 0)`): `EventSubscriber` chỉ xử lý lần 1 (`Nhan: EVT-0964-...`) và bỏ qua lần 2 (`Bo qua trung lap: EVT-0964-...`) nhưng vẫn `ack`.
  - Ở **PT4b** (comment khối `TryAdd`): cả 2 thông điệp cùng `EventId` đều bị xử lý 2 lần, cho thấy rủi ro thực tế nếu thiếu kiểm tra trùng.

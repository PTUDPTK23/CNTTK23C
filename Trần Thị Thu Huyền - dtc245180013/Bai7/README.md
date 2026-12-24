# Bài 7 – Event-driven & Pub/Sub với RabbitMQ + SignalR

- **Họ và tên:** Trần Thị Thu Huyền
- **MSSV:** `dtc245180013`
- **RabbitMQ node:** `rabbit@rmq-dtc245180013`
- **Mã bài nộp:** `1301`, `1302`, … (`0013 × 100 + 1`)
- **Mã sự kiện:** `EVT-0013-xxxxxx`

---

## 1. Ảnh minh chứng các bước (B1–B7, CD1)

| Ảnh | Nội dung | Minh chứng |
|---|---|---|
| B1 | Bước 0 – Chạy RabbitMQ `--hostname rmq-dtc245180013` & trang Overview (`rabbit@rmq-dtc245180013`, `Exchanges: 7`, `Queues: 0`) | ![B1](anh/B1.png) |
| B2 | `PubSubDemo` – 4 khung (`order.*` nhận 3, `user.*` nhận 2, `#` nhận 5, Publisher phát 5 lúc `15:10:27`) | ![B2](anh/B2.png) |
| B3 | RabbitMQ Exchanges → `demo.events` → bảng Bindings 3 dòng (`#`, `order.*`, `user.*`) | ![B3](anh/B3.png) |
| B4 | `EduSubmit 7.3` – 4 khung (`Submission.Api`, `Notification.Api`, `Grading.Worker`, `RealtimeClient` nhận SignalR bài `1301` sau 2s: `15:28:25` → `15:28:27`) | ![B4](anh/B4.png) |
| B5 | RabbitMQ tab Connections (`Grading.Worker-dtc245180013`, `Notification.Api-dtc245180013`) | ![B5](anh/B5.png) |
| B6 | `requests.http` bên trái (`@id = 1301`), phản hồi ca 5 bên phải (`200 OK`, `Graded`, `score: 8`, `studentId: dtc245180013`) | ![B6](anh/B6.png) |
| B7 | BT1 (cộng điểm) – `Analytics.Worker` nhận đủ `submission.received` (`16:04:47`) và `submission.graded` (`16:04:49`, `1301`, `Score: 8`) | ![B7](anh/B7.png) |
| CD1 | Toàn hệ thống đang chạy đúng (terminal 4 khung) | ![CD1](anh/CD1.png) |

---

## 2. Bảng phá thử (PT1–PT4)

| Ca | Thao tác | Dự đoán | Kết quả thực tế | Giải thích | Ảnh |
|---|---|---|---|---|---|
| PT1 | `PubSubDemo`: chạy `order.*`, `order.#`, `#`, phát `order.created.v2` | `order.#` và `#` sẽ nhận được, còn `order.*` không nhận được vì routing key có 3 từ. | `15:40:29` phát `EVT-0013-c555de` (`order.created.v2`): `order.#` và `#` đều nhận, `order.*` không có dòng mới. | Trong topic exchange, `*` chỉ khớp đúng 1 từ giữa hai dấu chấm nên `order.*` chỉ khớp khóa 2 cấp (như `order.created`); còn `#` khớp 0 hoặc nhiều từ nên `order.#` và `#` đều khớp được khóa 3 cấp `order.created.v2`. | ![PT1](anh/PT1.png) |
| PT2 | `EduSubmit`: tắt `Notification.Api`, gửi ca 3 hai lần, xem Queues, bật lại | Worker vẫn chấm bình thường; 2 sự kiện không mất mà nằm chờ trong hàng đợi của `Notification.Api`, bật lại sẽ nhận đủ. | Worker chấm xong `1301` (`15:46:54`) và `1302` (`15:46:56`) không lỗi; hàng đợi `edusubmit.notifications.submission-graded` hiện `Ready 2`, `Features: D`. Bật lại `Notification.Api` (`15:49:55`) nhận đủ cả `1301`, `1302` (`score=8`), `Ready` về `0`. | `Notification.Api` dùng hàng đợi bền (`durable: true, exclusive: false, autoDelete: false`) đã bind sẵn vào exchange nên khi dịch vụ tắt, hàng đợi vẫn tồn tại để gom sự kiện chờ (khác hàng đợi tạm ở `PubSubDemo` tắt là mất). Nhờ vậy tách được cả thời gian chạy giữa worker và `Notification.Api`. | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Sửa tạm `Grading.Worker` thành `routingKey: "submission.grade"` (thiếu chữ `d`), chạy client, đợi 15s | Worker không báo lỗi nhưng `Notification.Api` không nhận được sự kiện nên client sẽ hết giờ chờ. | Client nộp `1301` (`15:55:30`), Worker chấm lúc `15:55:32` (`score=8`) và vẫn in `Da phat event submission.graded.` không lỗi; sau 15 giây Client báo `Qua thoi gian cho thong bao SubmissionGraded.` | Không có binding nào khớp `submission.grade` nên exchange lặng lẽ bỏ sự kiện, và do `mandatory: false` nên RabbitMQ không báo lỗi về publisher. Đây là cái giá "khó theo dõi/lỗi im lặng" của kiến trúc hướng sự kiện; cần dùng hằng số chung trong `Contracts` thay vì gõ chuỗi tay. | ![PT3](anh/PT3.png) |
| PT4 | `PubSubDemo`: bật `order.*`, phát `-- dup` (có `TryAdd` và sau khi comment khối `TryAdd`) | Khi có `TryAdd` sẽ bỏ qua tin trùng lần 2; khi comment `TryAdd` sẽ xử lý cùng một sự kiện 2 lần. | Có `TryAdd` (`15:57:40`): `EVT-0013-62729a` lần 1 `Nhan`, lần 2 `Bo qua trung lap: EVT-0013-62729a`. Comment `TryAdd` (`15:59:26`): `EVT-0013-a536f5` bị `Nhan:` xử lý 2 lần (`lan 1` và `lan 2 - TRUNG`). | RabbitMQ giao tin theo cơ chế ít nhất một lần (at-least-once), nên nếu bỏ kiểm tra trùng (`processedIds.TryAdd`), cùng một `EventId` sẽ bị xử lý lặp lại. Trong hệ thống thật, xử lý 2 lần sự kiện như `order.paid` có thể gây trừ tiền/gửi hàng/cộng điểm 2 lần. | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

---

## 3. Ba câu giải thích (Slide 63)

### Câu 1: Sự kiện khác yêu cầu thế nào? Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP? Vẽ luồng của em với mã bài nộp thật.

- **Sự kiện (Event) khác Yêu cầu (Request):**
  - *Yêu cầu* là mệnh lệnh ("hãy làm việc này", đặt tên động từ, điểm–điểm, bên gửi biết rõ URL/endpoint và thường chờ phản hồi đồng bộ — ví dụ `POST /api/submissions`).
  - *Sự kiện* là thông báo một sự thật đã xảy ra (đặt tên thì quá khứ như `SubmissionGraded`, một–nhiều, bất đồng bộ "bắn và quên", bên phát chỉ gửi vào exchange kèm routing key mà không biết có bao nhiêu bên nhận).
- **Vì sao `Grading.Worker` không gọi `Notification.Api` bằng HTTP:**
  - Nếu gọi HTTP trực tiếp, `Grading.Worker` sẽ bị phụ thuộc chặt vào địa chỉ và trạng thái sống/chết của `Notification.Api` (nếu `Notification.Api` tắt như ở PT2 thì worker bị lỗi hoặc mất kết quả).
  - Ngoài ra, mỗi khi cần thêm dịch vụ mới nghe kết quả chấm (như `Analytics.Worker` ở BT1 / ảnh `B7`), phải sửa code của `Grading.Worker`. Dùng pub/sub qua topic exchange `edusubmit.submission.events` giúp mở rộng dịch vụ mới với **0 dòng sửa** ở `Grading.Worker`.
- **Luồng thực tế trên máy với bài nộp `1301` (ảnh `B4`, MSSV `dtc245180013`):**
  ```text
  [Submission.RealtimeClient]
     |-- (1) SignalR connect + WatchSubmission(1301) --> [Notification.Api :5300] (nhóm submission:1301)
     |-- (2) POST /api/submissions (15:28:25) ---------> [Submission.Api :5200] -> trả 202 Processing (1301)
                                                              |
                                                              | (3) đẩy job vào queue: edusubmit.grading.jobs
                                                              v
                                                       [Grading.Worker] (chấm 2s -> score=8 lúc 15:28:27)
                                                              |
                                                              | (4) publish routingKey="submission.graded"
                                                              v
                                                [Exchange: edusubmit.submission.events (topic)]
                                                              |
                                                              | (5) route vào queue bền: edusubmit.notifications.submission-graded
                                                              v
                                                       [Notification.Api :5300] (lưu + ack)
                                                              |
                                                              | (6) SignalR SendAsync("SubmissionGraded") tới nhóm submission:1301
                                                              v
  [Submission.RealtimeClient] <-- nhận điểm 1301 (score=8) lúc 15:28:27 (sau ~2 giây)
  ```

### Câu 2: Vì sao mỗi subscriber một hàng đợi riêng? So với Bài 6 (nhiều worker chung hàng đợi). Dẫn kết quả B2 và PT1.

- **Mỗi subscriber một hàng đợi riêng** để mỗi bên đăng ký đều nhận được **một bản sao độc lập** của sự kiện mà nó quan tâm (exchange định tuyến và sao chép tin sang tất cả hàng đợi có binding khớp).
- **So với Bài 6 (Work Queue):** Ở Bài 6, nhiều worker lắng nghe **chung một hàng đợi** (`edusubmit.grading.jobs`) để **chia việc** (competing consumers) — mỗi job chỉ đến đúng 1 worker để không chấm trùng 1 bài nhiều lần. Ở Bài 7 (Pub/Sub), mỗi dịch vụ có hàng đợi riêng để cùng nhận thông báo về cùng một sự kiện.
- **Dẫn chứng từ kết quả chạy thật:**
  - Ở **B2** (`15:10:27`), Publisher phát 5 sự kiện (`EVT-0013-4710db`, `1ca3b6`, `662255`, `836909`, `f77124`) vào `demo.events`. Ba subscriber dùng 3 hàng đợi riêng (`demo.subscriber.order.star`, `demo.subscriber.user.star`, `demo.subscriber.hash`) nên `order.*` nhận 3, `user.*` nhận 2, và `#` nhận đủ 5 — cùng mã `EVT-0013-4710db` xuất hiện ở cả `order.*` và `#` (chứng tỏ được sao chép).
  - Ở **PT1** (`15:40:29`), khi phát `EVT-0013-c555de` với routing key 3 cấp `order.created.v2`, hàng đợi `demo.subscriber.order.hash` (`order.#`) và `demo.subscriber.hash` (`#`) đều nhận được bản sao, còn `demo.subscriber.order.star` (`order.*`) không nhận do `*` chỉ khớp 1 từ.

### Câu 3: Vì sao worker phát trước, ack sau? RabbitMQ giao "ít nhất một lần" thì subscriber phải làm gì? Dẫn PT4.

- **Vì sao `Grading.Worker` phát sự kiện `submission.graded` TRƯỚC rồi mới `BasicAckAsync` job SAU:**
  - Nếu **ack trước rồi mới publish**, giả sử worker bị sập ngay giữa hai bước thì RabbitMQ đã xóa job khỏi `edusubmit.grading.jobs` trong khi sự kiện kết quả chưa hề được phát → **mất kết quả vĩnh viễn** ("chấm xong nhưng không ai biết").
  - Ngược lại, **publish trước rồi mới ack**: nếu worker sập trước khi ack, RabbitMQ sẽ giao lại job để chấm và phát lại sự kiện. Cách này có thể sinh ra **sự kiện trùng**, nhưng trùng thì xử lý được bằng idempotency, còn mất dữ liệu thì không thể cứu.
- **RabbitMQ giao "ít nhất một lần" (at-least-once) thì subscriber phải làm gì:**
  - Subscriber phải thiết kế **chống xử lý trùng (idempotent)** bằng cách lưu lại `EventId` đã xử lý (trong bài demo dùng `ConcurrentDictionary` `processedIds.TryAdd(evt.EventId, 0)`; hệ thống thật lưu vào CSDL hoặc Redis có TTL). Khi gặp `EventId` đã tồn tại thì bỏ qua nghiệp vụ nhưng **vẫn phải `BasicAckAsync`** để RabbitMQ xóa tin khỏi hàng đợi, tránh giao lặp vô hạn.
- **Dẫn chứng từ PT4:**
  - Ở **PT4a** (`15:57:40`), khi có khối `processedIds.TryAdd`, sự kiện `EVT-0013-62729a` phát 2 lần (`-- dup`) chỉ xử lý lần 1 (`Nhan: EVT-0013-62729a ... (lan 1)`) và bỏ qua lần 2 (`Bo qua trung lap: EVT-0013-62729a`).
  - Ở **PT4b** (`15:59:26`), khi tạm comment khối `TryAdd`, sự kiện `EVT-0013-a536f5` bị xử lý lặp lại cả 2 lần (`lan 1` và `lan 2 - TRUNG`).

# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service (RabbitMQ)

- **Sinh viên:** `[Điền Họ và Tên]`
- **MSSV:** `[Điền MSSV]`
- **Lớp:** `[Điền Lớp]`
- **Môn học:** Phát triển ứng dụng phân tán — ICTU

---

## 1. Cấu trúc thư mục `Bai6`

```text
Bai6/
├── .gitignore
├── README.md
├── requests.http
├── TaskQueueDemo/                       # Phần 2 (PI 6.2): Demo cơ bản RabbitMQ & Worker Service
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/         # QueueNames + TaskMessage
│       ├── MessageSender/               # Producer (console)
│       └── TaskProcessor/               # Consumer (Worker Service + prefetch + ack/nack)
└── AsyncQueueSubmissionSystem/          # Phần 3 (PI 6.3): EduSubmit chấm bài nền + BT1–BT4
    ├── AsyncQueueSubmissionSystem.slnx
    └── src/
        ├── EduSubmit.Contracts/         # MessagingNames + 4 record (có Priority - BT1)
        ├── Submission.Api/              # Web API cổng 5000 (trả 202 + validation 400)
        ├── Grading.Worker/              # Worker chấm bài nền (autoAck: false, prefetch=1)
        └── Notification.Worker/         # Worker minh họa BT4 (nghe chung hàng đợi)
```

---

## 2. Hướng dẫn chạy nhanh (3 cửa sổ PowerShell)

### Cửa sổ 1 — Bật RabbitMQ (Docker)
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
- Mở trang quản trị: `http://localhost:15672` (tài khoản `guest` / `guest`).

### Cửa sổ 2 — Chạy `Submission.Api` (cổng 5000)
```powershell
cd AsyncQueueSubmissionSystem
dotnet run --project src/Submission.Api
```

### Cửa sổ 3 — Chạy `Grading.Worker`
```powershell
cd AsyncQueueSubmissionSystem
$env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker
```
> *Tùy chọn:* Nếu muốn worker cập nhật trạng thái `Graded` về lại API, đặt thêm `$env:API_BASE_URL="http://localhost:5000"`.

### Chạy `TaskQueueDemo`
```powershell
cd TaskQueueDemo
# Gửi 5 việc mặc định
dotnet run --project src/MessageSender 5
# Gửi 3 việc ưu tiên 3 (chấm 1 giây)
dotnet run --project src/MessageSender 3 gap 3
# Gửi việc lỗi tạm thời (nack + requeue=true)
dotnet run --project src/MessageSender 1 tam-thoi
# Gửi thông điệp JSON hỏng (nack + requeue=false)
dotnet run --project src/MessageSender hong
# Bật 2 worker chia việc
dotnet run --project src/TaskProcessor --Worker:Name=W1
dotnet run --project src/TaskProcessor --Worker:Name=W2
```

---

## 3. Giải thích kiến trúc & Lý thuyết trọng tâm

### 3.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?

| Tiêu chí | `200 OK` (Bài 5 — gRPC đồng bộ) | `202 Accepted` (Bài 6 — Hàng đợi bất đồng bộ) |
|---|---|---|
| **Ý nghĩa HTTP** | Xử lý đã hoàn tất, kết quả (điểm số) nằm ngay trong phản hồi. | Đã tiếp nhận yêu cầu hợp lệ, công việc đang được xử lý ở nền; máy khách kiểm tra lại qua `Location` / `statusUrl`. |
| **Thời gian phản hồi** | Phụ thuộc thời gian chấm (~2.000 ms trở lên). | Rất nhanh (~10 ms — chỉ tạo mã và publish vào RabbitMQ). |
| **Khi dịch vụ chấm tắt** | Trả `503 Service Unavailable`, bài nộp thất bại. | Vẫn trả `202 Accepted`, bài nằm bền vững trong hàng đợi, bật worker lên là tự chấm tiếp. |
| **Chấm bài có nhanh hơn không?** | Không thay đổi thời gian chấm (vẫn 2 giây/bài). | **Không làm chấm nhanh hơn** — hàng đợi chỉ dời thời gian chờ ra khỏi kết nối HTTP sang tiến trình nền và giúp chịu tải đột biến. |

### 3.2. Sơ đồ luồng 5 bước của EduSubmit bất đồng bộ

```text
[Sinh viên / Client]
        │
        │  (1) POST /api/submissions (JSON bài nộp)
        ▼
[Submission.Api :5000]  ──(2) Cấp submissionId, trả 202 Accepted + statusUrl (~10ms)──▶ [Sinh viên]
  (PRODUCER)
        │
        │  (3) BasicPublishAsync(exchange="", routingKey="edusubmit.grading.jobs", Persistent=true)
        ▼
[RabbitMQ Broker :5672]
  Queue: edusubmit.grading.jobs (durable=true)
        │
        │  (4) Deliver (đẩy thông điệp tới worker rảnh, autoAck=false, prefetch=1)
        ▼
[Grading.Worker]
  (CONSUMER — không mở cổng HTTP)
        │
        └──(5) Chấm bài (2 giây) → In kết quả → BasicAckAsync (broker xóa thông điệp)
```

- **Đoạn đồng bộ:** Bước (1) và (2) giữa máy khách và `Submission.Api`, cùng bước `GET /api/submissions/{id}` hỏi trạng thái.
- **Đoạn bất đồng bộ:** Từ bước (3) đến (5) qua hàng đợi RabbitMQ (`edusubmit.grading.jobs`), tách rời hoàn toàn về thời gian giữa API và Worker.

### 3.3. Ý nghĩa `Ready` và `Unacked` trên trang quản trị RabbitMQ (15672)

- **`Ready`:** Số lượng thông điệp đang nằm chờ trong hàng đợi, chưa được giao cho consumer nào (ví dụ: khi tắt `Grading.Worker` rồi nộp 3 bài, tab Queues hiện `Ready = 3, Unacked = 0`).
- **`Unacked`:** Số lượng thông điệp broker **đã giao** cho worker nhưng **chưa nhận được `BasicAck`** (worker đang xử lý dở). Với `prefetchCount = 1`, mỗi worker tối đa giữ `1` thông điệp ở trạng thái `Unacked`. Nếu worker sập trước khi ACK, RabbitMQ lập tức chuyển thông điệp từ `Unacked` về lại `Ready` để giao lại (`Redelivered = true`).

---

## 4. Kết quả thực hành & Bài tập (BT1 – BT4)

### BT1 (Bắt buộc): Thêm `Priority` (1–3) và kiểm tra đầu vào trả `400`
- Đã thêm trường `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong `EduSubmit.Contracts/Messages.cs` để giữ tương thích ngược.
- `Submission.Api` kiểm tra trước khi publish:
  - Thiếu `studentId` hoặc `answerText` → trả `400 Bad Request`.
  - `priority < 1` hoặc `priority > 3` (ví dụ `priority = 9`) → trả `400 Bad Request`.
- `Grading.Worker` in rõ `priority=...` khi nhận và sau khi chấm xong.

### BT2: Chạy 3 `Grading.Worker` cùng lúc với 10 bài nộp (Competing Consumers)

Gửi liên tiếp 10 bài nộp (`1001` → `1010`) khi đang bật đồng thời 3 cửa sổ `W1`, `W2`, `W3` (mỗi worker đặt `prefetchCount = 1`):

| Worker | Các bài đã chấm (mẫu ghi nhận) | Số bài | Trùng lặp? |
|---|---|---|---|
| **W1** | `1002`, `1006`, `1009` | 3 | Không |
| **W2** | `1003`, `1005`, `1008` | 3 | Không |
| **W3** | `1001`, `1004`, `1007`, `1010` | 4 | Không |
| **Tổng** | **10 bài (`1001` – `1010`)** | **10** | **Mỗi bài đúng 1 worker** |

*(Lưu ý: Sinh viên chạy lại trên máy cá nhân và điền lại đúng mã bài ghi nhận được từ 3 cửa sổ log của mình).*

**Giải thích:**
- Ba worker cùng đăng ký nghe một hàng đợi `edusubmit.grading.jobs` tạo thành mẫu **Competing Consumers** (các bên tiêu thụ cạnh tranh).
- Nhờ `BasicQosAsync(0, prefetchCount: 1, false)`, mỗi worker chỉ cầm 1 bài tại một thời điểm, chấm xong mới nhận tiếp. Tổng thời gian chấm 10 bài giảm từ ~20 giây (1 worker) xuống còn ~7–8 giây (3 worker) mà **không cần sửa bất kỳ dòng code nào của `Submission.Api`** (mở rộng độc lập).

### BT3: Tắt worker trước khi ACK — Quan sát giao lại (`at-least-once`)

1. Bật `W1` với thời gian chấm dài:
   ```powershell
   $env:GRADING_DELAY_SECONDS="10"; $env:WORKER_NAME="W1"; dotnet run --project src/Grading.Worker
   ```
2. Nộp 1 bài mới → `W1` nhận bài và bắt đầu chấm 10 giây.
   - Kiểm tra RabbitMQ (`Queues` hoặc `rabbitmqctl list_queues`): **`Ready = 0`, `Unacked = 1`**.
3. Tắt đột ngột `W1` (Ctrl+C / kill) khi chưa hết 10 giây (chưa gọi `BasicAckAsync`).
   - Kiểm tra lại RabbitMQ: **`Ready = 1`, `Unacked = 0`** (thông điệp tự động quay về hàng đợi).
4. Bật `W2`:
   ```powershell
   $env:GRADING_DELAY_SECONDS="2"; $env:WORKER_NAME="W2"; dotnet run --project src/Grading.Worker
   ```
   - `W2` lập tức nhận bài với cờ `ea.Redelivered == true` (in `GIAO LAI`), chấm xong và gửi ACK → hàng đợi về `Ready = 0, Unacked = 0`.
- **Kết luận:** Cơ chế `autoAck: false` đảm bảo **at-least-once delivery** (ít nhất một lần — không mất bài khi worker sập).

### BT4: `Notification.Worker` nghe CÙNG hàng đợi với `Grading.Worker`

- **Quan sát khi chạy đồng thời `Grading.Worker` và `Notification.Worker` cùng nghe `edusubmit.grading.jobs` và gửi 4 bài:**
  - Hai worker **KHÔNG** cùng nhận mọi thông điệp. Thay vào đó, chúng **chia nhau** các thông điệp theo cơ chế competing consumers (ví dụ `Notification.Worker` lấy 2–3 bài để ghi log rồi ACK xóa mất, khiến `Grading.Worker` chỉ nhận được 1–2 bài còn lại; các bài bị `Notification.Worker` lấy mất không bao giờ được chấm và kẹt mãi ở trạng thái `Processing`).
- **Đề xuất cách sửa (Fanout Exchange — kiến trúc Pub/Sub):**
  - Không để hai dịch vụ có vai trò khác nhau dùng chung một hàng đợi.
  - Khai báo một **Fanout Exchange** (ví dụ `edusubmit.submissions.events`).
  - Tạo **hai hàng đợi riêng biệt** cùng bind vào Fanout Exchange đó:
    1. `edusubmit.grading.jobs` → chỉ dành cho các `Grading.Worker` (nhiều `Grading.Worker` vẫn chia việc với nhau).
    2. `edusubmit.notifications.jobs` → dành riêng cho `Notification.Worker` ghi nhật ký / gửi thông báo.
  - Khi publish vào Fanout Exchange, RabbitMQ sẽ **sao chép thông điệp** sang cả hai hàng đợi độc lập; mỗi dịch vụ xử lý trọn vẹn nhiệm vụ của mình mà không tranh chấp thông điệp của nhau.

---

## 5. Bảng Phá thử (Tiêu chí 4)

### 5.1. Phá thử `EduSubmit` (`AsyncQueueSubmissionSystem`)

| Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|---|---|---|---|
| **POST thiếu `answerText`** *(bắt buộc)* | Bản gốc chưa validate vẫn trả `202`, nhưng worker gặp lỗi khi chấm; sau khi thêm validation BT1 thì API chặn ở cửa vào trả `400`. | - **Bản chưa validate:** API trả `202`, worker gặp `NullReferenceException` trong `Grade()` trước khi ACK → `Unacked = 1` kẹt mãi.<br>- **Bản đã thêm BT1:** API trả ngay `400 Bad Request` (`studentId va answerText la bat buoc`), không vào hàng đợi. | Cần validate dữ liệu ngay tại biên API (fail fast) và xử lý ngoại lệ / `BasicNack(requeue: false)` trong worker đối với thông điệp không hợp lệ. |
| **POST JSON hỏng `{ abc`** | Minimal API không parse được JSON và trả lỗi `400` ngay, không gửi gì vào RabbitMQ. | Trả `400 Bad Request`, tab Queues vẫn `Ready = 0`. | ASP.NET Core Minimal API tự động kiểm tra cú pháp JSON khi deserialize request body trước khi chạy handler. |
| **Tắt RabbitMQ rồi gọi POST** | API không kết nối được tới broker nên trả lỗi máy chủ `500`. | API trả `500 Internal Server Error` kèm ngoại lệ `BrokerUnreachableException`. | Hàng đợi xóa phụ thuộc trực tiếp vào worker, nhưng chuyển phụ thuộc sang broker — vì vậy RabbitMQ phải được vận hành ổn định (HA/cluster). |
| **Đổi tên `GradingQueue` ở worker (gõ sai tên)** | Worker không báo lỗi nhưng không nhận được bài nào vì nghe nhầm hàng đợi. | Không phát sinh lỗi; trang 15672 xuất hiện **2 hàng đợi** khác nhau; bài nằm mãi ở queue cũ (`Ready > 0`), worker ngồi chờ mãi. | `QueueDeclareAsync` có tính chất tự tạo hàng đợi mới nếu chưa tồn tại. Cần dùng chung hằng số `MessagingNames.GradingQueue` từ `EduSubmit.Contracts`. |
| **Chạy `Notification.Worker` nghe chung queue (BT4)** | Hai dịch vụ tranh nhau lấy thông điệp, một số bài bị mất lượt chấm. | `Notification.Worker` lấy và ACK một phần bài nộp, `Grading.Worker` không nhận được các bài đó nên bài kẹt mãi ở `Processing`. | Một hàng đợi chia đều cho các consumer (competing consumers). Muốn nhiều dịch vụ cùng nhận bản sao phải dùng **Fanout Exchange** với hàng đợi riêng cho từng dịch vụ. |

### 5.2. Phá thử `TaskQueueDemo`

| Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|---|---|---|---|
| **Đặt `autoAck: true`, tắt worker khi đang xử lý** | Thông điệp đang làm dở bị mất hoàn toàn. | Thông điệp **MẤT**, không quay lại hàng đợi (`Ready = 0`). | Với `autoAck: true`, RabbitMQ xóa thông điệp ngay lúc giao mà không cần biết worker có xử lý xong hay không. |
| **Quên gọi `BasicAckAsync` khi `autoAck: false`** | Thông điệp bị giữ ở `Unacked` mãi, worker bị treo khi đạt mức `prefetch`. | `Unacked = 1` đứng yên, worker không nhận thêm việc mới; khi tắt worker thì thông điệp quay lại `Ready`. | Broker chờ xác nhận ACK và giới hạn bởi `prefetchCount = 1`; khi kênh đóng mà chưa ACK, broker trả lại queue. |
| **Khai báo lại cùng queue với `durable: false`** | RabbitMQ báo lỗi xung đột tham số vì hàng đợi đã tồn tại với `durable: true`. | Lỗi `406 PRECONDITION_FAILED - inequivalent arg 'durable' for queue ...`. | Hàng đợi cùng tên bắt buộc phải khai báo cùng tham số ở cả producer và consumer. Muốn đổi phải xóa queue cũ trên trang 15672 rồi tạo lại. |
| **Restart container RabbitMQ (`docker restart`)** | Thông điệp `Persistent = true` trong queue `durable = true` vẫn còn. | Hàng đợi và các thông điệp `Persistent = true` vẫn còn nguyên sau khi broker khởi động lại; thông điệp transient bị mất. | Chỉ khi kết hợp cả `durable: true` (cho queue) và `Persistent = true` (cho message) thì dữ liệu mới được ghi xuống đĩa. |

---

## 6. Trả lời câu hỏi thảo luận cuối chương

### So sánh 3 phương thức giao tiếp nội bộ trong EduSubmit

| Tiêu chí | REST nội bộ (Bài 2) | gRPC (Bài 5) | Hàng đợi RabbitMQ (Bài 6) |
|---|---|---|---|
| **Kiểu MEP** | Yêu cầu – phản hồi (đồng bộ) | Yêu cầu – phản hồi, streaming | Bất đồng bộ qua hàng đợi (MOM) |
| **Người gọi có phải chờ?** | Có | Có | Không (trả `202 Accepted` ngay) |
| **Khi bên nhận tắt** | Lỗi ngay | Lỗi ngay (`Unavailable` / `503`) | Việc nằm chờ trong hàng đợi, bật lại xử lý tiếp |
| **Mở rộng (Scale)** | Cần Load Balancer | Cần Load Balancer | Thêm tiến trình Worker là tự chia việc |
| **Mức tách rời (Decoupling)** | Thấp | Thấp (phụ thuộc trực tiếp + `.proto`) | Cao (tách rời thời gian, chỉ chung queue + contract) |
| **Phù hợp nhất trong EduSubmit** | Xem danh sách bài tập, đăng nhập | Tra cứu điểm/dịch vụ cần kết quả tức thì | Chấm bài tự động, gửi email hàng loạt |

---

## 7. Ảnh chụp màn hình minh chứng *(tự thêm sau khi chạy trên máy)*

- [ ] `screenshots/01-taskqueuedemo-ready5.png` — Tab Queues trang 15672 hiện `demo.task.queue` (`Ready = 5, Unacked = 0`)
- [ ] `screenshots/02-edusubmit-ready3.png` — Tắt `Grading.Worker`, nộp 3 bài, tab Queues hiện `edusubmit.grading.jobs` (`Ready = 3, Unacked = 0`)
- [ ] `screenshots/03-bt2-3workers.png` — 3 cửa sổ worker `W1/W2/W3` chia đều 10 bài
- [ ] `screenshots/04-bt3-redelivered.png` — `Ready/Unacked` trước và sau khi tắt `W1` giữa chừng + log `GIAO LAI` ở `W2`

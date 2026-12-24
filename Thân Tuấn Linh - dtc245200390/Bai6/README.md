# Báo cáo Thực hành Bài 6 — Xử lý bất đồng bộ với hàng đợi và Worker Service

- **Sinh viên:** Thân Tuấn Linh
- **MSSV:** DTC245200390
- **Lớp:** CNTTK23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây
- **Nội dung:** Hàng đợi → RabbitMQ → EduSubmit chấm bài nền (TaskQueueDemo + AsyncQueueSubmissionSystem, kèm BT1–BT4)

> **Môi trường chạy thật:** Windows, .NET 10, `RabbitMQ.Client` 7.2.2, RabbitMQ 4.4.2 + Erlang 29.2 (cổng 5672, plugin quản trị 15672). Máy làm bài **không cài Docker Desktop**, nên RabbitMQ được chạy bản portable đặt trong thư mục tạm; mã nguồn và lệnh không phụ thuộc cách chạy này — khi có Docker chỉ cần chạy đúng lệnh `docker run ... rabbitmq:3-management` của giáo trình (xem mục IV). Toàn bộ log và ảnh minh chứng trong báo cáo là kết quả chạy thật ngày **17/12/2026**.

---

## 0. Minh chứng theo thông báo lớp (thư mục `anh/`)

> **Ghi chú trung thực về ảnh:** các ảnh trong `anh/` được dựng (render) từ **log chạy thật** ngày 17/12/2026 (lưu đầy đủ ở `anh/img/`), không phải ảnh chụp màn hình toàn cửa sổ có đường dẫn thư mục chứa MSSV và commit hash như thông báo lớp yêu cầu. Kết quả trong bảng dưới đây đúng với những gì mã nguồn đã chạy.

### 0.1. Chạy đúng (`CD1`, `CD2`)

| Ảnh | Nội dung | Kết quả thật |
|:---:|:---|:---|
| ![CD1](anh/CD1.png) | Terminal API + Grading.Worker: gửi 4 bài, worker chấm nền | 4 lần `POST /api/submissions` → `202`; `Grading.Worker` in `Nhan #...` / `Da cham submission ...`, hàng đợi `edusubmit.grading.jobs` Ready 4 → 0 |
| ![CD2](anh/CD2.png) | TaskQueueDemo: MessageSender gửi 5 việc, TaskProcessor nhận và ack | `Ready = 5` trước khi bật worker; W1/W2 nhận chia nhau, ack đủ, `tam-thoi` → `GIAO LAI`, JSON hỏng bị loại |

### 0.2. Bảng phá thử (4 ca theo thông báo lớp)

| Mã | Thao tác | Kỳ vọng của thông báo lớp | Kết quả thật | Ảnh |
|:---:|:---|:---|:---|:---|
| PT1 | `POST /api/submissions` thiếu `answerText` | API vẫn trả `202`, worker lỗi, `Unacked = 1` | **Khác kỳ vọng:** API kiểm tra `IsNullOrWhiteSpace` ở cửa vào nên trả `400 {"error":"studentId va answerText la bat buoc."}`, **không** đưa vào hàng đợi, `Unacked = 0` | ![PT1](anh/PT1.png) |
| PT2 | Tắt RabbitMQ rồi `POST /api/submissions` | `500`, `BrokerUnreachableException` | `500` sau 4,08 giây: `{"error":"Khong gui duoc vao RabbitMQ: BrokerUnreachableException: None of the specified endpoints were reachable"}` | ![PT2](anh/PT2.png) |
| PT3 | Kill `Grading.Worker` giữa chừng (bài #1011, đang chấm 10 giây), bật worker W2 | `Unacked 1` → `Ready 1`, log in `GIAO LAI` | `edusubmit.grading.jobs` `Ready 0 / Unacked 1` → sau kill `Ready 1 / Unacked 0` → W2 in `Nhan #1011 (priority=1) GIAO LAI, cham 2s...`, chấm `score=6`, `gradedBy W2` | ![PT3](anh/PT3.png) |
| PT4 | Tắt worker, gửi bài, bật lại worker | `Ready 3` → `0` | (Bài làm gửi **4** bài để khớp thí nghiệm giáo trình) `Ready = 4, Unacked = 0` khi chưa có worker → bật W1 chấm đủ 4 bài → `Ready = 0`, tất cả `Graded` | ![PT4](anh/PT4.png) |

Chi tiết đầy đủ các ca phá thử khác (JSON hỏng, `priority` ngoài 1–3, thiếu `Content-Type`, `durable` mismatch, Notification lấy mất bài, fanout) ở mục III.8 và III.9.

---

## Cấu trúc thư mục

```text
Bai6/
├─ README.md                               # Báo cáo tổng hợp (file này)
├─ requests.http                           # 14 ca REST chạy thật + 2 ghi chú phá thử
├─ git-commit-theo-buoc.ps1                # Tự tạo 10 commit theo bước
├─ .gitignore                              # Loại bin/, obj/, .vs/, ... (từ dotnet new gitignore)
├─ anh/                                    # Ảnh minh chứng (CD1, CD2, PT1–PT4) + 5 ảnh log gốc trong anh/img/
│  ├─ CD1.png
│  ├─ CD2.png
│  ├─ PT1.png
│  ├─ PT2.png
│  ├─ PT3.png
│  ├─ PT4.png
│  └─ img/                                 # 5 ảnh log chạy thật đầy đủ (1..5-*.png)
├─ .vscode/
│  ├─ launch.json                          # 13 cấu hình F5 (EduSubmit + TaskQueueDemo + BT)
│  └─ tasks.json                           # 2 task build hai solution
├─ TaskQueueDemo/                          # Phần 2: luyện RabbitMQ + Worker Service
│  ├─ TaskQueueDemo.slnx
│  ├─ Directory.Build.props
│  └─ src/
│     ├─ Messaging.Contracts/              # QueueNames + TaskMessage (hợp đồng dùng chung)
│     │  └─ TaskMessage.cs
│     ├─ MessageSender/                    # Console producer: gửi việc rồi thoát
│     │  └─ Program.cs
│     └─ TaskProcessor/                    # Worker Service consumer (Host + BackgroundService)
│        ├─ Program.cs
│        ├─ QueueWorker.cs
│        └─ appsettings.json
└─ AsyncQueueSubmissionSystem/             # Phần 3: EduSubmit chấm bài nền
   ├─ AsyncQueueSubmissionSystem.slnx
   ├─ Directory.Build.props
   └─ src/
      ├─ EduSubmit.Contracts/              # MessagingNames + 6 record (4 record gốc + 2 record mở rộng)
      │  └─ Messages.cs
      ├─ Submission.Api/                   # Producer · web · cổng 5000
      │  ├─ Program.cs
      │  ├─ SubmissionStore.cs
      │  ├─ RabbitMqPublisher.cs
      │  └─ appsettings.json
      ├─ Grading.Worker/                   # Consumer · console · không mở cổng
      │  └─ Program.cs
      └─ Notification.Worker/              # BT4 · console · cùng hàng đợi hoặc fanout
         └─ Program.cs
```

---

## I. Phần 1 — Hàng đợi và xử lý bất đồng bộ (PI 6.1)

### 1. Hàng đợi là gì? MEP hàng đợi

**Hàng đợi (queue)** là bộ đệm thông điệp đứng giữa bên gửi và bên nhận. Bên gửi bỏ việc vào hàng đợi rồi đi tiếp; bên nhận lấy ra khi rảnh. Hai bên **không cần biết nhau, không cần chạy cùng lúc**. RabbitMQ đóng vai trò MOM (message-oriented middleware) — "bưu điện" nhận, giữ và chuyển thông điệp.

| Thao tác | Chặn hay không? | Ý nghĩa | RabbitMQ.Client |
|:---|:---|:---|:---|
| `put` | Không chặn | Đưa thông điệp vào hàng, đi tiếp ngay | `BasicPublishAsync` |
| `get` | Chặn | Hàng rỗng thì đứng chờ đến khi có | tự viết vòng chờ |
| `poll` | Không chặn | Có thì lấy, không có báo rỗng ngay | `BasicGetAsync` |
| `notify` | Gọi lại | Đăng ký hàm xử lý; có thông điệp thì broker gọi | `BasicConsumeAsync` + `ReceivedAsync` |

Worker trong bài dùng **notify**: RabbitMQ chủ động đẩy thông điệp tới, worker không hỏi liên tục.

**Khác RPC (Bài 5):** RPC liên kết chặt về thời gian — hai bên phải cùng sống mới nói được. Hàng đợi **tách rời thời gian (temporal decoupling)** — bên nhận có thể bật sau hàng phút, hàng giờ.

### 2. Ba hạn chế của xử lý đồng bộ và cách hàng đợi khắc phục

| Hạn chế của đồng bộ | Hàng đợi khắc phục thế nào | Minh chứng chạy thật trong bài |
|:---|:---|:---|
| **Liên kết chặt thời gian:** dịch vụ chấm tắt đúng lúc nộp → nộp thất bại (Bài 5 trả 503) | Hàng đợi giữ việc; dịch vụ bật lại thì làm tiếp | Tắt worker, POST 4 bài → **202 × 4**, `Ready = 4`; bật W1 → chấm lần lượt 1001–1004, tất cả `Graded`, `Ready = 0` |
| **Không chịu được tải đột biến:** 23:55–23:59 cả lớp nộp, máy chủ chấm cùng lúc → quá tải | Việc xếp hàng, worker làm đều tay; cần thì thêm worker | 10 bài vào hàng, 3 worker chia **4/3/3**, tổng thời gian ≈ 8 giây thay vì ≈ 20 giây nếu 1 worker |
| **Việc dài làm nghẽn luồng chính:** chấm 2 phút giữ kết nối HTTP 2 phút, hết giờ chờ là mất kết quả | API trả **202** ngay; việc dài chạy ở tiến trình nền | `POST /api/submissions` trả 202 sau **10–21 ms** (lần đầu 213–247 ms); đối chứng đồng bộ `sync-demo` trả 200 sau **2033 ms** |

Xử lý đồng bộ không sai: thao tác nhanh, cần phản hồi ngay (đọc danh sách, đăng nhập) thì REST/gRPC vẫn đúng.

### 3. Việc nào của EduSubmit nên đưa vào hàng đợi?

| Việc | Vào hàng đợi? | Lý do |
|:---|:---:|:---|
| A. Xem danh sách bài tập | Không → REST | Sinh viên cần thấy ngay; truy vấn nhanh |
| B. Chấm bài tự động | **Có** | Biên dịch/chạy test 2 giây đến 2 phút; bên xử lý có thể tạm tắt; 23:59 tải đột biến |
| C. Gửi email thông báo điểm cho 300 SV | **Có** | Gửi lần lượt, máy chủ mail chậm hoặc tạm lỗi; không cần kết quả ngay |
| D. Đăng nhập | Không → REST | Cần token trả ngay để dùng tiếp |

**Đáp án: B và C.** Không dùng hàng đợi thay cho mọi lời gọi: cần dữ liệu ngay → REST/GraphQL/gRPC; việc dài, làm sau → hàng đợi.

### 4. Ba câu hỏi đầu giờ — trả lời bằng số đo thật

1. **Chấm một bài 2 giây. Máy khách nhận phản hồi sau bao lâu?**
   - Cách Bài 5 (gọi và chờ): `sync-demo` trả `200 OK` sau **2033 ms** (`elapsedMs = 2004`).
   - Cách Bài 6 (bỏ vào hàng đợi): `POST /api/submissions` trả **202 Accepted** sau **10–21 ms** ở các lần sau; lần đầu **213–247 ms** vì phải mở kết nối TCP tới RabbitMQ (khoảng 200 ms khởi tạo ban đầu). Việc chấm vẫn mất 2 giây — nhưng 2 giây đó chạy trong `Grading.Worker`, không nằm trên kết nối HTTP.
2. **Dịch vụ chấm tắt 10 phút đúng lúc 300 SV nộp bài?**
   - Bài nộp **không mất**: API vẫn nhận và trả 202; thông điệp nằm trong hàng đợi bền (`durable: true`) dưới dạng JSON bền (`Persistent = true`). Bật worker trở lại → chấm tiếp các bài tồn. Đã thử với 4 bài (`Ready = 4`) và thử restart broker: 2 thông điệp bền trong `edusubmit.grading.jobs` vẫn còn.
   - Lưu ý: nếu tắt luôn **RabbitMQ** thì API trả **500** (`BrokerUnreachableException`) — broker là thành phần hạ tầng phải vận hành cẩn thận và cần giám sát.
3. **3 tiến trình chấm cùng lúc, gửi 10 bài: mỗi bài được chấm mấy lần, ai chấm bài nào?**
   - Mỗi bài được chấm **đúng một lần** bởi **một** worker (competing consumers). Kết quả thật: W1 4 bài (1001, 1004, 1007, 1010), W2 3 bài (1002, 1005, 1008), W3 3 bài (1003, 1006, 1009); cả 10 bài đều `Graded` đúng người chấm, không trùng. Mỗi lần chạy có thể chia khác đi.

### 5. Kiến trúc trước và sau

| | Bài 5 — gRPC đồng bộ | Bài 6 — hàng đợi bất đồng bộ |
|:---|:---|:---|
| Dịch vụ chấm | `Grading.GrpcService` mở cổng 5101, HTTP/2 | `Grading.Worker` **không mở cổng**, nối ra RabbitMQ |
| Phản hồi nộp bài | 200 + điểm (thời gian chấm nằm trong phản hồi HTTP) | **202 + submissionId + statusUrl**, `status: Processing` |
| Dịch vụ chấm tắt | 503, bài **không được nhận** | 202, bài nằm chờ trong hàng đợi; bật lại chấm tiếp |
| Máy khách chờ | Toàn bộ thời gian chấm | ≈ 10–20 ms (lần đầu ≈ 200 ms) |
| Mở rộng | Cân bằng tải phía gọi | Thêm tiến trình worker là xong, không sửa API |
| Dùng cho | Việc cần kết quả ngay | Việc dài, tải đột biến, bên nhận có thể tắt |

Hàng đợi **không thay** REST/gRPC: đọc dữ liệu cần ngay vẫn dùng REST/gRPC; việc dài, làm sau mới đưa vào hàng đợi.

### 6. RabbitMQ: exchange, routing key, binding, queue

```text
Producer ──publish──▶ Exchange ──binding/routing key──▶ Queue ──deliver──▶ Consumer
(Submission.Api)      "" (mặc định)                    edusubmit.grading.jobs   (Grading.Worker)
```

| Khái niệm | Giải thích ngắn | Trong bài |
|:---|:---|:---|
| Exchange | Trạm phân loại: nhận thông điệp, quyết định chuyển vào queue nào | Default exchange `""`; BT4 thêm fanout `edusubmit.events` |
| Routing key | Nhãn địa chỉ gắn trên thông điệp | `edusubmit.grading.jobs` (với default exchange = tên queue) |
| Binding | Quy tắc nối exchange với queue | Default exchange tự nối theo tên queue; fanout queue riêng tự bind |

| Kiểu exchange | Định tuyến theo | Ví dụ trong EduSubmit | Bài giảng |
|:---|:---|:---|:---|
| Default (`""`) | Routing key = **tên queue** | Gửi thẳng việc chấm vào `edusubmit.grading.jobs` | Bài 6 |
| Direct | Routing key khớp **chính xác** | Việc chấm bài → hàng đợi chấm bài | Bài 6 |
| **Fanout** | Bỏ qua key, gửi **tất cả** queue đã nối | `SubmissionGraded` → dịch vụ thông báo, audit log... | BT4 / Bài 7 |
| Topic | Mẫu key: `*` một từ, `#` nhiều từ | `assignment.created.*` | Bài 7 |
| Headers | Header của thông điệp | Ít dùng, định tuyến phức tạp | Đọc thêm |

### 7. ACK, durable, persistent, prefetch — và Ready / Unacked

| Cơ chế | Bật bằng | Đảm bảo |
|:---|:---|:---|
| **ACK thủ công** | `autoAck: false` + `BasicAckAsync` sau khi xử lý xong | Không mất việc khi worker sập (at-least-once) |
| **Hàng đợi bền** | `QueueDeclareAsync(durable: true)` | Hàng đợi còn sau khi broker khởi động lại |
| **Thông điệp bền** | `BasicProperties { Persistent = true }` | Thông điệp ghi xuống đĩa, còn sau khi broker khởi động lại |
| **Prefetch (QoS)** | `BasicQosAsync(prefetchCount: N, global: false)` ngay sau `QueueDeclare`, trước `BasicConsume` | Mỗi worker cầm tối đa N thông điệp chưa ack → chia việc theo tốc độ thật |

**Ready** = số thông điệp đang nằm chờ trong hàng đợi, chưa giao cho ai.
**Unacked** = số thông điệp đã giao cho consumer nhưng **chưa được ack** (consumer đang giữ).
**Consumers** = số consumer đang lắng nghe hàng đợi đó.

- Worker nhận việc: `Ready` giảm 1, `Unacked` tăng 1.
- Worker xong và `BasicAck`: broker xóa thông điệp → `Unacked` giảm 1.
- Worker chết trước khi ack: kênh đóng, broker trả thông điệp về hàng đợi → `Unacked` giảm 1, `Ready` tăng 1, lần giao sau mang cờ `Redelivered = true`.
- **Nack** có hai kiểu: `requeue: true` (lỗi tạm thời — trả lại hàng đợi để thử lại) và `requeue: false` (dữ liệu hỏng — bỏ hẳn, không đoán).
- **At-least-once:** không mất việc nhưng có thể giao **trùng** (ví dụ worker xong việc rồi chết trước khi ack); chống trùng là việc của ứng dụng.

### 8. Kiểm tra cuối Phần 1 (4 câu hỏi trong giáo trình)

| Câu hỏi | Trả lời |
|:---|:---|
| 1. API trả 202 sau 10 ms. Việc chấm có nhanh hơn không? | **Không.** Chấm vẫn mất 2 giây; hàng đợi chỉ dời việc chờ khỏi kết nối HTTP sang worker. |
| 2. Tắt Grading.Worker rồi gửi 3 bài. API trả mã gì? Trang quản trị hiện gì? | **202 Accepted** cho cả 3 bài. Tab Queues: `edusubmit.grading.jobs` **Ready = 3, Unacked = 0**. (Đã thử với 4 bài: Ready = 4.) |
| 3. Worker nhận thông điệp, đang chấm thì bị tắt (chưa ack). Thông điệp đi đâu? | Quay lại hàng đợi (**Ready**), worker khác hoặc chính worker đó khi bật lại sẽ nhận, kèm cờ **Redelivered**. |
| 4. Hai worker nghe cùng một hàng đợi. Mỗi bài được mấy worker nhận? | **Một.** Các worker **chia nhau** (competing consumers). Muốn mọi bên cùng nhận một sự kiện: dùng **fanout exchange**, mỗi bên một hàng đợi riêng. |

---

## II. Phần 2 — TaskQueueDemo: lập trình RabbitMQ và Worker Service (PI 6.2)

### 1. Tám bước và kết quả thật

| Bước | Việc làm | Kết quả thật |
|:---:|:---|:---|
| 1 | Bật RabbitMQ, mở trang quản trị 15672 | RabbitMQ 4.4.2 nghe cổng 5672; plugin management 15672 (bản portable thay cho Docker) |
| 2 | Solution 3 project + gói `RabbitMQ.Client 7.2.2` | `dotnet build TaskQueueDemo.slnx` → **0 Warning, 0 Error** |
| 3 | Hợp đồng `QueueNames` + `TaskMessage` | Một hằng `"demo.task.queue"`, một record 4 trường; JSON trên dây **107 byte** |
| 4 | `MessageSender`: connection, channel, khai báo queue, publish JSON | Gửi 5 việc khi chưa có worker → `demo.task.queue 5 0 true 0` (Ready = 5) |
| 5 | Worker Service: `Host`, connection singleton, `AddHostedService` | W1, W2 chạy nền, không mở cổng HTTP |
| 6 | `QueueWorker` với `AsyncEventingBasicConsumer` + `ReceivedAsync` | Mỗi việc đến đúng một worker theo prefetch = 1 |
| 7 | ack / nack 3 trường hợp + prefetch | W1 3 việc, W2 2 việc; `tam-thoi` được giao lại; JSON hỏng bị loại |
| 8 | Cấu hình, vòng đời, tự phục hồi | Đọc appsettings / biến môi trường / tham số dòng lệnh; connection singleton |

### 2. Hợp đồng dùng chung — `Messaging.Contracts`

`TaskQueueDemo/src/Messaging.Contracts/TaskMessage.cs`:

```csharp
namespace Messaging.Contracts;

public static class QueueNames
{
    public const string TaskQueue = "demo.task.queue";
}

public sealed record TaskMessage(
    string TaskId,
    string TaskName,
    int Priority,
    DateTimeOffset CreatedAt);
```

- **Vì sao hằng số?** Gõ sai tên hàng đợi không phải lỗi biên dịch nếu viết chuỗi trực tiếp: hai bên sẽ nói chuyện ở hai nơi khác nhau, worker chờ mãi. Dùng `const` thì trình biên dịch bắt lỗi gõ sai tên.
- **Thông điệp trên dây** là JSON UTF-8, không phải nhị phân .NET:

```json
{"TaskId":"TASK-0001","TaskName":"Cham bai 1","Priority":1,"CreatedAt":"2026-12-17T08:53:17.497+00:00"}
```

→ **107 byte** đo thật cho cả 5 việc `Cham bai 1..5`, priority 1 (log `MessageSender` in đúng `107 byte`).
- Hợp đồng đóng vai trò như tệp `.proto` ở Bài 5: **một nguồn, hai bên cùng tham chiếu**.

### 3. Bước 4 — MessageSender: connection, channel, khai báo queue, publish

- **Connection** là một đường dây TCP tới broker (cổng 5672), chi phí đắt (bắt tay TCP + xác thực). **Channel** là cuộc hội thoại logic bên trong connection, chi phí rẻ. Ứng dụng thật mở **một connection** dùng suốt đời, mở channel theo việc.
- `QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: null)` là **idempotent**: bên gửi và bên nhận đều khai báo, ai chạy trước cũng được, **nhưng phải cùng tham số**. Cùng tên mà khác tham số → broker trả `406 PRECONDITION_FAILED`; muốn đổi tham số phải xóa hàng đợi trên 15672 rồi khai báo lại.
- Tuần tự hóa và publish:

```csharp
var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

var properties = new BasicProperties
{
    ContentType = "application/json", // bên nhận biết cách giải mã
    MessageId = message.TaskId,       // định danh để truy vết, chống trùng
    Persistent = true                 // ghi xuống đĩa, còn sau khi broker khởi động lại
};

// Default exchange "" định tuyến theo đúng tên queue nằm ở routingKey.
await channel.BasicPublishAsync(
    exchange: string.Empty,
    routingKey: QueueNames.TaskQueue,
    mandatory: false,
    basicProperties: properties,
    body: body);
```

Gửi xong là thoát: bên gửi **không chờ** ai xử lý — đây là `put` không chặn.

**Kết quả gửi 5 việc khi CHƯA có worker** (log thật):

```text
[15:53:17.497] Da gui TASK-0001: Cham bai 1 (uu tien 1, 107 byte)
[15:53:17.503] Da gui TASK-0002: Cham bai 2 (uu tien 1, 107 byte)
...
[15:53:17.503] Da gui TASK-0005: Cham bai 5 (uu tien 1, 107 byte)
Xong. Da dua 5 cong viec vao 'demo.task.queue' tai localhost. Khong cho ai xu ly!
--- rabbitmqctl list_queues ---
name             messages_ready  messages_unacknowledged  durable  consumers
demo.task.queue  5               0                        true     0
```

`Ready = 5`, `Unacked = 0`, `Consumers = 0`: năm việc nằm chờ, chưa ai nhận.

### 4. Bước 5–6 — Worker Service và consumer `notify`

`TaskProcessor` không mở cổng HTTP. `Host.CreateApplicationBuilder(args)` quản lý vòng đời; `Program.cs` đăng ký:

```csharp
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory
    {
        HostName = builder.Configuration["RabbitMQ:HostName"] ?? "localhost",
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };
    return factory.CreateConnectionAsync("TaskProcessor").GetAwaiter().GetResult();
});

builder.Services.AddHostedService<QueueWorker>();
```

`QueueWorker` kế thừa `BackgroundService`, viết việc trong `ExecuteAsync`:

1. Mở một channel riêng trên connection dùng chung.
2. `QueueDeclareAsync` cùng tham số với `MessageSender`.
3. `BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)` — mỗi worker chỉ cầm 1 việc chưa xong.
4. Tạo `AsyncEventingBasicConsumer`, gắn `consumer.ReceivedAsync += async (_, ea) => await HandleMessageAsync(...)`.
5. `BasicConsumeAsync(queue, autoAck: false, consumer)` — tắt tự xác nhận.
6. `await Task.Delay(Timeout.Infinite, stoppingToken)` — sống nền tới khi Ctrl+C.

Ba chi tiết đáng nhớ: `ea.Body.Span` đọc thẳng byte không chép mảng; **luôn kiểm tra `task is null`** (JSON hỏng thì từ chối, không đoán); `autoAck: false` là chìa khóa của độ tin cậy. Đây là **notify**: RabbitMQ chủ động gọi `ReceivedAsync` mỗi khi có thông điệp, worker không hỏi liên tục.

### 5. Bước 7 — ack / nack ba tình huống, prefetch và kết quả chạy thật

```text
Nhận thông điệp
 ├─ Không đọc được (JSON hỏng/null) ─▶ BasicNackAsync(tag, multiple: false, requeue: false)   // bỏ hẳn
 ├─ Lỗi tạm thời                     ─▶ BasicNackAsync(tag, multiple: false, requeue: true)    // thử lại sau
 └─ Xử lý thành công                 ─▶ BasicAckAsync(tag, multiple: false)                   // xong, broker xóa
```

`deliveryTag` lấy từ `ea.DeliveryTag`. `multiple: true` xác nhận mọi thông điệp có tag nhỏ hơn — dễ ack nhầm việc chưa làm, nên bài dùng `multiple: false`.

![TaskQueueDemo: gửi nhận, prefetch, ack/nack, ưu tiên](anh/img/1-taskqueuedemo-gui-nhan.png)

**Hai worker W1, W2 chia 5 việc (prefetch = 1, mỗi việc 2 giây):**

| Worker | Việc nhận | Kết quả |
|:---|:---|:---|
| W1 | TASK-0001 → TASK-0003 → TASK-0005 | 3 việc xong, ack; `Tong da xu ly: 3` |
| W2 | TASK-0002 → TASK-0004 | 2 việc xong, ack; `Tong da xu ly: 2` |

Sau khi xong: `demo.task.queue 0 0 true 2` — `Ready = 0`, `Unacked = 0`, 2 consumer vẫn đang chờ. Mỗi thông điệp chỉ giao cho **một** worker.

**Ba trường hợp ack/nack và PI 6.2 (log thật):**

| Ca | Lệnh / tình huống | Kết quả thật |
|:---|:---|:---|
| Xong bình thường | 5 việc `Cham bai` | W1: 0001, 0003, 0005; W2: 0002, 0004; tất cả `Xong ... -> ack` |
| Lỗi tạm thời | `MessageSender -- 1 tam-thoi` | W1 nhận `tam-thoi 1`, in `TASK-0001 loi tam thoi -> nack, requeue=true (tra lai hang doi)`; **W2** nhận `TASK-0001: tam-thoi 1 (GIAO LAI)` rồi xong và ack. (Lần giao lại có `Redelivered = true` nên worker xử lý bình thường.) |
| Thông điệp hỏng | `MessageSender -- hong` | W1 in `Thong diep hong, tu choi (nack, requeue=false): { day-khong-phai-json` — bị loại, không lặp vô hạn |
| Ưu tiên 3 | `MessageSender -- 3 gap 3` | Cả 3 việc `Priority = 3`; W1 nhận `gap 2`, W2 nhận `gap 1` và `gap 3`; log in `(uu tien 3)` và `dang xu ly 1s...` thay vì 2 giây; cả 3 xong sau đúng **1 giây** mỗi việc |

**Vì sao cần prefetch?** Không có prefetch, broker đẩy hết thông điệp `Ready` cho worker đang nối đầu tiên: một worker ôm hết, worker bật sau ngồi không; worker sập thì cả loạt quay lại. Với `prefetchCount: 1`, mỗi worker cầm 1 việc, xong mới nhận tiếp → chia theo tốc độ thật, thêm worker là có việc ngay. Prefetch **không làm worker nhanh hơn**, nó làm việc được chia công bằng hơn.

**Về `Priority`:** ở Bài 6, `Priority` chỉ được kiểm tra, in ra và dùng để giảm thời gian xử lý mức 3 xuống 1 giây. Đây **không phải** hàng đợi ưu tiên thật của RabbitMQ — muốn broker giao việc mức cao trước cần khai báo queue với `x-max-priority` (đọc thêm, ngoài phạm vi bài).

### 6. Bước 8 — cấu hình và vòng đời

`TaskProcessor/appsettings.json`:

```json
{
  "RabbitMQ": { "HostName": "localhost" },
  "Worker": {
    "Name": "W1",
    "DelaySeconds": 2,
    "PrefetchCount": 1
  }
}
```

Thứ tự ưu tiên cấu hình .NET: `appsettings.json` → biến môi trường (`$env:RabbitMQ__HostName="10.0.0.5"`) → đối số dòng lệnh (`--Worker:Name=W2`). PowerShell đặt biến bằng `$env:TEN="gia tri"`; biến chỉ sống trong cửa sổ đó.

Vòng đời đúng: **connection** tạo một lần, singleton, dùng suốt ứng dụng (có `AutomaticRecoveryEnabled = true`, thử lại mỗi 10 giây); **channel** mở theo worker/lần gửi; **dừng** khi Ctrl+C, Host hủy `stoppingToken`, kênh đóng gọn, thông điệp chưa ack tự quay về hàng đợi. Khi dừng gọn, `QueueWorker` in `Dung worker: X viec xong, Y lan nack` (đã cài trong `finally`, đếm bằng `_done` / `_nacks`).

Ngoài ra `MessageSender` nhận các lệnh thực hành:

```powershell
dotnet run --project TaskQueueDemo/src/MessageSender -- 5           # 5 viec thuong, uu tien 1
dotnet run --project TaskQueueDemo/src/MessageSender -- 1 tam-thoi  # loi tam thoi -> nack requeue=true
dotnet run --project TaskQueueDemo/src/MessageSender -- hong        # JSON hong -> nack requeue=false
dotnet run --project TaskQueueDemo/src/MessageSender -- 3 gap 3     # PI 6.2: 3 viec uu tien 3
```

### 7. Phá thử TaskQueueDemo (dự đoán trước, chạy sau)

Một số ca thử bằng project `probe` tạm đặt ngoài thư mục `Bai6` (cùng RabbitMQ local, không đưa vào bài nộp) để không làm bẩn mã nguồn demo.

| STT | Thao tác | Dự đoán | Kết quả thật | Giải thích |
|:---:|:---|:---|:---|:---|
| 1 | Đặt `autoAck: true`, tắt (kill) worker khi đang xử lý | Thông điệp **mất** | Đúng: thông điệp biến mất, `Ready = 0`, không ai nhận lại | Broker xóa thông điệp **ngay khi giao** vì cho rằng đã xong |
| 2 | `autoAck: false`, kill worker khi đang xử lý (chưa ack) | Thông điệp về lại `Ready` | Đúng: sau khi kill, hàng đợi `Ready = 1`, `Unacked = 0` | Broker chờ xác nhận; kênh đóng → giao lại cho consumer khác (thấy rõ ở BT3: `0/1` → `1/0`) |
| 3 | Khai báo lại **cùng tên** hàng đợi với `durable: false` | `406 PRECONDITION_FAILED` | `406 PRECONDITION_FAILED - inequivalent arg 'durable' ... received 'false' but current is 'true'` | Cùng tên phải cùng tham số; muốn đổi phải xóa hàng đợi rồi khai báo lại |
| 4 | Dừng broker (`rabbitmqctl stop_app`) rồi bật lại; so sánh `Persistent = true` và `false` | Bền còn, không bền mất | Sau restart: `edusubmit.grading.jobs` còn **Ready = 2** (2 thông điệp `Persistent = true`); probe gửi 1 thông điệp `Persistent = false` thì sau restart **mất** (1 → 0) | Chỉ thông điệp bền ghi xuống đĩa; hàng đợi `durable: true` vẫn tồn tại sau restart |
| 5 | Tắt RabbitMQ rồi chạy `MessageSender` | `BrokerUnreachableException` | `Unhandled exception. RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` (sau **13.462 ms**) | Không có broker thì không gửi được; client thử kết nối một lúc rồi bỏ cuộc |
| 6 | Tắt RabbitMQ rồi `POST /api/submissions` | Lỗi 500 phía API | `500` sau **4,08 giây**: `{"error":"Khong gui duoc vao RabbitMQ: BrokerUnreachableException: None of the specified endpoints were reachable"}` | API bắt lỗi publish và trả JSON rõ ràng thay vì để crash |

> **Ghi chú ca "bên nhận gõ sai tên hàng đợi":** theo lý thuyết, worker khai báo một hàng đợi mới cùng tên gõ sai và chờ mãi, trên 15672 xuất hiện hai hàng đợi; bài không có ca này trong log chạy thật nên không đưa vào cột "Kết quả thật".

### 8. Sáu kỹ thuật tối thiểu (chốt Phần 2)

| Kỹ thuật | Một dòng cần nhớ | Mã nguồn |
|:---|:---|:---|
| Connection & channel | `ConnectionFactory` → `CreateConnectionAsync` → `CreateChannelAsync` | 6.1 |
| Khai báo queue | `QueueDeclareAsync(durable: true...)` ở **cả hai bên**, cùng tham số | 6.2 |
| Tuần tự hóa & publish | JSON → UTF-8 byte; `ContentType`, `MessageId`, `Persistent`; `exchange: ""` | 6.3, 6.4 |
| Consume trong Worker Service | `BackgroundService` + `AsyncEventingBasicConsumer` + `BasicConsumeAsync` | 6.5 |
| ack / nack | `autoAck: false`; xong → ack; tạm lỗi → `requeue: true`; hỏng → `requeue: false` | 6.6 |
| Cấu hình & vòng đời | appsettings/biến môi trường; connection singleton; tự phục hồi; prefetch | 6.7–6.9 |

---

## III. Phần 3 — EduSubmit: API trả 202, worker chấm bài ở nền (PI 6.3)

### 1. Kiến trúc

```text
Sinh viên (REST Client / curl / trình duyệt)
        │  HTTP POST /api/submissions (JSON)
        ▼
Submission.Api · cổng 5000 · PRODUCER (web)
        │  BasicPublishAsync — exchange "" + routingKey "edusubmit.grading.jobs"
        │  GradingJobMessage (JSON, Persistent = true)
        ▼
RabbitMQ · cổng 5672 · queue "edusubmit.grading.jobs" (durable = true)
        │  deliver (autoAck: false)                 ▲
        ▼                                           │ PUT /api/submissions/{id}/result
Grading.Worker · CONSUMER (console, không cổng)    │ (lời giải mở rộng: báo điểm về API)
        │  chấm 2 giây → BasicAckAsync             │
        └───────────────────────────────────────────┘
        │  (BT4 / Bài 7) publish SubmissionGraded
        ▼
exchange fanout "edusubmit.events" ──▶ queue riêng "edusubmit.notification.queue" ──▶ Notification.Worker
```

- **Điểm hẹn duy nhất** giữa API và worker: tên hàng đợi (`MessagingNames.GradingQueue`) + hợp đồng thông điệp (`EduSubmit.Contracts`).
- Thông điệp `GradingJobMessage` **tự đủ** (có `SubmissionId`, `AssignmentId`, `StudentId`, `AnswerText`, `SubmittedAt`, `Priority`): worker chấm được chỉ với nội dung thông điệp, không cần gọi ngược API để lấy đề bài.
- API **không biết** worker nào chấm. Nó chỉ nhận trách nhiệm và hẹn trả lời sau qua `statusUrl`.

### 2. Vì sao trả 202 Accepted mà không phải 200 OK?

| Mã | Nghĩa | Dùng khi |
|:---|:---|:---|
| `200 OK` | Thành công, **kết quả ở ngay trong phản hồi** | `POST /api/submissions/sync-demo` (đối chứng Bài 5): `{"status":"Graded","score":8,"elapsedMs":2004}` — đo thật **2033 ms** |
| `201 Created` | Đã tạo tài nguyên, có `Location` | Tạo bài tập mới, lưu xong ngay (Bài 2) |
| `202 Accepted` | **Đã tiếp nhận**, xử lý **chưa xong**, hỏi lại sau | `POST /api/submissions` của Bài 6: `Location: /api/submissions/1004`, `{"submissionId":1004,"status":"Processing","statusUrl":"/api/submissions/1004"}` |

`202` nói đúng sự thật: API đã nhận bài, đã cấp mã, đã gửi việc vào hàng đợi, nhưng **chưa có điểm**. Trả `200` kèm điểm là nói dối hoặc bắt API chờ 2 giây. `Processing` không phải lỗi hay kết quả tạm bợ — nó là một phần của thiết kế bất đồng bộ. Máy khách hỏi lại `statusUrl` bằng `GET /api/submissions/{id}` cho tới khi thấy `Graded`.

**Số đo đối chứng thật:**

| Cách | Mã | Thời gian máy khách chờ | Kết quả trong phản hồi |
|:---|:---:|:---|:---|
| Đồng bộ `POST /api/submissions/sync-demo` | `200` | **2033 ms** (`elapsedMs: 2004`) | `status: Graded, score: 8` |
| Hàng đợi `POST /api/submissions` — lần đầu | `202` | **213–247 ms** (mở connection tới broker) | `submissionId, status: Processing, statusUrl` |
| Hàng đợi `POST /api/submissions` — các lần sau | `202` | **10–21 ms** | `submissionId, status: Processing, statusUrl` |

Việc chấm vẫn mất 2 giây (`Grading.Worker` in `Nhan #... cham 2s...` rồi 2 giây sau mới `Da cham`), nhưng thời gian đó không còn nằm trên kết nối HTTP của sinh viên.

### 3. Luồng 5 bước của một bài nộp

```text
Sinh viên          Submission.Api (:5000)            RabbitMQ (:5672)                 Grading.Worker
   │                        │                               │                               │
   │──① POST /api/submissions─────────────────────────────▶│                               │
   │                        │  cấp submissionId 1001        │                               │
   │                        │  lưu Processing               │                               │
   │◀──② 202 Accepted ──────│  Location + statusUrl         │                               │
   │   status = Processing  │                               │                               │
   │                        │──③ publish GradingJobMessage ▶│  xếp vào hàng đợi             │
   │                        │   (default exchange, JSON,    │  edusubmit.grading.jobs       │
   │                        │    Persistent = true)         │  (durable = true)             │
   │                        │                               │──④ deliver cho 1 worker ─────▶│
   │                        │                               │   (autoAck: false)            │  chấm 2 giây
   │                        │                               │                               │  (lời giải mở rộng:
   │                        │◀──────────────────────────────────────────────── PUT .../result│   báo score, gradedBy)
   │                        │                               │◀──⑤ BasicAckAsync ────────────│
   │                        │                               │  broker xóa thông điệp        │
   │──⑥ GET /api/submissions/1001 (statusUrl)─────────────▶│                               │
   │◀── 200 {"status":"Graded","score":8,"gradedBy":"W1"}──│                               │
```

- **①–②** là phần **đồng bộ** (HTTP): nhận bài, cấp mã, trả 202 — rất nhanh.
- **③–⑤** là phần **bất đồng bộ** (hàng đợi): publish, giao việc, chấm, ack — chạy nền, không giữ kết nối HTTP.
- **⑥** là vòng phản hồi mở rộng của lời giải: `Grading.Worker` gọi `PUT /api/submissions/{id}/result` để chuyển bài từ `Processing` sang `Graded`; nhờ vậy `GET statusUrl` mới thấy điểm và người chấm. Bản giáo trình dừng ở bước ⑤ (chỉ in `Da cham`, bài mãi `Processing`); giáo trình ghi chú vòng phản hồi hoàn thiện ở Bài 7.

### 4. Ready / Unacked trong EduSubmit — quan sát thật

![EduSubmit: 4 POST khi chưa có worker và Grading.Worker chấm sau](anh/img/2-edusubmit-4-post-va-worker.png)

| Thời điểm | Lệnh / log | `Ready` | `Unacked` | `Consumers` | Trạng thái bài |
|:---|:---|:---:|:---:|:---:|:---|
| Sau 4 lần POST, **chưa bật worker** | log `clean4_posts.txt`: `edusubmit.grading.jobs 4 0 true 0` | 4 | 0 | 0 | 1001–1004 `Processing` |
| W1 vừa nhận #1001, đang chấm | W1 `Nhan #1001 ... cham 2s...` | 3 | 1 | 1 | 1001 `Processing` |
| W1 chấm xong #1001, nhận tiếp #1002 | log W1 `Da cham submission 1001: score=8...`, `Nhan #1002...` | 2 | 1 | 1 | 1001 `Graded`, 1002 `Processing` |
| W1 chấm xong cả 4 | log W1 `... 1004: score=3 ... (tong 4)`; `edusubmit.grading.jobs 0 0 true 1` | 0 | 0 | 1 | 1001–1004 `Graded` bởi W1 |

Mỗi bài W1 chấm đúng 2 giây: 15:52:54 → 15:52:56 (1001, score 8), → 15:52:58 (1002, score 10), → 15:53:00 (1003, score 6), → 15:53:02 (1004, score 3). `Ready` về 0, `Unacked` về 0, hàng đợi rỗng; 4 bài đều `Graded` kèm `score` và `gradedBy: "W1"`.

### 5. Hợp đồng và các endpoint

`EduSubmit.Contracts/Messages.cs` — thêm `Priority` ở **cuối** record với giá trị mặc định `= 1` (BT1) để máy khách/worker cũ không gửi trường này vẫn chạy:

| Record | Ai → Ai | Trường |
|:---|:---|:---|
| `SubmitAssignmentRequest` | Máy khách → API (HTTP POST) | `AssignmentId`, `StudentId`, `AnswerText`, `Priority = 1` |
| `GradingJobMessage` | API → Grading.Worker (RabbitMQ) | `SubmissionId`, `AssignmentId`, `StudentId`, `AnswerText`, `SubmittedAt`, `Priority = 1` |
| `SubmissionAcceptedResponse` | API → máy khách (202) | `SubmissionId`, `Status`, `StatusUrl` |
| `SubmissionStatusResponse` | API → máy khách (GET 200) | `SubmissionId`, `Status`, `Score?`, `GradedBy?` (2 trường cuối thêm cho lời giải mở rộng) |
| `GradeResultRequest` | Grading.Worker → API (PUT, mở rộng) | `Score`, `GradedBy` |
| `SubmissionGradedEvent` | Grading.Worker → fanout (BT4) | `SubmissionId`, `AssignmentId`, `StudentId`, `Score`, `GradedBy`, `Priority`, `GradedAt` |

Hằng số: `GradingQueue = "edusubmit.grading.jobs"`, `EventsExchange = "edusubmit.events"`, `NotificationQueue = "edusubmit.notification.queue"`.

| Endpoint | Việc làm | Mã trả về |
|:---|:---|:---|
| `GET /` | Kiểm tra API sống | 200 + dòng chào |
| `POST /api/submissions` | **Ba việc:** (1) kiểm tra dữ liệu + cấp mã, lưu `Processing`; (2) publish `GradingJobMessage`; (3) trả 202 + `Location` + body | 202; thiếu `studentId`/`answerText` → 400; `priority` ngoài 1–3 → 400; JSON hỏng → 400; thiếu `Content-Type` → 415; broker lỗi → 500 |
| `GET /api/submissions/{submissionId:int}` | Máy khách hỏi lại trạng thái theo `statusUrl` | 200 (`Processing` hoặc `Graded` + `score` + `gradedBy`); không có → 404 |
| `PUT /api/submissions/{submissionId}/result` | Lời giải mở rộng: worker báo kết quả | 200; `score` ngoài 0–10 hoặc thiếu `gradedBy` → 400; không có bài → 404 |
| `POST /api/submissions/sync-demo` | Đối chứng đồng bộ kiểu Bài 5: `Task.Delay(2000)` rồi trả điểm | 200 sau ≈ 2 giây, `elapsedMs` trong body |

`RabbitMqPublisher` (đăng ký DI `AddSingleton`) gom phần gửi thông điệp: mở connection + channel, khai báo queue bền vững cùng tham số với worker, serialize JSON, đặt `ContentType = "application/json"`, `MessageId = submissionId`, `Persistent = true`, publish qua default exchange. Giống giáo trình, mỗi lần gửi mở connection mới (lần đầu ≈ 200 ms, các lần sau 10–21 ms); bản tối ưu dùng connection singleton sẽ còn 4–8 ms.

**Quy tắc chấm của `Grading.Worker`:** độ dài `answerText` quyết định điểm — `>= 80` ký tự → **10**; `>= 40` → **8**; `>= 12` → **6**; ngắn hơn → **3**. Đã đối chiếu thật: 156 ký tự → 10; 67 ký tự → 8; 16 ký tự → 6; 4 ký tự → 3.

**Vòng phản hồi mở rộng trong `Grading.Worker`:** sau khi chấm xong, worker gửi `PUT /api/submissions/{id}/result` với `HttpClient` timeout 5 giây; API trả 200 thì mới `BasicAckAsync`. Nếu API tắt hoặc lỗi → `BasicNackAsync(requeue: true)` để thử lại sau (đổi lại: worker phụ thuộc địa chỉ API — xem bảng thảo luận BT4). Thông điệp hỏng (không deserialize được) → `nack requeue=false`. Worker **không có `BasicQos`** giống hệt giáo trình (khác `TaskProcessor`).

### 6. Kết quả chạy thật 4 bài tồn đọng (giống thí nghiệm 1 của giáo trình)

1. Bật RabbitMQ + `Submission.Api` (chưa bật worker).
2. POST 4 bài — câu trả lời dài 67, 156, 16, 4 ký tự:

```text
POST SV001 -> HTTP 202 (243 ms) Location: /api/submissions/1001  {"submissionId":1001,"status":"Processing","statusUrl":"/api/submissions/1001"}
POST SV002 -> HTTP 202 (18 ms)  Location: /api/submissions/1002  {"submissionId":1002,"status":"Processing","statusUrl":"/api/submissions/1002"}
POST SV003 -> HTTP 202 (10 ms)  Location: /api/submissions/1003  {"submissionId":1003,"status":"Processing","statusUrl":"/api/submissions/1003"}
POST SV004 -> HTTP 202 (10 ms)  Location: /api/submissions/1004  {"submissionId":1004,"status":"Processing","statusUrl":"/api/submissions/1004"}
--- Hang doi ---
edusubmit.grading.jobs  4  0  true  0
```

3. Bật `Grading.Worker` (W1, mặc định 2 giây/bài):

```text
[15:52:54] [W1] Nhan #1001 (priority=1), cham 2s...
[15:52:56] [W1] Da cham submission 1001: score=8, student=SV001, priority=1 (tong 1)
[15:52:56] [W1] Nhan #1002 (priority=1), cham 2s...
[15:52:58] [W1] Da cham submission 1002: score=10, student=SV002, priority=1 (tong 2)
[15:52:58] [W1] Nhan #1003 (priority=1), cham 2s...
[15:53:00] [W1] Da cham submission 1003: score=6, student=SV003, priority=1 (tong 3)
[15:53:00] [W1] Nhan #1004 (priority=1), cham 2s...
[15:53:02] [W1] Da cham submission 1004: score=3, student=SV004, priority=1 (tong 4)
--- Kiem tra trang thai ---
{"submissionId":1001,"status":"Graded","score":8,"gradedBy":"W1"}
{"submissionId":1002,"status":"Graded","score":10,"gradedBy":"W1"}
{"submissionId":1003,"status":"Graded","score":6,"gradedBy":"W1"}
{"submissionId":1004,"status":"Graded","score":3,"gradedBy":"W1"}
--- Hang doi sau khi cham xong ---
edusubmit.grading.jobs  0  0  true  1
```

**Kết luận thí nghiệm 1:** worker tắt không làm mất bài — 202 × 4, `Ready = 4`; bật worker → `Da cham` × 4, hàng đợi về 0. Thứ tự bật không quan trọng (API và worker đều khai báo hàng đợi), chỉ RabbitMQ phải bật trước.

### 7. `requests.http` — 14 ca chạy thật (mỗi request có dòng `# Mong đợi: ...`) và kết quả

![Kiểm thử REST 14 ca và phá thử tắt RabbitMQ](anh/img/3-requests-http-va-pha-thu.png)

| STT | Ca | Kết quả thật |
|:---:|:---|:---|
| 1 | `GET /` | `200` (3 ms) + dòng chào `Submission.Api dang chay (Bai 6 - hang doi RabbitMQ)...` |
| 2 | Nộp bài hợp lệ 67 ký tự (priority mặc định 1) | `202` (213 ms) `submissionId 1001`, `status Processing`, `statusUrl /api/submissions/1001` |
| 3 | `GET /api/submissions/1001` ngay sau khi nộp | `200` (9 ms) `{"submissionId":1001,"status":"Processing","score":null,"gradedBy":null}` |
| 4 | `GET /api/submissions/9999` | `404` (2 ms) |
| 5 | **Thiếu `answerText`** | `400` (11 ms) `{"error":"studentId va answerText la bat buoc."}` — không vào hàng đợi |
| 6 | JSON hỏng `{ abc` | `400` (19 ms), body rỗng — Minimal API từ chối khi đọc body |
| 7 | BT1: `priority: 3`, câu trả lời dài 156 ký tự | `202` (10 ms) `submissionId 1002`, `status Processing` |
| 8 | BT1: `priority: 9` | `400` (17 ms) `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}` |
| 9 | BT1: `priority: 0` | `400` (2 ms) cùng thông điệp priority |
| 10 | `studentId` rỗng (`"  "`) | `400` (3 ms) `{"error":"studentId va answerText la bat buoc."}` |
| 11 | `GET /api/submissions/abc` | `404` (2 ms) — route constraint `:int` không khớp |
| 12 | `POST /api/submissions/sync-demo` (đối chứng đồng bộ) | `200` (2033 ms) `{"status":"Graded","score":8,"elapsedMs":2004}` |
| 13 | Thiếu/sai `Content-Type` (gửi `text/plain`) | `415 Unsupported Media Type` (8 ms) |
| 14 | `GET /api/submissions/1002` (priority 3) khi chưa có worker | `200` (16 ms) `status Processing`, `score null`, `gradedBy null` |
| 15 | *(ghi chú)* Tắt RabbitMQ rồi POST | `500` sau 4,08 giây `{"error":"Khong gui duoc vao RabbitMQ: BrokerUnreachableException: ..."}` — xem ảnh và mục phá thử |
| 16 | *(ghi chú)* `docker pause` RabbitMQ / chặn cổng 5672 rồi POST | Chưa chạy thật trong bài; theo giáo trình request bị treo tới hết giờ chờ vì `RabbitMqPublisher` chưa đặt timeout kết nối. Khi triển khai thật cần đặt `RequestedConnectionTimeout` / `CancellationToken` |

Sau khi bật `Grading.Worker` W1 cho hai bài còn trong hàng đợi:

```text
[15:46:19] [W1] Nhan #1001 (priority=1), cham 2s...
[15:46:21] [W1] Da cham submission 1001: score=8, student=SV001, priority=1 (tong 1)
[15:46:21] [W1] Nhan #1002 (priority=3), cham 2s...
[15:46:23] [W1] Da cham submission 1002: score=10, student=SV002, priority=3 (tong 2)
```

`GET /api/submissions/1001` → `Graded, score 8, gradedBy W1`; `GET /api/submissions/1002` → `Graded, score 10, gradedBy W1`.

### 8. Phá thử EduSubmit (dự đoán trước, chạy sau)

| STT | Thao tác | Dự đoán | Kết quả thật | Giải thích |
|:---:|:---|:---|:---|:---|
| 1 | **POST thiếu `answerText`** | (Giáo trình) 202 rồi worker lỗi, `Unacked = 1` kẹt mãi; (bài làm) chặn ở cửa vào → 400 | `400` `{"error":"studentId va answerText la bat buoc."}`, **không** vào hàng đợi | Không kiểm tra đầu vào thì worker nhận thông điệp thiếu dữ liệu, lỗi trước khi ack → kẹt `Unacked`. Bài đã kiểm tra `IsNullOrWhiteSpace` ở API (BT1) nên không bao giờ gửi việc rác vào queue |
| 2 | POST JSON hỏng `{ abc` | `400`, không vào hàng đợi | `400` (19 ms), body rỗng | Minimal API từ chối khi đọc body, handler không chạy nên không publish |
| 3 | Tắt RabbitMQ (`rabbitmqctl stop_app`) rồi POST | `500` `BrokerUnreachableException` | `500` sau **4,08 giây**: `{"error":"Khong gui duoc vao RabbitMQ: BrokerUnreachableException: None of the specified endpoints were reachable"}` | Phụ thuộc (API → broker) chuyển thành lỗi HTTP rõ ràng; API đã bắt exception quanh bước publish |
| 4 | Bật `Notification.Worker` nghe **cùng** hàng đợi với `Grading.Worker`, gửi 4 bài | Notification lấy mất một phần bài; bài đó kẹt `Processing` | Notification nhận 1013, 1015 (chỉ ghi nhật ký rồi ack, **không chấm**); W2 chấm 1012, 1014; `GET` 1013, 1015 mãi `Processing` | Một hàng đợi + nhiều consumer = **chia nhau** (competing consumers), không phải mỗi bên một bản sao. Người không làm việc lấy mất việc là việc bị mất |
| 5 | BT1: POST `priority: 9` và `priority: 0` | 400 vì ngoài 1–3 | `400` `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}` | Kiểm tra ở cửa vào; `Priority` là trường thêm ở cuối record, mặc định 1 |
| 6 | POST thiếu `Content-Type` | `415` | `415 Unsupported Media Type` (8 ms) | Binding JSON yêu cầu header đúng |
| 7 | Tắt worker, gửi 4 bài, bật worker | 202 × 4, `Ready = 4`; bật worker chấm đủ 4 bài | Đúng: 202 × 4, `Ready = 4, Unacked = 0`; W1 chấm 1001–1004 lần lượt (2 giây/bài), tất cả `Graded`, `Ready = 0` | Tách rời thời gian — worker tắt không làm mất bài |
| 8 | Kill W1 (đang chấm 10 giây) giữa chừng, bật W2 | Bài về lại `Ready`, W2 nhận cờ `GIAO LAI` | `edusubmit.grading.jobs` `0/1/1` → sau kill `1/0/0` → W2 `Nhan #1011 (priority=1) GIAO LAI, cham 2s...` → `score=6`, `Graded` bởi W2 | `autoAck: false`: chưa ack thì broker giữ; kết nối đóng → giao lại (at-least-once) |
| 9 | Khai báo cùng tên queue với `durable: false` | `406 PRECONDITION_FAILED` | `406 PRECONDITION_FAILED - inequivalent arg 'durable' ... received 'false' but current is 'true'` | Cùng tên phải cùng tham số giữa producer, worker, notification |

### 9. BT1–BT4 (đã chạy thật)

![BT1 priority, BT2 3 worker chia 10 bài, BT3 GIAO LAI](anh/img/4-bt1-bt2-bt3.png)

#### BT1 — Priority 1–3 (bắt buộc)

- Thêm `int Priority = 1` ở **cuối** `SubmitAssignmentRequest` và `GradingJobMessage`; giữ nguyên vị trí các trường cũ, có giá trị mặc định → máy khách cũ không gửi `priority` vẫn nhận priority 1.
- API kiểm tra `request.Priority is < 1 or > 3` → `400` với thông điệp `priority chi nhan 1 (thuong), 2 (cao), 3 (khan).`; thiếu `studentId`/`answerText` → `400` `studentId va answerText la bat buoc.`
- Worker in priority ở cả dòng nhận việc và dòng chấm xong: `Nhan #1002 (priority=3), cham 2s...`, `Da cham submission 1002: score=10, student=SV002, priority=3 (tong 2)`.
- Kết quả thật: `POST priority 3` → **202** (id 1002); `POST priority 9` → **400**; `POST priority 0` → **400**; thiếu `answerText` → **400**. Log W1 ngày 17/12/2026 15:46 cho thấy chấm #1001 priority 1 → score 8, #1002 priority 3 → score 10. Ảnh `3` (requests) và ảnh `4` (log worker).
- Ở EduSubmit, `Priority` **không làm thay đổi thời gian chấm** (worker vẫn `cham 2s` theo mặc định); muốn ưu tiên thật cần `x-max-priority` khi khai báo queue — chưa làm, chỉ ghi chú như giáo trình.

#### BT2 — Ba `Grading.Worker` cùng lúc, gửi 10 bài

Quy trình chạy thật (15:47:48 ngày 17/12/2026):

1. Bật API (kho in-memory rỗng), bật RabbitMQ.
2. Bật **cả ba** worker W1, W2, W3 (cùng lệnh, khác `WORKER_NAME`), đợi cả ba in `dang lang nghe hang doi edusubmit.grading.jobs`.
3. Gửi 10 bài `SV001..SV010`, mỗi câu 67 ký tự → cả 10 lần đều **202**: lần đầu 247 ms (mở connection), 9 lần sau **11–21 ms**; id 1001–1010.
4. Đợi cả ba worker chấm xong (10 bài × 2 giây, chia đều nên tổng ≈ **8 giây**, từ 15:47:48 đến 15:47:56; nếu 1 worker thì ≈ 20 giây).
5. Gọi `GET /api/submissions/1001..1010` kiểm tra trạng thái.

| Worker | Bài đã chấm | Số bài | Thời gian nhận (theo log) |
|:---|:---|:---:|:---|
| **W1** | 1001 · 1004 · 1007 · 1010 | **4** | 15:47:48 → 50 → 52 → 54 → xong 56 |
| **W2** | 1002 · 1005 · 1008 | **3** | 15:47:48 → 50 → 52 → xong 54 |
| **W3** | 1003 · 1006 · 1009 | **3** | 15:47:48 → 50 → 53 → xong 55 |
| **Tổng** | không bài nào trùng | **10** | ≈ 8 giây |

Trạng thái sau khi chấm (rút từ `GET /api/submissions/{id}`, log thật):

| Bài | Người chấm | Trạng thái | Điểm |
|:---|:---|:---|:---:|
| 1001, 1004, 1007, 1010 | W1 | Graded | 8 |
| 1002, 1005, 1008 | W2 | Graded | 8 |
| 1003, 1006, 1009 | W3 | Graded | 8 |

**Giải thích:**

- Cả ba worker cùng `BasicConsumeAsync` trên **một** hàng đợi `edusubmit.grading.jobs` → chúng là **competing consumers**: mỗi thông điệp broker chỉ giao cho **đúng một** consumer. Không có bản sao, không bài nào bị chấm hai lần.
- Cả ba worker bận 2 giây/bài như nhau và đều rảnh khi bài mới đến, nên broker giao lần lượt theo vòng: bài thứ 1 → W1, thứ 2 → W2, thứ 3 → W3, thứ 4 → W1, ... Vì 10 bài không chia hết cho 3 nên W1 được 4 bài, W2 và W3 mỗi người 3 bài. Mỗi lần chạy có thể ra 3/3/4 hoặc 4/3/3 nhưng **luôn đúng một worker chấm một bài**.
- Thêm worker **không cần sửa API**: API vẫn chỉ publish vào một hàng đợi; worker mới tự nối vào là có việc. Thời gian xấu nhất giảm từ ≈ 20 giây (1 worker) xuống ≈ 8 giây (3 worker).
- **Quan sát thật đáng nhớ:** `Grading.Worker` cố ý **không có `BasicQos` (prefetch)** giống giáo trình. Trong lần chạy đầu, nhóm bật W1 trước khi gửi 10 bài (chưa có W2, W3) → broker đẩy **toàn bộ** hàng đợi cho W1; log `bt2/W1.log` cho thấy W1 nhận liên tiếp #1001, #1002, ... còn W2 bật sau ngồi không. Vì vậy muốn có bảng 4/3/3 như trên, phải bật **cả ba worker trước rồi mới gửi 10 bài**. Nếu muốn chia công bằng bất kể thứ tự bật, thêm `BasicQosAsync(0, prefetchCount: 1, global: false)` cho `Grading.Worker` như `TaskProcessor` đã làm.

#### BT3 — Tắt worker trước khi ack, bật lại, quan sát giao lại

Kịch bản chạy thật (15:48 ngày 17/12/2026):

1. API đang chạy, chỉ bật `Grading.Worker` W1 với `WORKER_NAME=W1`, `GRADING_DELAY_SECONDS=10` (chấm chậm 10 giây để kịp quan sát).
2. `POST /api/submissions` với `SV777` (câu trả lời 12–39 ký tự → score 6) → **202** `submissionId 1011`, `Processing`.
3. W1 nhận: `[15:48:25] [W1] Nhan #1011 (priority=1), cham 10s...`. Lúc này thông điệp đã giao cho W1 nhưng **chưa ack**.
4. Kill W1 (dừng tiến trình đột ngột, không Ctrl+C).
5. Bật `Grading.Worker` W2 (mặc định 2 giây) → W2 nhận lại #1011 với cờ `GIAO LAI`, chấm xong score 6 và báo kết quả.

| Thời điểm | `edusubmit.grading.jobs` Ready | Unacked | Consumers | Trạng thái API của 1011 | Ghi chú |
|:---|:---:|:---:|:---:|:---|:---|
| Ngay sau POST, W1 vừa nhận, đang chấm 10 giây | **0** | **1** | 1 | `Processing`, score null | W1 đang giữ thông điệp, chưa ack |
| Sau khi **kill W1** | **1** | **0** | 0 | `Processing` | Kênh đóng → broker trả thông điệp về hàng đợi |
| W2 bật, nhận `#1011 (priority=1) GIAO LAI, cham 2s...` | 0 | 1 | 1 | `Processing` | `Redelivered = true` |
| W2 chấm xong và ack | **0** | **0** | 1 | `Graded`, score **6**, gradedBy **W2** | `[15:48:31] [W2] Da cham submission 1011: score=6, student=SV777, priority=1 (tong 1)` |

**Giải thích:** nhờ `autoAck: false`, broker giữ thông điệp trong trạng thái `Unacked` cho tới khi có `BasicAckAsync`. Worker chết → kết nối/kênh đóng → broker coi như chưa xong và giao lại (`Ready = 1`) cho consumer còn sống, kèm cờ `Redelivered` (`GIAO LAI` trong log). Đây là **at-least-once**: không mất bài, nhưng có thể trùng nếu worker đã chấm xong mà chết trước lúc ack. Nếu đổi sang `autoAck: true`, cùng thao tác kill này bài 1011 sẽ **mất**, không ai chấm (đã kiểm chứng ở bảng phá thử TaskQueueDemo, dòng 1).

#### BT4 — `Notification.Worker` nghe cùng hàng đợi: cả hai có cùng nhận không?

**Trả lời: KHÔNG.** Một hàng đợi có nhiều consumer là **competing consumers** — RabbitMQ giao mỗi thông điệp cho **một** consumer duy nhất, các consumer **chia nhau** việc chứ không mỗi bên nhận một bản sao. `Notification.Worker` không chấm bài, nó chỉ ghi nhật ký rồi ack — nên thông điệp nó lấy mất sẽ **không bao giờ được chấm**, bài kẹt `Processing` mãi mãi.

**Chạy thật chế độ cùng hàng đợi** (mặc định `Notification.Worker`, không tham số):

- Bật API, bật `Notification.Worker` (cùng hàng đợi `edusubmit.grading.jobs`), bật `Grading.Worker` W2, rồi gửi 4 bài SV101–SV104 (câu 67 ký tự) → 202, id 1012–1015.
- Kết quả: Notification lấy **1013, 1015** (chỉ ghi nhật ký + ack), W2 chấm **1012, 1014** (score 8). Hàng đợi `0 0 2` (2 consumer). `GET` 1013 và 1015 mãi `Processing`.

```text
[15:48:55] [Notification] Ghi nhat ky: submission 1013 cua SV102 (uu tien 1) (tong 1)
[15:48:55] [Notification] Ghi nhat ky: submission 1015 cua SV104 (uu tien 1) (tong 2)
[15:48:55] [W2] Nhan #1012 (priority=1), cham 2s...
[15:48:57] [W2] Da cham submission 1012: score=8, student=SV101, priority=1 (tong 1)
[15:48:57] [W2] Nhan #1014 (priority=1), cham 2s...
[15:48:59] [W2] Da cham submission 1014: score=8, student=SV103, priority=1 (tong 2)
```

| Bài | Notification (cùng queue) | W2 (Grading.Worker) | Trạng thái cuối |
|:---|:---|:---|:---|
| 1012 (SV101) | không nhận | chấm score 8 | `Graded` bởi W2 |
| 1013 (SV102) | **ghi nhật ký rồi ack — không chấm** | không nhận | **`Processing` (kẹt mãi)** |
| 1014 (SV103) | không nhận | chấm score 8 | `Graded` bởi W2 |
| 1015 (SV104) | **ghi nhật ký rồi ack — không chấm** | không nhận | **`Processing` (kẹt mãi)** |

Lần chạy này Notification lấy mất 2/4 bài; giáo trình ghi nhận một lần chạy khác lấy 3/4 bài — số lượng tùy thời điểm hai consumer được giao việc, nhưng kết luận không đổi: **bài vào tay Notification là mất**.

**Đề xuất sửa: dùng fanout exchange, mỗi dịch vụ một hàng đợi riêng** (đúng hướng Bài 7):

- Việc **chấm bài** là cùng một loại việc → giữ nguyên một hàng đợi, nhiều `Grading.Worker` chia nhau (competing consumers).
- Sự kiện **"bài đã chấm xong"** là thông tin nhiều dịch vụ cùng quan tâm (thông báo, audit log, SignalR...) → `Grading.Worker` phát `SubmissionGradedEvent` vào **fanout exchange** `edusubmit.events`; mỗi dịch vụ quan tâm tự khai báo **hàng đợi riêng** (ví dụ `edusubmit.notification.queue`) và bind vào exchange. Fanout sao chép sự kiện tới **mọi** hàng đợi đã bind; `Notification.Worker` không bao giờ chạm vào hàng đợi chấm bài nữa.

```csharp
// Grading.Worker — khai báo exchange (BT4) và phát sự kiện sau khi đã BasicAckAsync
await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.EventsExchange,      // "edusubmit.events"
    type: ExchangeType.Fanout, durable: true, autoDelete: false, arguments: null);

var evt = new SubmissionGradedEvent(
    job.SubmissionId, job.AssignmentId, job.StudentId, score, workerName, job.Priority, DateTimeOffset.UtcNow);
var evtBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
await channel.BasicPublishAsync(
    exchange: MessagingNames.EventsExchange, routingKey: string.Empty,
    mandatory: false, basicProperties: new BasicProperties { ContentType = "application/json", Persistent = true },
    body: evtBody);

// Notification.Worker -- fanout — hàng đợi RIÊNG gắn vào fanout exchange
await channel.ExchangeDeclareAsync(MessagingNames.EventsExchange, ExchangeType.Fanout, durable: true, autoDelete: false);
await channel.QueueDeclareAsync(MessagingNames.NotificationQueue, durable: true, exclusive: false, autoDelete: false);
await channel.QueueBindAsync(MessagingNames.NotificationQueue, MessagingNames.EventsExchange, routingKey: string.Empty);
await channel.BasicConsumeAsync(MessagingNames.NotificationQueue, autoAck: false, consumer: consumer);
```

**Chạy thật chế độ fanout** (`dotnet run --project src/Notification.Worker -- fanout`), API đã có sẵn 1012–1015 nên 3 bài mới mang id 1016–1018:

- 1016 (SV200, 156 ký tự → score 10), 1017 (SV201, 67 ký tự → score 8), 1018 (SV202, 4 ký tự → score 3) — đều 202.
- W3 chấm đủ 3 bài, tất cả `Graded` bởi W3; `Notification.Worker -- fanout` nhận đủ **3 sự kiện** `SubmissionGraded` với score/người chấm tương ứng. Hàng đợi sau khi xong: `edusubmit.grading.jobs 0 0 1`, `edusubmit.notification.queue 0 0 1`, `demo.task.queue 0 0 0`.

![BT4: cùng hàng đợi làm mất bài; fanout với hàng đợi riêng nhận đủ sự kiện](anh/img/5-bt4-va-fanout.png)

| Tiêu chí | Cùng một hàng đợi (competing consumers) | Fanout + hàng đợi riêng (pub/sub) |
|:---|:---|:---|
| Mỗi thông điệp đến | **Một** consumer duy nhất | **Mọi** hàng đợi đã bind (mỗi hàng đợi một bản sao) |
| Dùng khi | Nhiều worker cùng làm **một loại việc** (chấm bài) | Nhiều dịch vụ làm **việc khác nhau** trên cùng sự kiện (thông báo, audit, đẩy SignalR) |
| Thêm dịch vụ mới | Phải sửa/lọc trong worker, nguy cơ mất việc | Tự khai báo hàng đợi riêng, bind vào exchange — **không sửa** `Grading.Worker` |
| Kết quả thật trong bài | Notification lấy mất 1013, 1015 → kẹt `Processing` | W3 chấm đủ 1016–1018; Notification nhận đủ 3 sự kiện; tất cả `Graded` |

**So sánh hai cách worker báo kết quả (câu thảo luận 1):**

| Tiêu chí | (a) Worker gọi `PUT /api/submissions/{id}/result` | (b) Worker phát `SubmissionGraded` vào fanout |
|:---|:---|:---|
| Làm ngay trong Bài 6 | **Có** (bài đã cài, `API_BASE_URL`) | Hướng Bài 7 (bài đã cài thử ở chế độ fanout) |
| Worker phải biết | Địa chỉ API | Chỉ tên exchange |
| API tắt khi báo kết quả | Lỗi → bài nack `requeue: true`, thử lại | Sự kiện nằm chờ trong hàng đợi riêng |
| Thêm bên quan tâm mới | Phải sửa worker/API | Không sửa worker, chỉ bind thêm hàng đợi |
| Mức tách rời | Thấp hơn | Cao hơn (pub/sub) |

Trong bài, `Grading.Worker` làm **cả hai**: gọi `PUT .../result` (để `GET` thấy `Graded`, score, gradedBy) rồi phát sự kiện fanout (best-effort sau khi ack; lỗi phát sự kiện chỉ ghi log, không làm mất việc đã chấm). Muốn chắc chắn không mất sự kiện thì dùng transactional outbox hoặc phát trước khi ack — ghi chú để làm ở Bài 7.

### 10. Ghi chú kỹ thuật và giới hạn đã biết

- **Phiên bản:** .NET 10; `RabbitMQ.Client` 7.2.2; `TaskProcessor` dùng `Microsoft.Extensions.Hosting` 10.0.0 (mẫu `dotnet new worker` trên .NET 10 cần tham chiếu tường minh); `Directory.Build.props` giữ `AllowMissingPrunePackageData` như Bài 4–5. `BasicQosAsync` nhận `prefetchCount` kiểu `ushort` nên trường `_prefetchCount` khai báo `ushort`.
- **Log ASCII:** chuỗi in ra console giữ ASCII không dấu để tránh lỗi mã hóa console Windows (PowerShell 5.1); README diễn giải bằng tiếng Việt.
- **ID bài nộp:** `SubmissionStore` dùng `ConcurrentDictionary` + `Interlocked.Increment`, bắt đầu 1001, lưu trong bộ nhớ. Khởi động lại API là mất trạng thái (hệ thống thật dùng CSDL). Vì vậy nếu API restart trong lúc hàng đợi còn việc cũ, worker báo kết quả sẽ nhận 404 và `nack requeue=true` lặp lại — đây là giới hạn của kho in-memory, không phải của hàng đợi.
- **At-least-once:** có thể giao trùng khi worker chết sau khi chấm xong nhưng trước khi ack. `MarkGraded` ghi đè trạng thái theo submissionId nên cùng một kết quả báo lại không hỏng dữ liệu, nhưng hệ thống thật cần chống trùng theo `MessageId`/`submissionId` (idempotency key).
- **Không có timeout khi publish:** `RabbitMqPublisher` và `MessageSender` dùng `ConnectionFactory` mặc định; broker tắt hẳn thì báo lỗi sau vài giây (4,08 giây với POST; 13,46 giây với MessageSender), nhưng nếu gói bị "drop" im lặng (firewall/pause) request có thể treo lâu. Triển khai thật nên đặt `RequestedConnectionTimeout` và `CancellationToken`.
- **Gỡ lỗi:** theo dõi tab **Queues** (Ready/Unacked/Total) và **Connections/Channels** trên `http://localhost:15672` (guest/guest), hoặc `docker exec edusubmit-rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged durable consumers`. Log của cả ba tiến trình là nguồn đối chiếu chính.

---

## IV. Cách chạy

### 1. Bật RabbitMQ

Nếu có Docker Desktop (lệnh của giáo trình — cửa sổ 1, để chạy suốt buổi):

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Đăng nhập `http://localhost:15672` bằng `guest` / `guest`; tab **Queues** xem `Ready`, `Unacked`, `Total`. Xem nhanh bằng lệnh:

```powershell
docker exec edusubmit-rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged durable consumers
```

Nếu chưa có Docker: cài Docker Desktop (`winget install -e --id Docker.DockerDesktop`, `wsl --update`, khởi động lại máy) theo giáo trình. Bản chạy thật của bài dùng RabbitMQ 4.4.2 + Erlang 29.2 portable trong thư mục tạm, bật management plugin và dùng đúng cổng 5672 / 15672 như trên; mã nguồn không cần sửa gì.

### 2. TaskQueueDemo (dòng lệnh)

```powershell
cd Bai6

# Cửa sổ 2 — gửi 5 việc khi chưa có worker (sau đó xem tab Queues: demo.task.queue Ready = 5)
dotnet run --project TaskQueueDemo/src/MessageSender -- 5

# Cửa sổ 3 — worker W1
dotnet run --project TaskQueueDemo/src/TaskProcessor -- --Worker:Name=W1

# Cửa sổ 4 — worker W2
dotnet run --project TaskQueueDemo/src/TaskProcessor -- --Worker:Name=W2

# Thực hành ack/nack và ưu tiên
dotnet run --project TaskQueueDemo/src/MessageSender -- 1 tam-thoi
dotnet run --project TaskQueueDemo/src/MessageSender -- hong
dotnet run --project TaskQueueDemo/src/MessageSender -- 3 gap 3
```

Build kiểm tra: `dotnet build TaskQueueDemo/TaskQueueDemo.slnx` → 0 lỗi.

### 3. EduSubmit (dòng lệnh — PowerShell)

```powershell
cd Bai6

# Cửa sổ 2 — API cổng 5000 (chưa bật worker để thấy 202 + Processing + Ready = 4)
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api --urls http://localhost:5000

# Cửa sổ 3 — Grading.Worker W1 mặc định (2 giây/bài)
$env:WORKER_NAME="W1"; $env:GRADING_DELAY_SECONDS="2"; dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker

# Các worker khác: mở cửa sổ mới, đặt WORKER_NAME=W2 / W3 rồi chạy cùng lệnh
# BT3: $env:WORKER_NAME="W1"; $env:GRADING_DELAY_SECONDS="10"; dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker

# BT4 — Notification.Worker chế độ cùng hàng đợi (tái hiện lỗi chia nhau)
dotnet run --project AsyncQueueSubmissionSystem/src/Notification.Worker

# BT4 — Notification.Worker chế độ fanout (đề xuất, hàng đợi riêng)
dotnet run --project AsyncQueueSubmissionSystem/src/Notification.Worker -- fanout
```

- Mở `requests.http` bằng extension **REST Client** trong VS Code rồi bấm *Send Request* từng ca (Ca 1–14 khi RabbitMQ + API đang chạy; Ca 2–3 chạy khi worker **tắt** để thấy `Processing`; Ca 15 cần tắt RabbitMQ thủ công).
- Kiểm tra nhanh bằng curl:

```powershell
curl.exe -i http://localhost:5000/
curl.exe -i -X POST http://localhost:5000/api/submissions -H "Content-Type: application/json" -d '{\"assignmentId\":1,\"studentId\":\"SV001\",\"answerText\":\"Vong lap for gom khoi tao, dieu kien va buoc lap; re nhanh if else.\"}'
curl.exe -i http://localhost:5000/api/submissions/1001
```

- Build kiểm tra: `dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx` → 0 lỗi (cả hai solution đã build lại sau cùng: **0 Warning, 0 Error**).
- Biến môi trường worker: `RabbitMQ__HostName` (mặc định `localhost`), `WORKER_NAME` (mặc định `W1`), `GRADING_DELAY_SECONDS` (mặc định `2`), `API_BASE_URL` (mặc định `http://localhost:5000`), `PUBLISH_EVENTS` (mặc định `true`). API đọc `RabbitMq:HostName` trong `appsettings.json`.

### 4. Trong VS Code

1. Mở **thư mục `Bai6`** (File → Open Folder).
2. Cài extension **C# Dev Kit** (hoặc C#).
3. Mở **Run and Debug**, chọn một trong **13 cấu hình** có sẵn trong `.vscode/launch.json`:
   - `1. Submission.Api (5000)`
   - `2. Grading.Worker - W1 (2s)`, `3. Grading.Worker - W2 (2s)`, `4. Grading.Worker - W3 (2s)`
   - `5. Grading.Worker - W1 cham 10s (BT3)`
   - `6. Notification.Worker - cung hang doi (BT4)`, `7. Notification.Worker - fanout (de xuat BT4)`
   - `8. TaskQueueDemo - MessageSender gui 5 viec`, `9. TaskQueueDemo - MessageSender 3 gap 3`, `10. TaskQueueDemo - MessageSender tam-thoi`, `11. TaskQueueDemo - MessageSender hong`
   - `12. TaskQueueDemo - TaskProcessor W1`, `13. TaskQueueDemo - TaskProcessor W2`
4. Bấm **F5** cho từng cấu hình — VS Code tự mở terminal riêng cho mỗi tiến trình; task build nằm trong `.vscode/tasks.json` (`build taskqueue`, `build edusubmit`).
5. Thứ tự gợi ý: bật RabbitMQ trước → `1. Submission.Api` → làm `requests.http` → bật `2. Grading.Worker - W1` để thấy 4 bài tồn đọng được chấm. Với TaskQueueDemo: bật `12` và `13` trước rồi chạy `8`, hoặc chạy `8` trước để thấy `Ready = 5`.

---

## V. Tự kiểm theo 5 tiêu chí (10 điểm)

| Tiêu chí | Điểm | Minh chứng trong thư mục `Bai6` |
|:---|:---:|:---|
| 1. Chạy được | 4 | Hai solution build **0 lỗi, 0 cảnh báo**; TaskQueueDemo gửi 5 việc → `Ready = 5`, W1/W2 nhận và ack đủ, `tam-thoi` → `GIAO LAI`, JSON hỏng bị loại; `POST :5000/api/submissions` trả **202**; `Grading.Worker` in `Da cham submission ...`; BT1 priority 1–3, sai → **400**; ảnh `1`, `2`, `4` |
| 2. `requests.http` | 2 | 14 ca chạy thật + 2 ghi chú: `GET /`, nộp đúng (202), hỏi trạng thái, 404, thiếu `answerText` (400), JSON hỏng (400), priority 3 và 9/0, `studentId` rỗng, `/abc`, `sync-demo` (200 ≈ 2 s), 415, xem lại 1002; ghi chú tắt RabbitMQ → 500; ảnh `3` |
| 3. Giải thích | 2 | Mục I (vì sao cần hàng đợi, 3 hạn chế, 3 câu hỏi đầu giờ), III.2 (vì sao 202), III.3 (luồng 5 bước), III.4 + I.7 (Ready/Unacked), III.9 BT2 (bảng 4/3/3 + giải thích, kể cả quan sát không prefetch), III.9 BT4 (trả lời + bảng fanout + đoạn mã) |
| 4. Phá thử | 1 | Bảng II.7 (6 dòng) và III.8 (9 dòng), đều 4–5 cột có dự đoán trước / kết quả thật / giải thích, **có ca thiếu `answerText`** (dòng 1 bảng III.8), tắt RabbitMQ, durable mismatch, autoAck, mất thông điệp không bền, Notification lấy mất bài |
| 5. Git & PR | 1 | `git-commit-theo-buoc.ps1` tạo **10 commit** theo bước (B1–B8, E1–E7, BT4, README); `.gitignore` loại `bin/`, `obj/`, `.vs/`; tên nhánh/PR `Bai6 - DTC245200390 - Thân Tuấn Linh`; chỉ sửa trong thư mục `Bai6` |

---

## VI. Git và Pull Request

Bài làm nằm gọn trong thư mục `Bai6`. Các bước đưa lên GitHub (repo của lớp):

```powershell
# 1. Tạo nhánh riêng trong repo của lớp (đứng tại thư mục gốc repo)
git checkout -b bai6-dtc245200390

# 2. Copy thư mục Bai6 vào repo rồi commit theo bước (tối thiểu 8 commit)
git add "Thân Tuấn Linh - dtc245200390/Bai6/.gitignore"
git commit -m "Bai6 - B1: .gitignore (loai bin, obj)"
git add "Thân Tuấn Linh - dtc245200390/Bai6/TaskQueueDemo"
git commit -m "Bai6 - B2-B8: TaskQueueDemo (hop dong, MessageSender, TaskProcessor worker ack/nack/prefetch, PI 6.2)"
git add "Thân Tuấn Linh - dtc245200390/Bai6/AsyncQueueSubmissionSystem/src/EduSubmit.Contracts" "Thân Tuấn Linh - dtc245200390/Bai6/AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx" "Thân Tuấn Linh - dtc245200390/Bai6/AsyncQueueSubmissionSystem/Directory.Build.props"
git commit -m "Bai6 - E1-E2: solution AsyncQueueSubmissionSystem + EduSubmit.Contracts"
git add "Thân Tuấn Linh - dtc245200390/Bai6/AsyncQueueSubmissionSystem/src/Submission.Api"
git commit -m "Bai6 - E3: Submission.Api tra 202 + RabbitMqPublisher + BT1 priority"
git add "Thân Tuấn Linh - dtc245200390/Bai6/AsyncQueueSubmissionSystem/src/Grading.Worker"
git commit -m "Bai6 - E4-E5: Grading.Worker cham nen + bao ket qua + BT1 in priority"
git add "Thân Tuấn Linh - dtc245200390/Bai6/AsyncQueueSubmissionSystem/src/Notification.Worker"
git commit -m "Bai6 - E6 + BT4: Notification.Worker cung hang doi + fanout + su kien"
git add "Thân Tuấn Linh - dtc245200390/Bai6/requests.http" "Thân Tuấn Linh - dtc245200390/Bai6/README.md" "Thân Tuấn Linh - dtc245200390/Bai6/anh" "Thân Tuấn Linh - dtc245200390/Bai6/.vscode" "Thân Tuấn Linh - dtc245200390/Bai6/git-commit-theo-buoc.ps1"
git commit -m "Bai6 - E7: requests.http, README, anh minh chung, VS Code, script commit"

# 3. Đẩy nhánh và tạo PR tên "Bai6 - dtc245200390 - Thân Tuấn Linh"
git push -u origin bai6-dtc245200390
```

Hoặc chạy script tự động (10 commit, mỗi bước một commit, bỏ qua bước không có thay đổi):

```powershell
cd Bai6
Set-ExecutionPolicy -Scope Process Bypass -Force
.\git-commit-theo-buoc.ps1          # repo da clone san (dat Bai6 trong repo)
.\git-commit-theo-buoc.ps1 -Init    # tao repo moi ngay tai Bai6
```

> **Ghi chú trung thực:** máy làm bài không có `git` trong PATH nên **script chưa được chạy thật** tại đây; script được viết theo đúng mẫu Bài 5 và các đường dẫn đã đối chiếu với cây thư mục thực tế. Khi đưa vào repo lớp, chạy script hoặc các lệnh `git add/commit` ở trên rồi kiểm tra `git log --oneline` (≥ 8 commit) và `git status` (không có `bin/`, `obj/`, tệp rác). Tên PR: **`Bai6 - dtc245200390 - Thân Tuấn Linh`**.

Kiểm tra trước khi nộp: `dotnet build` cả hai solution đều **0 lỗi**; thư mục `Bai6/anh` có đủ 6 ảnh minh chứng (CD1, CD2, PT1–PT4) và `Bai6/anh/img` có 5 ảnh log gốc; `README.md`, `requests.http`, `.vscode/launch.json` không bị `.gitignore` loại (`.gitignore` có ngoại lệ `!.vscode/launch.json`, `!.vscode/tasks.json`).

---

## VII. Kết luận — sáu ý mang theo

1. **Hàng đợi tách bên gửi và bên nhận về thời gian:** không chờ nhau, không cần chạy cùng lúc. RPC là liên kết chặt; hàng đợi là tách rời thời gian.
2. **Dùng hàng đợi khi** việc dài, bên nhận có thể tắt, tải đột biến, không được mất dữ liệu. **Cần ngay thì dùng REST/gRPC.**
3. **RabbitMQ:** producer → exchange → queue → consumer; Bài 6 dùng default exchange `""`, `routingKey` = tên queue; muốn nhiều bên cùng nhận một sự kiện thì dùng **fanout exchange + hàng đợi riêng cho từng bên**.
4. **Code:** connection (lâu dài) → channel → `QueueDeclare` (cùng tham số ở hai bên) → JSON thành UTF-8 byte → `BasicPublishAsync` kèm `ContentType`, `MessageId`, `Persistent`.
5. **Worker:** `BasicConsumeAsync` với `autoAck: false`; xong mới `BasicAck`; lỗi tạm → `nack requeue: true`; hỏng → `nack requeue: false`; prefetch chia việc; connection singleton, tự phục hồi.
6. **EduSubmit:** API trả **202 + statusUrl** sau ≈ 10–20 ms (lần đầu ≈ 200 ms), worker chấm sau; nhiều worker chia việc (4/3/3, mỗi bài đúng một người); worker chết giữa chừng → `GIAO LAI`; **at-least-once** — không mất nhưng có thể trùng, chống trùng là việc của ứng dụng.

> **Bài sau (Bài 7):** event-driven và pub/sub — `Grading.Worker` phát sự kiện `SubmissionGraded` vào fanout exchange, nhiều dịch vụ (Notification + SignalR, Audit log) cùng nghe, trình duyệt nhận điểm ngay. Phần fanout của BT4 trong bài này chính là tiền đề cho Bài 7.

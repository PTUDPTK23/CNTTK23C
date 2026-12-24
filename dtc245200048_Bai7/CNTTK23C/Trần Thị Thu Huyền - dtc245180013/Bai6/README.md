# Bài 6: Xử lý bất đồng bộ với hàng đợi RabbitMQ và Worker Service

> **Môn học:** Phát triển ứng dụng phân tán — Đại học Công nghệ Thông tin và Truyền thông (ICTU)  
> **Nội dung thực hành:** Từ Slide 29 đến Slide 68 (`TaskQueueDemo` & `AsyncQueueSubmissionSystem`, Bài tập BT1–BT4, Luyện tập PI 6.2, Phá thử và Minh chứng chạy thật trên máy).

---

## 1. Cấu trúc thư mục

```text
Bài 6/
├── .gitignore
├── README.md
├── screenshots/                                  # Ảnh chụp minh chứng chi tiết (UI, log, full code)
├── anh/                                          # Ảnh chuẩn nộp bài: CD1, CD2, PT1..PT4
├── TaskQueueDemo/                                # Phần 2 (PI 6.2): Demo hàng đợi & Worker Service
│   ├── TaskQueueDemo.slnx
│   └── src/
│       ├── Messaging.Contracts/TaskMessage.cs    # Hợp đồng dùng chung (QueueNames + TaskMessage)
│       ├── MessageSender/Program.cs              # Producer (Console)
│       └── TaskProcessor/                        # Consumer (Worker Service, prefetch, ack/nack)
│           ├── Program.cs
│           ├── QueueWorker.cs
│           └── appsettings.json
└── AsyncQueueSubmissionSystem/                   # Phần 3 (PI 6.3): EduSubmit chấm bài nền (BT1–BT4)
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http                             # 10 ca kiểm thử HTTP (GET /, 202, 200, 404, 400, sync-demo...)
    └── src/
        ├── EduSubmit.Contracts/Messages.cs       # MessagingNames + 5 record (đã thêm Priority cho BT1)
        ├── Submission.Api/Program.cs             # Web API cổng 5000 (trả 202 Accepted + validation BT1)
        ├── Grading.Worker/Program.cs             # Worker chấm bài nền (BT1–BT3, autoAck=false, prefetch=1)
        └── Notification.Worker/Program.cs        # Worker ghi nhật ký nghe chung queue (BT4)
```

---

## 2. Hướng dẫn cài đặt và chạy thử (3 cửa sổ)

### Bước 1: Bật RabbitMQ bằng Docker (Cửa sổ 1)
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```
Mở trang quản trị **http://localhost:15672** và đăng nhập bằng `guest` / `guest`.

![RabbitMQ Management Overview](screenshots/01_rabbitmq_overview.png)

### Bước 2: Build 0 lỗi cả hai solution
```powershell
dotnet build TaskQueueDemo/TaskQueueDemo.slnx
dotnet build AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx
```

### Bước 3: Chạy EduSubmit đủ 3 cửa sổ
- **Cửa sổ 1 (RabbitMQ):** container `edusubmit-rabbitmq` đang chạy cổng `5672` & `15672`.
- **Cửa sổ 2 (Submission.Api — cổng 5000):**
  ```powershell
  dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api
  ```
- **Cửa sổ 3 (Grading.Worker):**
  ```powershell
  $env:WORKER_NAME="W1"; $env:API_BASE_URL="http://localhost:5000"
  dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
  ```

---

## 3. Giải thích kiến trúc & các khái niệm cốt lõi

### 3.1. Vì sao `POST /api/submissions` trả về `202 Accepted` (thay vì `200 OK` hay `201 Created`)?

| Mã HTTP | Ý nghĩa | Khi nào dùng trong EduSubmit | Thời gian phản hồi đo thật |
| :--- | :--- | :--- | :--- |
| **200 OK** | Xử lý xong hoàn toàn, kết quả nằm ngay trong response | `GET /api/submissions/{id}`, `POST /api/submissions/sync-demo` | **2.025 ms** (phải chờ chấm 2 giây) |
| **201 Created** | Đã tạo mới và hoàn tất lưu tài nguyên ngay | Tạo bài tập mới (Bài 2) | Nhanh |
| **202 Accepted** | **Đã tiếp nhận yêu cầu, công việc đang xử lý ở nền**, hỏi lại sau qua `statusUrl` | `POST /api/submissions` (Bài 6) | **53–56 ms** (sau lần warm-up đầu tiên) |

- Hàng đợi **không làm việc chấm bài nhanh hơn** (chấm vẫn mất 2 giây), mà **chuyển thời gian chờ ra khỏi kết nối HTTP** sang tiến trình nền (`Grading.Worker`).
- Trạng thái `"Processing"` là một phần thiết kế bất đồng bộ chuẩn mực: máy khách nhận ngay `submissionId` và `Location: /api/submissions/{id}` mà không lo nghẽn luồng chính hay timeout khi cả lớp nộp bài sát hạn.

### 3.2. Sơ đồ luồng 5 bước của EduSubmit chấm bài nền

```mermaid
flowchart LR
    C["Sinh viên / Máy khách"] -->|"1. POST /api/submissions (Đồng bộ HTTP)"| API["Submission.Api :5000 (Producer)"]
    API -->|"2. Trả 202 Accepted + submissionId + statusUrl"| C
    API -->|"3. BasicPublishAsync (GradingJobMessage JSON)"| Q["RabbitMQ :5672 — Queue: edusubmit.grading.jobs"]
    Q -->|"4. Deliver (notify, autoAck=false, prefetch=1)"| W["Grading.Worker (Consumer)"]
    W -->|"5. Chấm 2s -> PUT result -> BasicAckAsync (xóa tin)"| Q
```

1. **Bước 1 (Đồng bộ):** Máy khách gửi `POST /api/submissions` kèm `assignmentId`, `studentId`, `answerText`, `priority`.
2. **Bước 2 (Đồng bộ):** `Submission.Api` kiểm tra hợp lệ (BT1), cấp `submissionId` (bắt đầu từ `1001`), lưu trạng thái `"Processing"` vào `SubmissionStore`, đẩy thông điệp vào hàng đợi rồi trả ngay **`202 Accepted`** kèm header `Location` và `statusUrl`.
3. **Bước 3 (Bất đồng bộ — Publish):** `RabbitMqPublisher` tuần tự hóa `GradingJobMessage` sang JSON UTF-8 với `Persistent = true`, gửi qua default exchange `""` với `routingKey = "edusubmit.grading.jobs"`.
4. **Bước 4 (Bất đồng bộ — Deliver):** RabbitMQ chủ động đẩy (`notify`) thông điệp tới một `Grading.Worker` đang rảnh (mỗi worker chỉ cầm tối đa 1 việc nhờ `BasicQosAsync(0, 1, false)`).
5. **Bước 5 (Chấm & ACK):** `Grading.Worker` chấm điểm (giả lập 2 giây), cập nhật kết quả và **chỉ gọi `BasicAckAsync` sau khi chấm xong** để broker xóa thông điệp khỏi hàng đợi.

### 3.3. Ý nghĩa của `Ready` và `Unacked` trong RabbitMQ Management UI

| Chỉ số trên tab Queues | Ý nghĩa | Trường hợp quan sát thực tế |
| :--- | :--- | :--- |
| **Ready** | Số thông điệp đang nằm chờ trong hàng đợi, **chưa được giao** cho worker nào | Tắt worker và gửi 4 bài → `Ready = 4, Unacked = 0` |
| **Unacked** | Số thông điệp **đã giao cho worker**, worker đang xử lý nhưng **chưa gửi `BasicAckAsync`** | Chạy 3 worker (`prefetch=1`) với 10 bài → `Ready = 7, Unacked = 3` |
| **Total** | Tổng số thông điệp hiện có trong hàng đợi (`Ready + Unacked`) | Về `0` khi mọi bài đã được chấm và ACK |

---

## 4. Minh chứng chạy thật Phần 2: `TaskQueueDemo` (Slide 29–44)

### 4.1. Gửi 5 việc khi chưa có worker (`Ready = 5`, `Unacked = 0`)
Chạy `dotnet run --project src/MessageSender -- 5` khi chưa bật `TaskProcessor`: toàn bộ 5 thông điệp bền (`durable: true`, `Persistent = true`) nằm chờ an toàn trong `demo.task.queue`.

![TaskQueueDemo Ready=5 trên RabbitMQ UI](screenshots/02_taskqueue_ready5_ui.png)

### 4.2. Hai worker (`W1`, `W2`) chia 5 việc + ACK/NACK 3 trường hợp + Luyện tập PI 6.2 (`3 gap 3`)
- 5 việc ban đầu được chia đều cho 2 worker không trùng lặp (`W1`: TASK-0002, 0003; `W2`: TASK-0001, 0004, 0005).
- Lỗi tạm thời (`1 tam-thoi`): `W2` gọi `BasicNackAsync(..., requeue: true)` → `W1` nhận lại với cờ `(GIAO LAI)` và xử lý thành công → `ack`.
- Thông điệp hỏng (`hong`): `W2` bắt `JsonException`, gọi `BasicNackAsync(..., requeue: false)` để loại bỏ vĩnh viễn, không gây lặp vô hạn.
- Luyện tập PI 6.2 (`3 gap 3`): `MessageSender` truyền đối số thứ 3 (`Priority = 3`), `TaskProcessor` in `(uu tien 3)` và rút ngắn thời gian xử lý còn **1 giây** thay vì 2 giây.

![Log chạy thật TaskQueueDemo](screenshots/03_taskqueue_sender_and_2workers.png)

![Tab Channels 2 worker Prefetch=1 Unacked=1](screenshots/14_taskqueue_channels_unacked_ui.png)

---

## 5. Minh chứng chạy thật Phần 3: `AsyncQueueSubmissionSystem` (EduSubmit)

### 5.1. API trả `202 Accepted` khi chưa có worker (`Ready = 4`) → Bật worker chấm tồn đọng
- Gửi 4 lần `POST /api/submissions` khi chưa bật `Grading.Worker`: cả 4 lần đều trả **`202 Accepted`** (53–56 ms), `GET /api/submissions/1001` trả `200 OK` (`Processing`), `GET /api/submissions/9999` trả `404 NotFound`, `POST /api/submissions/sync-demo` mất **2.025 ms**.
- Trên RabbitMQ UI: `edusubmit.grading.jobs` hiển thị **`Ready = 4, Unacked = 0, Total = 4`**.
- Khi bật `Grading.Worker`, 4 bài tồn đọng (`1001..1004`) tự động được chấm lần lượt (mỗi bài 2 giây) và hàng đợi về `0`.

![EduSubmit Ready=4 trên RabbitMQ UI](screenshots/04_edusubmit_ready4_ui.png)

![Log chạy thật Submission.Api và Grading.Worker](screenshots/05_edusubmit_api_and_worker.png)

### Minh chứng chạy đúng tổng hợp (`anh/CD1.png` & `anh/CD2.png`)

- **`CD1` — Terminal các project chạy đúng (`Submission.Api :5000`, `POST 202` / `GET 200`, `Grading.Worker W1 & W2`):**

![CD1 - Terminal các project chạy đúng](anh/CD1.png)

- **`CD2` — Trang RabbitMQ Management `15672` tab Queues thấy cả `Ready` và `Unacked` (`edusubmit.grading.jobs`: `Ready = 3`, `Unacked = 2`, `Total = 5`):**

![CD2 - Trang RabbitMQ Queues thấy Ready và Unacked](anh/CD2.png)

---

### 5.2. Bài tập 1 (Bắt buộc): Thêm `Priority` (1–3) và kiểm tra đầu vào trả `400 Bad Request`
- Thêm `int Priority = 1` ở **cuối** record `SubmitAssignmentRequest` và `GradingJobMessage` để tương thích ngược với máy khách cũ.
- `Submission.Api` kiểm tra ngay ở cửa vào:
  - `priority = 3` → **`202 Accepted`**, worker log `[W1] Nhan #1005 (priority=3), cham 2s...` → `Da cham submission 1005: score=10, student=SV101, priority=3`.
  - `priority = 9` → **`400 Bad Request`** (`{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`).
  - Thiếu `answerText` → **`400 Bad Request`** (`{"error":"studentId va answerText la bat buoc."}`).
  - JSON hỏng `{ abc` → **`400 Bad Request`** (không vào hàng đợi).

![Log chạy thật BT1](screenshots/06_bt1_priority_validation.png)

---

### 5.3. Bài tập 2: 3 `Grading.Worker` cùng lúc chia 10 bài (Competing Consumers)

Chạy đồng thời 3 tiến trình `W1`, `W2`, `W3` (`prefetchCount = 1`) và gửi liên tiếp 10 bài (`1006` → `1015`):
- Lúc đang chạy, RabbitMQ UI ghi nhận **`Ready = 7, Unacked = 3, Total = 10`** (mỗi worker cầm đúng 1 bài).
- Tổng thời gian chấm 10 bài giảm từ ~20 giây (1 worker) xuống ~8 giây (3 worker) mà **không cần sửa một dòng code nào ở `Submission.Api`**.

| Worker | Danh sách bài đã chấm (đo thật trên máy) | Số bài |
| :--- | :--- | :---: |
| **W1** | `1007`, `1010`, `1013` | **3** |
| **W2** | `1006`, `1009`, `1012`, `1015` | **4** |
| **W3** | `1008`, `1011`, `1014` | **3** |
| **Tổng cộng** | **10 bài — mỗi bài được chấm đúng 1 lần, không trùng lặp** | **10** |

**Giải thích:** Nhiều consumer cùng đăng ký lắng nghe một hàng đợi duy nhất tạo thành mô hình **Competing Consumers** (các bên tiêu thụ cạnh tranh). Nhờ thiết lập `BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false)`, RabbitMQ chỉ giao thêm 1 thông điệp cho worker khi worker đó đã `ACK` thông điệp trước, giúp tải được chia công bằng theo tốc độ thực tế của từng worker.

![RabbitMQ UI BT2: Ready=7 Unacked=3](screenshots/07_bt2_3workers_ui.png)

![Log chạy thật BT2: 3 workers chia 10 bài](screenshots/08_bt2_3workers_logs.png)

---

### 5.4. Bài tập 3: Tắt worker trước khi ACK — Quan sát `Ready/Unacked` và cờ `GIAO LAI`

Thực nghiệm với `GRADING_DELAY_SECONDS=25` trên `W1`:
1. Gửi bài `#1001`, `W1` nhận bài và đang chấm (chưa gọi `BasicAckAsync`) → Tab Queues hiển thị **`Ready = 0, Unacked = 1`**.
2. Tắt đột ngột tiến trình `W1` trước khi chấm xong → Kết nối TCP đóng, RabbitMQ lập tức đưa thông điệp chưa ACK quay lại hàng đợi → Tab Queues chuyển thành **`Ready = 1, Unacked = 0`**.
3. Bật `W2` → `W2` nhận lại đúng bài `#1001` với cờ **`ea.Redelivered == true`** (log in **`GIAO LAI`**), chấm xong và `ACK` thành công.

**Ảnh trước khi tắt W1 (`Ready = 0, Unacked = 1`):**
![BT3 trước khi tắt W1: Unacked=1](screenshots/09_bt3_unacked_before_kill_ui.png)

**Ảnh sau khi tắt W1 (`Ready = 1, Unacked = 0`):**
![BT3 sau khi tắt W1: Ready=1](screenshots/10_bt3_ready_after_kill_ui.png)

**Log chạy thật W1 bị tắt và W2 nhận `GIAO LAI`:**
![Log chạy thật BT3](screenshots/11_bt3_redelivered_logs.png)

> **Kết luận:** Cơ chế `autoAck: false` kết hợp gọi `BasicAckAsync` sau khi xử lý xong đảm bảo ngữ nghĩa **ít nhất một lần (at-least-once)** — không bao giờ mất bài khi worker sập giữa chừng.

---

### 5.5. Bài tập 4: `Notification.Worker` nghe CÙNG hàng đợi — Kết quả & Đề xuất sửa bằng Fanout Exchange

**Kết quả chạy thật (gửi 4 bài `1017, 1018, 1019, 1020` khi cả `Grading.Worker` và `Notification.Worker` cùng lắng nghe `edusubmit.grading.jobs`):**
- **Hai worker KHÔNG cùng nhận được 4 bài**, mà **chia nhau** theo cơ chế competing consumers.
- Cụ thể: `Notification.Worker` (xử lý nhanh 0.5s) lấy mất **3/4 bài** (`1018`, `1019`, `1020`) và `ACK` xóa luôn khỏi hàng đợi; `Grading.Worker` chỉ nhận được **1 bài** (`1017`).
- Kết quả gọi `GET /api/submissions/{id}`: chỉ bài `1017` chuyển sang `"Graded"`, còn 3 bài `1018, 1019, 1020` bị kẹt ở trạng thái `"Processing"` **mãi mãi**!

![Log chạy thật BT4](screenshots/12_bt4_notification_competing.png)

**Đề xuất cách sửa (Fanout Exchange — kiến trúc Event-Driven / Pub-Sub ở Bài 7):**
- **Nguyên tắc:** Một hàng đợi chỉ nên dùng chung cho nhiều worker làm **cùng một loại công việc** (nhiều bản sao `Grading.Worker`). Khi có nhiều dịch vụ làm **công việc khác nhau** cùng quan tâm tới một sự kiện, tuyệt đối **không dùng chung một queue**.
- **Giải pháp:** Sau khi `Grading.Worker` chấm xong, nó phát sự kiện `SubmissionGraded` tới một **Fanout Exchange** (ví dụ `edusubmit.events`). Mỗi dịch vụ quan tâm (`Notification.Worker`, `AuditLog.Worker`, `SignalR.Gateway`...) sẽ khai báo **một hàng đợi riêng** và bind vào Fanout Exchange đó. Exchange sẽ **sao chép** sự kiện tới tất cả các hàng đợi đã bind, đảm bảo cả dịch vụ chấm bài lẫn dịch vụ thông báo đều nhận đủ 100% thông điệp mà không tranh giành nhau.

```mermaid
flowchart LR
    API["Submission.Api"] -->|"GradingJobMessage"| QG["Queue: edusubmit.grading.jobs"]
    QG --> GW["Grading.Worker (1..N bản sao)"]
    GW -->|"Sự kiện SubmissionGraded"| EX["Fanout Exchange: edusubmit.graded.events"]
    EX --> QN["Queue riêng: edusubmit.notifications"]
    EX --> QA["Queue riêng: edusubmit.audit.logs"]
    QN --> NW["Notification.Worker"]
    QA --> AW["Audit.Worker"]
```

---

## 6. Phá thử (Break Tests — Dự đoán vs Kết quả thật)

### 6.1. Phá thử `TaskQueueDemo` (Slide 42)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật trên máy | Giải thích |
| :--- | :--- | :--- | :--- |
| Đặt `autoAck: true`, tắt worker khi đang xử lý | Thông điệp đang làm dở sẽ bị mất | Thông điệp **MẤT** khỏi hàng đợi, không worker nào nhận lại | Broker xóa thông điệp ngay lúc giao đi mà không chờ worker xử lý xong |
| Quên gọi `BasicAckAsync` (khi `autoAck: false`) | `Unacked` sẽ tăng và không giảm | `Unacked` giữ nguyên không giảm; tắt worker → quay về `Ready` | Broker giữ trạng thái chưa xác nhận cho tới khi kết nối đóng hoặc nhận được ACK |
| Bên nhận gõ sai tên hàng đợi (`demo.task.queu`) | Worker không báo lỗi nhưng không nhận được tin | Không báo lỗi; worker chờ mãi; RabbitMQ xuất hiện **2 hàng đợi** | `QueueDeclareAsync` có tính idempotent: tên khác sẽ tự động tạo hàng đợi mới |
| Khai báo lại hàng đợi đang có với `durable: false` | RabbitMQ từ chối vì sai cấu hình cũ | Trả lỗi **`406 PRECONDITION_FAILED`** (`inequivalent arg 'durable'`) | Hàng đợi cùng tên bắt buộc phải khớp mọi tham số; muốn đổi phải xóa queue cũ |
| `docker restart edusubmit-rabbitmq` | Thông điệp có `Persistent = true` sẽ còn | Thông điệp `Persistent = true` trong queue `durable: true` **vẫn còn**; transient bị mất | Chỉ thông điệp bền trong hàng đợi bền mới được ghi xuống đĩa |
| Tắt RabbitMQ rồi chạy `MessageSender` | Không kết nối được broker và ném ngoại lệ | Ném **`BrokerUnreachableException`** | Producer không thể gửi thông điệp khi broker dừng hoạt động |

**Ảnh minh chứng Phá thử trên RabbitMQ UI (quên `BasicAckAsync` → `Unacked = 3` và gõ sai tên queue → 2 hàng đợi):**

![Phá thử quên BasicAckAsync Unacked=3](screenshots/15_phathu_unacked_stuck_ui.png)

![Phá thử gõ sai tên hàng đợi](screenshots/16_phathu_2_queues_typo_ui.png)

### 6.2. Phá thử `EduSubmit` (`AsyncQueueSubmissionSystem` — Slide 59)

| Ca | Thao tác | Dự đoán trước khi chạy | Kết quả thật trên máy | Ảnh | Giải thích |
| :--- | :--- | :--- | :--- | :---: | :--- |
| **PT1** | **POST thiếu `answerText`** *(ca bắt buộc)* | Nếu chưa validate sẽ vào queue gây lỗi worker; sau khi validate BT1 sẽ trả 400 | API chặn ngay ở cửa vào, trả **`400 Bad Request`** (`{"error":"studentId va answerText la bat buoc."}`); `rabbitmqctl list_queues` xác nhận `Ready = 0, Unacked = 0` (không đẩy tin hỏng vào queue) | ![PT1](anh/PT1.png) | Validation ở API ngăn "poison message" đi vào hàng đợi; ở worker cũng bọc `BasicNackAsync(requeue: false)` để phòng vệ 2 lớp |
| **PT2** | **POST JSON hỏng `{ abc`** | Minimal API không parse được JSON và trả 400 | Trả **`400 Bad Request`** (`BadHttpRequestException: Failed to read parameter "SubmitAssignmentRequest request"`), `Ready = 0` | ![PT2](anh/PT2.png) | ASP.NET Core từ chối ngay ở bước đọc/deserialize HTTP body, không đưa vào hàng đợi |
| **PT3** | **Tắt RabbitMQ (`docker stop`) rồi POST** | API không publish được và báo lỗi 500 | Trả **`500 Internal Server Error`** (`RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable`) | ![PT3](anh/PT3.png) | Dù đã tách rời khỏi `Grading.Worker`, API vẫn phụ thuộc vào broker RabbitMQ |
| **PT4** | **Khai báo lại `demo.task.queue` với `durable: false`** | RabbitMQ từ chối vì không khớp tham số `durable: true` đã khai báo trước đó | Ném **`OperationInterruptedException`** mã **`406 PRECONDITION_FAILED`** (`inequivalent arg 'durable' for queue 'demo.task.queue' in vhost '/': received 'false' but current is 'true'`) | ![PT4](anh/PT4.png) | Hàng đợi cùng tên bắt buộc phải khớp mọi tham số; muốn đổi phải xóa queue cũ trên 15672 |

![Minh chứng chạy thật các ca phá thử](screenshots/13_break_tests_real.png)

---

## 7. Minh chứng Full Code (Chụp rõ nét, không tràn chữ)

<details>
<summary><b>Nhấn để xem toàn bộ ảnh chụp mã nguồn (8 tệp chính)</b></summary>

1. **`TaskQueueDemo/src/Messaging.Contracts/TaskMessage.cs`**
   ![Code TaskMessage.cs](screenshots/code_01_taskmessage.png)
2. **`TaskQueueDemo/src/MessageSender/Program.cs`**
   ![Code MessageSender](screenshots/code_02_messagesender.png)
3. **`TaskQueueDemo/src/TaskProcessor/QueueWorker.cs`**
   ![Code QueueWorker](screenshots/code_03_queueworker.png)
4. **`AsyncQueueSubmissionSystem/src/EduSubmit.Contracts/Messages.cs`**
   ![Code EduSubmit.Contracts](screenshots/code_04_edusubmit_contracts.png)
5. **`AsyncQueueSubmissionSystem/src/Submission.Api/Program.cs`**
   ![Code Submission.Api](screenshots/code_05_submission_api.png)
6. **`AsyncQueueSubmissionSystem/src/Grading.Worker/Program.cs`**
   ![Code Grading.Worker](screenshots/code_06_grading_worker.png)
7. **`AsyncQueueSubmissionSystem/src/Notification.Worker/Program.cs`**
   ![Code Notification.Worker](screenshots/code_07_notification_worker.png)
8. **`AsyncQueueSubmissionSystem/requests.http`**
   ![Code requests.http](screenshots/code_08_requests_http.png)

</details>

---

## 8. Tóm tắt trả lời câu hỏi ôn tập & thảo luận (Slide 3, 63, 64, 67, 68)

1. **Chấm 1 bài mất 2 giây — Bài 5 (gRPC đồng bộ) vs Bài 6 (hàng đợi):** Đồng bộ chờ trọn **~2.025 ms** (`200 OK`); hàng đợi nhận **`202 Accepted` sau ~53 ms**. Việc chấm vẫn mất 2 giây nhưng đã được chuyển sang `Grading.Worker`.
2. **Dịch vụ chấm tắt 10 phút lúc 300 sinh viên nộp bài:** Bài 5 trả `503` (mất lượt nộp); Bài 6 vẫn trả `202 Accepted`, 300 bài nằm an toàn trong hàng đợi bền (`durable: true`, `Persistent = true`), bật worker lại là tự động chấm hết.
3. **3 worker chạy cùng lúc, gửi 10 bài:** Mỗi bài chỉ giao cho **đúng 1 worker** (đo thật: `3 / 4 / 3`, không trùng). Nếu worker sập trước ACK, broker tự động giao lại cho worker khác (`GIAO LAI`).
4. **So sánh REST nội bộ vs gRPC vs Hàng đợi:**
   - **REST nội bộ / gRPC:** Đồng bộ (yêu cầu–phản hồi), người gọi phải chờ, bên nhận tắt → lỗi ngay; phù hợp tác vụ đọc dữ liệu cần kết quả ngay (xem bài tập, đăng nhập).
   - **Hàng đợi (RabbitMQ):** Bất đồng bộ, tách rời thời gian, mở rộng bằng cách thêm worker, chịu lỗi tốt hơn; phù hợp tác vụ dài hoặc tải đột biến (chấm bài tự động, gửi email hàng loạt).

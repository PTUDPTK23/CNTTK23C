# Bài 6 – Hàng đợi thông điệp với RabbitMQ & .NET

- **Sinh viên:** Đinh Bách Hợp
- **MSSV:** dtc245201006
- **Lớp:** CNTTK23C
- **Nhánh Git:** `bai6-dtc245201006`
- **Môi trường:** .NET 11.0 (SDK `11.0.100`), `RabbitMQ.Client 7.2.2`, RabbitMQ `3.13.7` / Erlang `26.2.5.16` (Docker)

## Cấu trúc thư mục `Bai6`

```text
Bai6/
├── .gitignore
├── README.md
├── anh/
│   ├── CD1.png
│   ├── CD2.png
│   ├── PT1.png
│   ├── PT2.png
│   ├── PT3a.png
│   ├── PT3b.png
│   ├── PT4a.png
│   └── PT4b.png
├── TaskQueueDemo/
│   ├── TaskQueueDemo.slnx
│   ├── README.md
│   ├── src/
│   └── anh/
└── AsyncQueueSubmissionSystem/
    ├── AsyncQueueSubmissionSystem.slnx
    ├── requests.http
    ├── src/
    │   ├── EduSubmit.Contracts/
    │   ├── Submission.Api/
    │   └── Grading.Worker/
    └── anh/
```

---

## 1. Phần 2 – `TaskQueueDemo`

- **Báo cáo chi tiết, ảnh minh chứng và bảng 4 ca phá thử:** [Mở `TaskQueueDemo/README.md`](TaskQueueDemo/README.md)
- **Solution:** `TaskQueueDemo.slnx`
- **Hàng đợi:** `demo.task.queue` (`classic`, `durable: true`)
- **Thành phần chính:** `TaskMessage.cs`, Producer (`MessageSender`), Worker Service (`TaskProcessor`, `QueueWorker.cs`) và cấu hình `appsettings.json`.
- **Cơ chế đã thực hành:** Cấu hình `prefetchCount = 1`, `autoAck: false` để phân phối tác vụ qua hàng đợi bền vững và kiểm thử ngoại lệ `BrokerUnreachableException` khi dừng RabbitMQ.
- **Mốc commit:** `c2eb160` (`Bai6 - B8: bo sung README va bang pha thu TaskQueueDemo`).

---

## 2. Phần 3 – `AsyncQueueSubmissionSystem` (EduSubmit)

- **Hàng đợi chính:** `edusubmit.grading.jobs` (`classic`, `durable: true`)
- **Cổng API:** `http://localhost:5000` (profile `http` mặc định)

### 2.1. Cấu trúc solution

- `EduSubmit.Contracts` (`classlib`): Nguồn hợp đồng dùng chung (`MessagingNames.GradingQueue` và 4 `record`: `SubmitAssignmentRequest`, `GradingJobMessage`, `SubmissionAcceptedResponse`, `SubmissionStatusResponse`).
- `Submission.Api` (`web` – Producer): Nhận bài nộp qua `POST /api/submissions`, kiểm tra dữ liệu đầu vào (có thể tắt kiểm tra `studentId`/`answerText` bằng `PHA_THU=1` để tái hiện ca phá thử), giữ một `IConnection` dùng chung khởi tạo lười (`lazy`), mở `IChannel` ngắn hạn mỗi lần đẩy job (`Persistent = true`) vào `edusubmit.grading.jobs` rồi trả ngay `202 Accepted`; cung cấp `GET /api/submissions/{id}` để hỏi trạng thái.
- `Grading.Worker` (`console` – Consumer): Kết nối RabbitMQ với `prefetchCount: 1` và `autoAck: false`, giả lập chấm bài theo tham số dòng lệnh (`args[0]` tên worker, `args[1]` số giây chấm) và xử lý 3 nhánh `ack` / `nack`.

### 2.2. Cách chạy

Mở 4 cửa sổ PowerShell (đứng tại `Bai6/AsyncQueueSubmissionSystem`):

1. **Bật RabbitMQ (Docker):**
   ```powershell
   docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
   ```
   Trang quản trị: `http://localhost:15672` (tài khoản `guest` / `guest`).
2. **Chạy `Submission.Api`:**
   ```powershell
   dotnet run --project src/Submission.Api
   ```
3. **Chạy `Grading.Worker` (ví dụ `W1`, chấm 2 giây/bài):**
   ```powershell
   dotnet run --project src/Grading.Worker -- W1 2
   ```
4. **Chế độ phá thử `PHA_THU=1` (tái hiện ca PT1 thiếu `answerText`):**
   ```powershell
   $env:PHA_THU="1"; dotnet run --project src/Submission.Api
   $env:PHA_THU="1"; dotnet run --project src/Grading.Worker -- W1 2
   ```
5. **Gửi bài và kiểm tra hàng đợi từ PowerShell:**
   ```powershell
   # Gửi 1 bài hợp lệ
   curl.exe -s -i -X POST http://localhost:5000/api/submissions -H "Content-Type: application/json" -d "{\"assignmentId\":1,\"studentId\":\"dtc245201006\",\"answerText\":\"Bai lam mau kiem thu hang doi RabbitMQ va Grading.Worker\"}"
   # Kiểm tra Ready / Unacked / Consumers
   docker exec edusubmit-rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers
   ```

### 2.3. Giải thích – trả lời 3 câu hỏi

1. **Chấm một bài mất 2 giây. Cách Bài 5 (gọi và chờ) và cách Bài 6 (bỏ vào hàng đợi): máy khách nhận phản hồi sau bao nhiêu mili giây?**
   - **Bài 5 (đồng bộ gRPC):** Máy khách phải chờ toàn bộ quá trình chấm xong nên nhận `200 OK` sau khoảng `~2.000 ms` (2 giây).
   - **Bài 6 (bất đồng bộ qua hàng đợi):** `Submission.Api` chỉ kiểm tra hợp lệ, cấp `submissionId` và đẩy `GradingJobMessage` vào RabbitMQ nên trả `202 Accepted` ngay sau khoảng `~10 ms`.
   - **Lưu ý:** Hàng đợi **không** làm việc chấm bài nhanh hơn (vẫn mất 2 giây); nó chỉ dời thời gian chờ ra khỏi kết nối HTTP sang tiến trình nền `Grading.Worker`. Mã `202 Accepted` mang nghĩa "đã tiếp nhận và đang xử lý" (`status: "Processing"`), kèm header `Location` và `statusUrl` (`/api/submissions/{id}`) để máy khách hỏi lại sau.

2. **Dịch vụ chấm bài tắt 10 phút đúng lúc 300 sinh viên nộp bài trước hạn. Bài nộp đi đâu, có mất không?**
   - Ở Bài 5 (đồng bộ), dịch vụ chấm tắt khiến API lỗi `503 Service Unavailable` và bài không được nhận.
   - Ở Bài 6 (hàng đợi), `Submission.Api` vẫn nhận bình thường và trả `202 Accepted`. Cả 300 bài nằm chờ trong hàng đợi `edusubmit.grading.jobs` (`Ready` tăng dần lên 300), **không mất** vì hàng đợi khai báo `durable: true` và thông điệp có `Persistent = true` (ghi xuống đĩa). Khi `Grading.Worker` bật lại, các bài tồn được lấy ra chấm tiếp (minh chứng ở ca **PT4**).
   - Ngược lại, nếu tắt **RabbitMQ (broker)** thì `Submission.Api` không thể đẩy việc nên trả `500 BrokerUnreachableException` (minh chứng ở ca **PT2**), vì vậy broker là thành phần phải vận hành cẩn thận.

3. **Chạy 3 tiến trình chấm bài cùng lúc và gửi 10 bài. Mỗi bài được chấm mấy lần, ai chấm bài nào?**
   - Với mô hình **competing consumers** cùng `prefetchCount = 1` và `autoAck: false`, mỗi bài được giao cho **đúng 1 worker** tại một thời điểm (3 worker `W1`, `W2`, `W3` chia nhau 10 bài theo tỷ lệ `4 / 3 / 3`, không trùng lặp – xem bảng ở mục 2.5).
   - Nếu một worker bị tắt đột ngột trước khi gửi `BasicAckAsync`, broker phát hiện kênh đóng sẽ thu hồi thông điệp từ trạng thái `Unacked` quay về `Ready` và giao lại cho worker khác kèm cờ `Redelivered` (`GIAO LAI`, minh chứng ở ca **PT3**). Đây là cơ chế đảm bảo giao ít nhất một lần (**at-least-once**).
   - **Ý nghĩa `Ready` và `Unacked` trên RabbitMQ UI:** `Ready` là số thông điệp đang nằm chờ trong hàng đợi chưa giao cho worker nào; `Unacked` là số thông điệp đã giao cho worker xử lý nhưng broker chưa nhận được `ack`/`nack`.

### 2.4. Kiến trúc và luồng xử lý 5 bước

```text
Client ──(1) POST /api/submissions──▶ Submission.Api
                                           │
                               (2) validate + cấp ID (Processing)
                               (3) BasicPublishAsync (Persistent=true)
                                           ▼
Client ◀─(4) 202 Accepted + StatusUrl── RabbitMQ [edusubmit.grading.jobs]
                                           │
                               (5) BasicConsumeAsync (prefetch=1, autoAck=false)
                                           ▼
                                    Grading.Worker (W1 / W2 / W3)
                                           └─ chấm xong → BasicAckAsync
                                           └─ lỗi tạm thời → BasicNackAsync(requeue: true)
                                           └─ dữ liệu hỏng → BasicNackAsync(requeue: false)
```

### 2.5. Ảnh chạy đúng

| Minh chứng | Mô tả | Ảnh |
| :--- | :--- | :--- |
| **CD1** | Terminal API + Worker chạy đúng: gửi `POST` nhận `202 Accepted`, `Grading.Worker` in `Da cham submission ...` | ![CD1](anh/CD1.png) |
| **CD2** | Trang quản trị RabbitMQ (`http://localhost:15672` tab `Queues`) hiển thị hàng đợi `edusubmit.grading.jobs` có `Ready` và `Unacked` khác 0 khi đang chấm | ![CD2](anh/CD2.png) |

### 2.6. Kết quả thực hiện từng bước (E1 – E5)

#### E1 – Khởi tạo solution (`b036852`)

Tạo `AsyncQueueSubmissionSystem.slnx` gồm 3 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`), tham chiếu `EduSubmit.Contracts` và cài `RabbitMQ.Client 7.2.2`. Dùng chung `Bai6/.gitignore` để loại trừ `bin/` và `obj/`.

#### E2 – Hợp đồng dùng chung `EduSubmit.Contracts` (`bd362e5`)

Xóa `Class1.cs`, tạo `Messages.cs` định nghĩa `MessagingNames.GradingQueue = "edusubmit.grading.jobs"` và 4 `record` cho các chặng dữ liệu.

![EduSubmit.Contracts – minh chứng 1](AsyncQueueSubmissionSystem/anh/b1.png)
![EduSubmit.Contracts – minh chứng 2](AsyncQueueSubmissionSystem/anh/b1-1.png)

#### E3 – `Submission.Api` trả `202 Accepted` (`1a081ac`)

- `POST /api/submissions` với `answerText: "Bai lam mau"` → trả `202 Accepted`, header `Location: /api/submissions/1`, JSON `{"submissionId":1,"status":"Processing","statusUrl":"/api/submissions/1"}`.
- `GET /api/submissions/1` → trả `submissionId: 1`, `status: "Processing"`.
- `POST /api/submissions` thiếu `answerText` (`""`) ở chế độ thường → trả `400 Bad Request` (chặn sớm, không đẩy rác vào queue).
- RabbitMQ UI hiển thị hàng đợi `edusubmit.grading.jobs` (`durable: true`) với `Ready = 1`, `Unacked = 0`, `Total = 1`.

![Submission.Api trả 202 Accepted](AsyncQueueSubmissionSystem/anh/b2-api-202.png)
![GET trạng thái và POST lỗi 400 Bad Request](AsyncQueueSubmissionSystem/anh/b2-api-status-400.png)
![RabbitMQ UI: Ready = 1](AsyncQueueSubmissionSystem/anh/b2-queues-ready1.png)

#### E4 – `Grading.Worker` xử lý `ack` / `nack` (`b8adad7`)

Worker `W1` (`delay=3s`, `prefetchCount=1`, `autoAck=false`) nhận bài `#1`, chấm xong và gọi `ack`. Hàng đợi trở về `Ready = 0`, `Unacked = 0`, `Total = 0`.

![W1 nhận và chấm xong bài #1](AsyncQueueSubmissionSystem/anh/b4-worker-cham-bai1.png)
![RabbitMQ UI sạch về 0 sau khi ack](AsyncQueueSubmissionSystem/anh/b4-queues-sach.png)

#### E5 – Kiểm thử toàn luồng (`9f87ca2`)

**5a. Gửi liền 10 bài khi không có worker (tách rời thời gian)**
Cả 10 request `POST /api/submissions` (`#1`–`#10`) đều nhận `202 Accepted` tức thì trong lúc chưa chạy worker; hàng đợi giữ `Ready = 10`, `Unacked = 0`, `Total = 10`.

![Gửi 10 bài nhận 202 tức thì](AsyncQueueSubmissionSystem/anh/b5-gui-10-bai.png)
![RabbitMQ UI: Ready = 10](AsyncQueueSubmissionSystem/anh/b5-queues-ready10.png)

**5b. Tắt API và bật 3 worker chia 10 bài (`W1`, `W2`, `W3`, `delay=3s`, `--no-build`)**
Áp dụng mẫu **Competing Consumers** với `prefetchCount = 1`, `autoAck = false`. Cả 10 bài vẫn được xử lý đủ và không trùng dù `Submission.Api` đã tắt:

| Worker   | Các bài đã chấm                | Số bài | Điểm từng bài              |
| :------- | :----------------------------- | :----: | :------------------------- |
| `W1`     | `#1`, `#4`, `#7`, `#10`        |   4    | `6.0`, `6.0`, `6.0`, `7.0` |
| `W2`     | `#2`, `#5`, `#8`               |   3    | `6.0`, `6.0`, `6.0`        |
| `W3`     | `#3`, `#6`, `#9`               |   3    | `6.0`, `6.0`, `6.0`        |
| **Tổng** | **`#1` – `#10` (không trùng)** | **10** | —                          |

![3 worker chia đều 10 bài](AsyncQueueSubmissionSystem/anh/b5-ba-worker-chia-bai.png)

**5c. Kiểm thử `nack` và tắt ngang worker**

- **Ca `tam-thoi` → `nack (requeue=true)`:** Thông điệp chứa `tam-thoi` được trả lại hàng đợi lần đầu, broker giao lại với cờ `Redelivered` (`GIAO LAI`), sau đó chấm xong và gửi `ack`.
- **Ca JSON hỏng `{ hong` → `nack (requeue=false)`:** `W2` bắt lỗi deserialize và gọi `nack(requeue: false)` để loại bỏ thông điệp lỗi, tránh lặp vô hạn.
- **Ca tắt ngang worker:** Nhấn `Ctrl+C` giữa lúc đang chấm → worker dừng không gửi `ack`, RabbitMQ đưa thông điệp về `Ready = 1`, `Unacked = 0`; bật lại worker thì thông điệp được giao lại với nhãn `GIAO LAI` rồi chấm xong.

![Log W2 đủ 3 ca: tam-thoi, { hong, tắt ngang và GIAO LAI](AsyncQueueSubmissionSystem/anh/b5-nack-va-tat-ngang.png)
![Biểu đồ RabbitMQ có đỉnh Redelivered](AsyncQueueSubmissionSystem/anh/b5-queues-redelivered.png)
![Bài quay về Ready = 1 sau khi tắt ngang W2](AsyncQueueSubmissionSystem/anh/b5-queues-ready1-tatngang.png)

---

### 2.7. Bảng phá thử (4 ca bắt buộc, có ảnh)

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | Chạy API và worker với `$env:PHA_THU="1"`, gửi `POST /api/submissions` thiếu trường `answerText` | API không kiểm tra đầu vào vẫn trả `202`; worker đọc `answerText` bị `null` gây lỗi trước `ack`, thông điệp kẹt ở `Unacked` | `HTTP/1.1 202 Accepted`; worker in `LOI khi cham ... NullReferenceException -> KHONG ack (thong diep ket o Unacked)`; RabbitMQ `Ready 0`, `Unacked 1` | API bỏ kiểm tra đầu vào nên lỗi bị dời sang worker; lỗi xảy ra trước `BasicAckAsync`; kết hợp `prefetchCount = 1` nên worker bị chặn. Cách sửa: kiểm tra đầu vào ở cửa vào (`400 Bad Request` ở chế độ thường, BT1) và dùng `nack(requeue: false)` / DLQ khi dữ liệu hỏng | ![PT1](anh/PT1.png) |
| **PT2** | Chạy `docker stop edusubmit-rabbitmq` khi API đang mở rồi gửi POST hợp lệ | Mất broker nên API không đẩy được thông điệp vào hàng đợi, ném lỗi `500` | `HTTP/1.1 500 Internal Server Error`, `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable` | Tách rời bằng hàng đợi chuyển sự phụ thuộc từ worker sang broker; nếu RabbitMQ dừng thì không nhận bài mới được nên phải vận hành broker cẩn thận (cluster, retry, outbox) | ![PT2](anh/PT2.png) |
| **PT3** | Bật `W1` chấm `25s`, gửi POST, nhấn `Ctrl+C` tắt `W1` giữa lúc đang chấm, rồi bật `W2` | Khi `W1` đang chấm thì `Unacked = 1`; tắt `W1` trước `ack` thì thông điệp quay về `Ready = 1`; `W2` nhận lại kèm cờ `GIAO LAI` | Lúc đang chấm: `Ready 0 / Unacked 1`; sau khi tắt `W1`: `Ready 1 / Unacked 0`; `W2` in `Nhan #... GIAO LAI` rồi `Da cham` | Nhờ `autoAck: false`, broker chỉ xóa thông điệp khi nhận `ack`; kênh TCP của `W1` đóng đột ngột nên broker thu hồi về `Ready` và bật `Redelivered = true` khi giao cho `W2` | ![PT3a](anh/PT3a.png) ![PT3b](anh/PT3b.png) |
| **PT4** | Tắt worker, gửi liên tiếp 3 request `POST /api/submissions`, kiểm tra RabbitMQ rồi bật lại worker | API vẫn trả `202` cho cả 3 bài và xếp vào queue `Ready = 3`; bật worker sẽ chấm hết và đưa `Ready` về `0` | 3 lần `202 Accepted`, RabbitMQ `Ready 3 / Unacked 0`; bật lại worker thì in 3 dòng `Da cham submission ...`, hàng đợi về `Ready 0 / Unacked 0` | Minh họa **tách rời thời gian**: hai bên không cần chạy cùng lúc; `durable: true` + `Persistent = true` giữ nguyên bài nộp trong hàng đợi khi worker tắt | ![PT4a](anh/PT4a.png) ![PT4b](anh/PT4b.png) |

_Mỗi ảnh đều hiển thị đầy đủ thao tác, kết quả, đường dẫn thư mục chứa MSSV `dtc245201006` và mã commit ngắn từ `git rev-parse --short HEAD`._

#### Phá thử bổ sung

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Gửi bài chứa `tam-thoi` | Trả lại hàng đợi rồi giao lại và chấm xong | `nack (requeue=true)` → `GIAO LAI` (đỉnh `Redelivered`) → `ack` | Cờ `ea.Redelivered` phân biệt lần đầu và lần giao lại, tránh lặp vô hạn |
| Publish JSON hỏng `{ hong` từ RabbitMQ UI | Worker loại bỏ thông điệp, không treo vòng lặp | `nack (requeue=false): { hong`, queue sạch `0 / 0 / 0` | `requeue: false` xóa bỏ thông điệp hỏng khi chưa cấu hình DLQ |
| Build toàn solution khi `Submission.Api` đang chạy | Có thể bị khóa file `.dll` trên Windows | Lỗi `MSB3027` / `MSB3021` tại `EduSubmit.Contracts.dll` | Tiến trình đang chạy giữ `.dll`; cần tắt API, build riêng project hoặc dùng `--no-build` |

---

### 2.8. Kiểm thử `requests.http` (11 ca, mỗi ca có `# Mong đợi: ...`)

File [`AsyncQueueSubmissionSystem/requests.http`](AsyncQueueSubmissionSystem/requests.http) gồm 11 ca kiểm thử, mỗi ca đều có dòng `# Mong đợi: ...`:

1. `GET /` — `# Mong đợi: 200 OK`, trả thông tin service và queue `edusubmit.grading.jobs`.
2. `POST /api/submissions` (hợp lệ, mặc định `priority = 1`) — `# Mong đợi: 202 Accepted`, `Location`, `status="Processing"`.
3. `POST /api/submissions` (`priority = 3` – BT1) — `# Mong đợi: 202 Accepted`, worker in `priority=3` và chấm xong `ack`.
4. `GET /api/submissions/1` — `# Mong đợi: 200 OK`, `{"submissionId":1,"status":"Processing"}`.
5. `GET /api/submissions/9999` — `# Mong đợi: 404 Not Found`.
6. `POST /api/submissions` (thiếu `answerText` ở chế độ thường – BT1) — `# Mong đợi: 400 Bad Request`, không đẩy vào queue.
7. `POST /api/submissions` (`priority = 9` – BT1) — `# Mong đợi: 400 Bad Request`.
8. `POST /api/submissions` (JSON hỏng `{ abc`) — `# Mong đợi: 400 Bad Request` từ Minimal API.
9. `POST /api/submissions` (PT1: không có `answerText`, chạy với `PHA_THU=1`) — `# Mong đợi: 202 Accepted`, worker báo `LOI NullReferenceException` và kẹt `Unacked = 1`.
10. `POST /api/submissions` (PT2: tắt RabbitMQ rồi gửi POST) — `# Mong đợi: 500 Internal Server Error` kèm `BrokerUnreachableException`.
11. `POST /api/submissions` (PT4: tắt worker, gửi 3 lần rồi bật lại) — `# Mong đợi: 3 lần 202 Accepted`, `Ready = 3`, bật worker thì `Ready = 0`.

![Ca 1: GET / trả 200 OK](AsyncQueueSubmissionSystem/anh/b7-1-get-root-200.png)
![Ca 2: POST hợp lệ trả 202 Accepted](AsyncQueueSubmissionSystem/anh/b7-2-post-202.png)
![Ca 3: POST priority=3 trả 202 Accepted](AsyncQueueSubmissionSystem/anh/b7-3-post-priority3-202.png)
![Ca 4: GET trạng thái trả 200 Processing](AsyncQueueSubmissionSystem/anh/b7-4-get-status-200.png)
![Ca 5: GET ID không tồn tại trả 404 Not Found](AsyncQueueSubmissionSystem/anh/b7-5-get-notfound-404.png)
![Ca 6: POST thiếu answerText trả 400 Bad Request](AsyncQueueSubmissionSystem/anh/b7-6-post-empty-answer-400.png)
![Ca 7: POST priority=9 trả 400 Bad Request](AsyncQueueSubmissionSystem/anh/b7-7-post-priority9-400.png)
![Ca 8: POST JSON hỏng trả 400 Bad Request](AsyncQueueSubmissionSystem/anh/b7-8-post-bad-json-400.png)

### 2.9. Bài tập cuối chương (BT1 – BT4)

- **BT1 (bắt buộc) – `Priority` (1..3):** Đã thêm `int Priority = 1` ở cuối `SubmitAssignmentRequest` và `GradingJobMessage`; `Submission.Api` (`http://localhost:5000`) bổ sung `GET /`, trả trạng thái `"Processing"`, kiểm tra `Priority` ngoài `1..3` trả `400 Bad Request`; `Grading.Worker` in `Da cham submission ... priority=...`.

![Kiểm thử BT1: cổng 5000, priority=3 (Da cham) và priority=9 (400 Bad Request)](AsyncQueueSubmissionSystem/anh/b6-bt1-priority.png)

- **BT2 (3 worker chia 10 bài):** Xem bảng chia bài `4 – 3 – 3` của `W1`, `W2`, `W3` ở mục **2.6 (E5 – 5b)**.
- **BT3 (tắt worker trước khi `ack`):** Xem ca **PT3** ở mục **2.7** và **E5 – 5c** (thông điệp quay về `Ready = 1` rồi được giao lại với nhãn `GIAO LAI`).
- **BT4 (`Notification.Worker` nghe chung queue & đề xuất `fanout`):** Nếu hai dịch vụ nghe chung `edusubmit.grading.jobs`, cơ chế _competing consumers_ khiến mỗi thông điệp chỉ tới 1 bên nên `Notification.Worker` sẽ lấy mất một phần bài nộp, làm các bài đó không được chấm và kẹt `Processing` mãi. Cách sửa: dùng **`fanout` exchange** (ví dụ sự kiện `SubmissionGraded`) gắn với **mỗi dịch vụ một hàng đợi riêng** (`queue.notification`, `queue.audit-log`) để broker sao chép thông điệp tới mọi bên cùng nhận.

```text
                                 ┌──▶ [queue.notification] ──▶ Notification.Worker
Grading.Worker ──▶ [fanout] ─────┤
                (SubmissionGraded)
                                 └──▶ [queue.audit-log]    ──▶ Audit.Worker
```

---

## 3. Tổng hợp các mốc commit (`bai6-dtc245201006`)

| Commit    | Nội dung                                                                 |
| :-------- | :----------------------------------------------------------------------- |
| `c2eb160` | `Bai6 - B8: bo sung README va bang pha thu TaskQueueDemo`                |
| `b036852` | `Bai6 - E1: tao solution`                                                |
| `bd362e5` | `Bai6 - E2: tao EduSubmit.Contracts va Messages.cs`                      |
| `1a081ac` | `Bai6 - E3: hoan thanh Submission.Api tra 202 Accepted`                  |
| `b8adad7` | `Bai6 - E4: hoan thanh Grading.Worker xu ly ack nack`                    |
| `9f87ca2` | `Bai6 - E5: kiem thu 3 worker chia bai, nack va tat ngang`               |
| `ed021dc` | `Bai6: bo sung README AsyncQueueSubmissionSystem va README tong hop`     |
| `88fc6a5` | `Bai6 - E6: bo sung BT1 Priority, GET / va dong bo log Grading.Worker`   |
| `4aead0c` | `Bai6 - E7: bo sung requests.http du 8 ca kiem thu va anh minh chung`    |
| `470f3bf` | `Bai6 - E8: bo sung BT1, BT4 va anh requests.http vao README`            |

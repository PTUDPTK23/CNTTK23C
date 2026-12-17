# Bài 6: Xử lý bất đồng bộ với Hàng đợi (RabbitMQ) và Worker Service

- **Sinh viên:** Hoàng Đức Việt
- **MSSV:** DTC245200377
- **Nhánh Git:** `bai6-dtc245200377`
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục

- `TaskQueueDemo/`: Solution `TaskQueueDemo.slnx` gồm 3 project (`Messaging.Contracts`, `MessageSender`, `TaskProcessor`).
- `AsyncQueueSubmissionSystem/`: Solution `AsyncQueueSubmissionSystem.slnx` gồm 4 project (`EduSubmit.Contracts`, `Submission.Api`, `Grading.Worker`, `Notification.Worker`).
- `requests.http`: Tập hợp 8 ca kiểm thử HTTP cho `Submission.Api` (mỗi request có dòng `# Mong đợi: ...` ngay bên trên).
- `anh/`: Bộ 8 ảnh minh chứng chuẩn hóa (`CD1.png`, `CD2.png`, `PT1.png`, `PT2.png`, `PT3a.png`, `PT3b.png`, `PT4a.png`, `PT4b.png`) hiển thị rõ thao tác, kết quả, đường dẫn `dtc245200377` và mã commit ngắn `c02b797`.
- `screenshots/`: Bộ 24 ảnh chi tiết từng bước thực hành bổ sung (`01`–`24`).

---

## 2. Trả lời 3 câu giải thích trọng tâm & Cơ chế bất đồng bộ

### 2.1. Trả lời 3 câu giải thích
1. **Chấm một bài mất 2 giây: cách đồng bộ (Bài 5) và cách hàng đợi (Bài 6) thì máy khách nhận phản hồi sau bao lâu? Hàng đợi có làm chấm nhanh hơn không?**
   - Với xử lý đồng bộ (Bài 5), `Submission.GrpcApi` gọi sang `Grading.GrpcService` và **chờ chấm xong**, nên máy khách mất khoảng **~2.000 ms** mới nhận được phản hồi.
   - Với xử lý bất đồng bộ qua hàng đợi (Bài 6), `Submission.Api` chỉ kiểm tra hợp lệ, lưu trạng thái `Processing`, đẩy `GradingJobMessage` vào RabbitMQ rồi trả ngay **`202 Accepted`** kèm `statusUrl` sau khoảng **~5–50 ms** (ví dụ đo thực tế lúc chạy: ~49 ms).
   - **Hàng đợi không làm công việc chấm nhanh hơn** (mỗi bài vẫn mất 2 giây ở `Grading.Worker`); nó chỉ **tách thời gian chờ của máy khách** ra khỏi tiến trình xử lý nền để API không bị nghẽn.

2. **Dịch vụ chấm bài tắt 10 phút đúng lúc 300 sinh viên nộp bài trước hạn: bài nộp đi đâu, có mất không?**
   - Ở Bài 5 (đồng bộ), khi dịch vụ chấm tắt thì toàn bộ request trả lỗi **`503 Service Unavailable`**, sinh viên nộp bài thất bại.
   - Ở Bài 6 (hàng đợi), `Submission.Api` vẫn hoạt động bình thường và trả **`202 Accepted`**. Cả 300 bài nộp được giữ an toàn trong hàng đợi `edusubmit.grading.jobs` (nhờ khai báo `durable: true` và message `Persistent = true`). Khi `Grading.Worker` bật lại, các bài nộp sẽ được lấy ra chấm lần lượt và **không mất bài nào** (minh chứng ở thí nghiệm `PT4a`/`PT4b`).

3. **Chạy 3 tiến trình `Grading.Worker` cùng lúc và gửi 10 bài: mỗi bài được chấm mấy lần, ai chấm bài nào?**
   - Nhờ cơ chế **Competing Consumers** kết hợp `BasicQosAsync(0, prefetchCount: 1, false)` và `autoAck: false`, mỗi thông điệp trong hàng đợi chỉ được giao cho **duy nhất 1 worker** tại một thời điểm — do đó mỗi bài được chấm **đúng 1 lần** (không trùng lặp) trong điều kiện bình thường.
   - Nếu một worker bị sập giữa chừng trước khi gọi `BasicAckAsync`, RabbitMQ chuyển message từ `Unacked` về `Ready` và giao lại cho worker khác kèm cờ `Redelivered = true` (ngữ nghĩa *at-least-once*, minh chứng ở `PT3a`/`PT3b`).

### 2.2. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- `200 OK` có nghĩa là yêu cầu đã xử lý **xong hoàn toàn** và kết quả cuối cùng đã có sẵn.
- Trong kiến trúc hàng đợi, tại thời điểm API trả response, bài nộp mới chỉ được tiếp nhận vào hàng đợi `edusubmit.grading.jobs` với trạng thái `"Processing"` chứ chưa có điểm chấm xong. Do đó **`202 Accepted`** (kèm header `Location` và `statusUrl`) phản ánh đúng ngữ nghĩa HTTP: *đã tiếp nhận yêu cầu để xử lý bất đồng bộ ở nền*.

### 2.3. Sơ đồ luồng 5 bước
```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant API as Submission.Api (:5000)
    participant RMQ as RabbitMQ (edusubmit.grading.jobs)
    participant W as Grading.Worker

    C->>API: POST /api/submissions (JSON)
    API->>API: Validate & luu SubmissionStore (Processing)
    API->>RMQ: BasicPublishAsync (Persistent=true)
    API-->>C: 202 Accepted + Location & statusUrl
    RMQ->>W: Deliver GradingJobMessage (Prefetch=1, autoAck=false)
    W->>W: Cham diem theo AnswerText (delay 2s)
    W-->>RMQ: BasicAckAsync (xac nhan da xu ly xong)
```

### 2.4. Ý nghĩa trạng thái `Ready` và `Unacked` trên RabbitMQ
- **`Ready`**: Số thông điệp đang nằm sẵn trong hàng đợi, chờ consumer rảnh tới nhận.
- **`Unacked` (Unacknowledged)**: Số thông điệp đã giao cho consumer xử lý nhưng consumer **chưa gửi xác nhận** (`BasicAckAsync` / `BasicNackAsync`). Nếu consumer tắt đột ngột hoặc gặp lỗi trước khi ACK, thông điệp không bị mất mà quay về `Ready` (khi đóng kết nối/channel).

---

## 3. Ảnh minh chứng chạy đúng (`CD1.png`, `CD2.png`)

- **`CD1.png`**: Terminal `Submission.Api` (`POST /api/submissions -> 202 Accepted`, `GET /api/submissions/1001 -> 200 OK`) và `Grading.Worker` chấm xong 4 bài (`1005`–`1008`) với điểm `10, 8, 6, 3`:
  ![CD1](anh/CD1.png)

- **`CD2.png`**: Trạng thái hàng đợi trên RabbitMQ Management (`http://localhost:15672/#/queues`) và `rabbitmqctl` thấy rõ `edusubmit.grading.jobs` có `Ready = 2`, `Unacked = 1`, `Total = 3` khi `Grading.Worker` đang chấm:
  ![CD2](anh/CD2.png)

---

## 4. Kết quả Bài tập cuối chương (BT1–BT4)

- **BT1 (bắt buộc):** Đã thêm `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage`; kiểm tra `priority` chỉ nhận `1..3` và `studentId`, `answerText` không rỗng (`400 Bad Request` nếu sai); worker in `priority=...` khi chấm.
- **BT2 (3 `Grading.Worker` cùng chạy chấm 10 bài `1006`–`1015`):**

  | Worker | Các `submissionId` đã chấm | Số lượng |
  |---|---|---|
  | `W1` | `1006`, `1009`, `1012`, `1015` | 4 bài |
  | `W2` | `1007`, `1011`, `1014` | 3 bài |
  | `W3` | `1008`, `1010`, `1013` | 3 bài |

  *(Tổng 10/10 bài được chia đều nhờ competing consumers với `PrefetchCount = 1`, không trùng bài nào.)*

- **BT3:** Kill worker khi `Unacked = 1` -> `Ready = 1` -> worker mới nhận lại bài với cờ `[GIAO LAI]` (xem ảnh `PT3a.png` và `PT3b.png` ở mục 5).
- **BT4 (`Notification.Worker` nghe chung hàng đợi `edusubmit.grading.jobs`):**
  - **Kết quả thực nghiệm:** Hai dịch vụ **không cùng nhận** mà **tranh chấp chia nhau bài** theo cơ chế competing consumers (gửi 4 bài `1017`–`1020` thì `Grading.Worker` chỉ nhận `1017`, còn `Notification.Worker` lấy mất `1018`, `1019`, `1020`, khiến 3 bài không được chấm).
  - **Cách sửa:** Dùng **`fanout` exchange** (ví dụ `edusubmit.submissions.fanout`). `Submission.Api` publish sự kiện lên exchange này; `Grading.Worker` và `Notification.Worker` mỗi dịch vụ khai báo **một hàng đợi riêng** (`edusubmit.grading.jobs` và `edusubmit.notifications`) cùng bind vào exchange đó để cả hai đều nhận đủ bản sao thông điệp.

---

## 5. Bảng Phá thử & Minh chứng (`anh/PT1.png` – `anh/PT4b.png`)

| Ca | Thao tác | Dự đoán | Kết quả thật | Giải thích | Ảnh |
|---|---|---|---|---|---|
| **PT1** | Gửi `POST /api/submissions` thiếu `answerText` *(trạng thái trước khi thêm validation BT1)* | API chưa kiểm tra đầu vào nên nhận `202`, worker đọc `AnswerText.Length` bị lỗi khiến message kẹt `Unacked = 1` | API trả `HTTP/1.1 202 Accepted` (`submissionId: 1001`); worker `W1` log `NullReferenceException: Object reference not set to an instance of an object. (chua ACK -> Unacked=1)`; RabbitMQ tab Queues hiện `Ready = 0, Unacked = 1` | Producer không kiểm tra dữ liệu rỗng đẩy JSON thiếu `answerText` vào queue; worker lỗi trước `BasicAckAsync` nên giữ message ở trạng thái `Unacked = 1`. *(Ở code nộp cuối cùng sau khi bổ sung BT1, API đã chặn ngay với `400 Bad Request`.)* | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ (`docker stop rabbitmq-bai6`) rồi gửi `POST /api/submissions` | API không kết nối được tới broker nên trả lỗi `500` | Client nhận `HTTP/1.1 500 Internal Server Error`; log API: `RabbitMQ.Client.Exceptions.BrokerUnreachableException: None of the specified endpoints were reachable ... ConnectFailureException: Connection failed, host 127.0.0.1:5672 ... SocketException (10061)` | `RabbitMqPublisher` cần kết nối TCP tới RabbitMQ cổng `5672` để publish job; khi broker tắt, kết nối bị từ chối và API rollback bản ghi tạm rồi ném `500`. | ![PT2](anh/PT2.png) |
| **PT3 (trước/tắt)** | Bật `W1` (`Delay=15s`), gửi `1001`, đợi `W1` nhận rồi kill `W1` giữa lúc đang chấm trước `BasicAck` | Khi `W1` chết trước khi ACK, message từ `Unacked = 1` sẽ quay lại `Ready = 1` | `rabbitmqctl`: trước kill `Ready=0, Unacked=1`; sau kill `Ready=1, Unacked=0`; tab Queues `15672` hiện `edusubmit.grading.jobs` có `Ready = 1, Unacked = 0` | Vì dùng `autoAck: false`, RabbitMQ chỉ xóa message khi nhận `BasicAck`; khi kết nối TCP của `W1` bị ngắt đột ngột, broker tự động trả message về trạng thái `Ready`. | ![PT3a](anh/PT3a.png) |
| **PT3 (bật lại)** | Bật một worker khác (`W2`) ngay sau bước trên | `W2` nhận lại đúng submission `1001` kèm cờ `Redelivered` (`[GIAO LAI]`) | `[W2] Bat dau cham submission 1001 (student=DTC245200377, priority=2) [GIAO LAI]...` và chấm xong `score=10` | RabbitMQ đánh dấu thuộc tính `Redelivered = true` cho thông điệp được giao lại sau sự cố worker, giúp worker nhận biết và đảm bảo không mất bài. | ![PT3b](anh/PT3b.png) |
| **PT4 (tắt worker)** | Tắt toàn bộ `Grading.Worker`, gửi 3 bài `POST /api/submissions` | API vẫn trả `202 Accepted` và 3 bài xếp hàng trong queue (`Ready = 3`) | 3 request đều nhận `HTTP/1.1 202 Accepted` (`1002`, `1003`, `1004`); tab Queues `15672` hiện `edusubmit.grading.jobs` với `Ready = 3, Unacked = 0` | Nhờ tách rời theo thời gian, API chỉ đẩy việc vào hàng đợi bền vững `durable: true` mà không phụ thuộc worker đang chạy hay tắt. | ![PT4a](anh/PT4a.png) |
| **PT4 (bật lại)** | Bật lại `Grading.Worker` (`W1`) sau khi đã có 3 bài chờ | `W1` lần lượt lấy 3 bài từ hàng đợi chấm xong, `Ready` giảm từ `3` về `0` | Log `W1` chấm đủ `1002`, `1003`, `1004` (`score=8`); tab Queues `15672` về `Ready = 0, Unacked = 0` | Hàng đợi lưu giữ an toàn toàn bộ việc tồn đọng và phân phối lại ngay khi worker kết nối lại. | ![PT4b](anh/PT4b.png) |

---

## 6. Bộ ảnh chi tiết từng bước bổ sung (`screenshots/01`–`24`)

Ngoài 8 ảnh chính trong `anh/`, thư mục `screenshots/` lưu đầy đủ 24 ảnh chi tiết theo từng bước thực hành `TaskQueueDemo` (`01`–`08`), `AsyncQueueSubmissionSystem` & BT1–BT4 (`09`–`19`), và 5 ca phá thử mở rộng (`20`–`24`).

# BÀI 6: XỬ LÝ BẤT ĐỒNG BỘ VỚI HÀNG ĐỢI VÀ WORKER SERVICE

- **Họ và tên:** Phan Ngô Huy Hoàng
- **Mã sinh viên:** `dtc245200477`
- **Lớp:** CNTT K23C – Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Môn học:** Phát triển ứng dụng phân tán
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## 1. Cấu trúc thư mục

```text
Phan Ngô Huy Hoàng - dtc245200477/
└── Bai6/
    ├── README.md                          # Giải thích kỹ thuật, luồng 5 bước, BT1–BT4, bảng phá thử & minh chứng
    ├── anh/                               # Ảnh chụp kết quả từng câu lệnh & trang quản trị RabbitMQ
    ├── TaskQueueDemo/                     # Phần 1: Demo RabbitMQ & Worker Service (demo.task.queue)
    │   ├── TaskQueueDemo.slnx
    │   ├── .gitignore
    │   └── src/
    │       ├── Messaging.Contracts/       # QueueNames.TaskQueue & TaskMessage
    │       ├── MessageSender/             # Producer console gửi JSON, hỗ trợ priority (1..3), tam-thoi, hong
    │       └── TaskProcessor/             # Worker Service (BackgroundService, ack/nack, prefetch=1, recovery)
    └── AsyncQueueSubmissionSystem/        # Phần 2: EduSubmit chấm bài nền (edusubmit.grading.jobs)
        ├── AsyncQueueSubmissionSystem.slnx
        ├── .gitignore
        ├── requests.http                  # 10 ca kiểm thử REST Client ở cổng 5000 (gồm BT1 priority 3 & 9)
        └── src/
            ├── EduSubmit.Contracts/       # MessagingNames.GradingQueue & 4 record (có Priority = 1)
            ├── Submission.Api/            # Web API cổng 5000: nhận bài, kiểm tra 400, publish RabbitMQ, trả 202
            └── Grading.Worker/            # Worker console chấm bài nền 2s rồi mới BasicAckAsync
```

---

## 2. Giải thích kỹ thuật (Tiêu chí 3)

### 2.1. Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
- Chấm bài tự động mất thời gian dài (giả lập `2` giây, thực tế có thể vài phút). Nếu dùng kiểu đồng bộ (như Bài 5 gRPC), kết nối HTTP bị giữ mở suốt thời gian chấm; nếu hàm chấm chậm hoặc dịch vụ chấm tắt, người dùng bị chờ hoặc nhận `503`.
- Khi tách việc nhận bài và chấm bài qua hàng đợi:
  - **`200 OK`**: yêu cầu đã xử lý xong hoàn toàn, kết quả nằm ngay trong thân phản hồi (dùng cho `GET /` hoặc `GET /api/submissions/{id}`).
  - **`202 Accepted`**: máy chủ **đã tiếp nhận hợp lệ và đưa việc vào hàng đợi**, nhưng **chưa chấm xong**. Phản hồi trả ngay (~`10–100 ms` sau lần gọi đầu) kèm `status: "Processing"` và `statusUrl` (`/api/submissions/{id}`) để máy khách hỏi lại sau.

### 2.2. Luồng xử lý 5 bước của EduSubmit (Bài 6)

```text
Sinh viên / REST Client
   │
   ├─(1) POST /api/submissions ──────────────► Submission.Api (:5000, Producer)
   │                                              │  - Kiểm tra studentId, answerText, priority (1..3)
   │◄─(2) 202 Accepted + submissionId, statusUrl ─┤  - Lưu trạng thái "Processing" trong SubmissionStore
   │                                              │
   │                                             (3) BasicPublishAsync (JSON + Persistent=true)
   │                                              ▼
   │                                           RabbitMQ (:5672, Default exchange "")
   │                                              │  queue: edusubmit.grading.jobs (durable: true)
   │                                              │
   │                                             (4) BasicConsumeAsync (autoAck: false, prefetch: 1)
   │                                              ▼
   │                                           Grading.Worker (Consumer, không mở cổng)
   │                                              │  - Chấm điểm (2s)
   │                                              └─(5) BasicAckAsync ─► RabbitMQ xóa thông điệp
```

> Lưu ý: Bài 6 tập trung vào hàng đợi **một chiều** từ `Submission.Api` sang `Grading.Worker`; vòng phản hồi trạng thái `Graded` về trình duyệt sẽ hoàn thiện ở Bài 7 (sự kiện + SignalR).

### 2.3. Ý nghĩa `Ready` và `Unacked` trong RabbitMQ
- **`Ready`**: số thông điệp đang nằm chờ trong hàng đợi vì chưa có worker nào rảnh để nhận (ví dụ khi tắt `Grading.Worker` rồi gửi 4 bài $\rightarrow$ `Ready = 4, Unacked = 0`).
- **`Unacked`**: số thông điệp đã được RabbitMQ giao cho worker đang giữ để xử lý nhưng **chưa nhận được `BasicAckAsync`**. Nếu worker bị tắt đột ngột trước khi `ack`, kết nối đóng lại và broker tự động trả thông điệp từ `Unacked` về lại `Ready` để giao lại cho worker khác (`GIAO LAI`, đảm bảo *at-least-once*).

---

## 3. Kết quả bài tập BT1 – BT4

### 3.1. BT1 (Bắt buộc): Thêm `Priority` và kiểm tra đầu vào
- Thêm `int Priority = 1` vào cuối `SubmitAssignmentRequest` và `GradingJobMessage` trong [Messages.cs](file:///D:/code_remake/CNTTK23C/Phan%20Ngô%20Huy%20Hoàng%20-%20dtc245200477/Bai6/AsyncQueueSubmissionSystem/src/EduSubmit.Contracts/Messages.cs) để tương thích ngược với client/worker cũ.
- Trong `Submission.Api`:
  - Thiếu `studentId` hoặc `answerText` $\rightarrow$ trả **`400 Bad Request`**: `{"error":"studentId va answerText la bat buoc."}`.
  - `priority` ngoài khoảng `1..3` (ví dụ `priority = 9` trong `requests.http`) $\rightarrow$ trả **`400 Bad Request`**: `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}`.
- `Grading.Worker` in rõ `priority={job.Priority}` khi nhận và khi chấm xong.

### 3.2. BT2: Chạy 3 `Grading.Worker` cùng lúc và gửi 10 bài (`1001..1010`)
Với `prefetchCount: 1`, 10 bài nộp được 3 worker chia đều và chấm song song trong ~`9` giây (thay vì `20` giây nếu chỉ có 1 worker), **không có bài nào bị trùng**:

| Worker | Các `submissionId` đã chấm | Số bài |
|:---|:---|---:|
| **`W1`** | `1003`, `1006`, `1009` | **3** |
| **`W2`** | `1001`, `1004`, `1007`, `1010` | **4** |
| **`W3`** | `1002`, `1005`, `1008` | **3** |
| **Tổng** | `1001` $\rightarrow$ `1010` (không trùng) | **10** |

**Giải thích:** Mô hình **Competing Consumers** trên cùng một hàng đợi `edusubmit.grading.jobs`: mỗi thông điệp chỉ được giao cho **đúng một** consumer rảnh, giúp mở rộng năng lực chấm chỉ bằng cách bật thêm worker mà không phải sửa `Submission.Api`.

### 3.3. BT3: Tắt worker trước khi `ack`, bật lại quan sát giao lại
- Chạy `W1` với `GRADING_DELAY_SECONDS=10`, gửi bài `#1001`: khi `W1` đang chấm, `rabbitmqctl list_queues` báo `Ready = 0, Unacked = 1`.
- Tắt nóng `W1` trước khi `BasicAckAsync`: broker chuyển `#1001` từ `Unacked` về lại hàng đợi (`Ready = 1, Unacked = 0`).
- Bật `W2`: `W2` nhận ngay `#1001` với cờ `ea.Redelivered == true` (`GIAO LAI`) và chấm xong bình thường (`score=8, student=SV777`).

### 3.4. BT4: Nếu `Notification.Worker` nghe CÙNG hàng đợi `edusubmit.grading.jobs`?
- **Cả hai có cùng nhận một bài không?** **Không.** Khi hai dịch vụ khác loại cùng lắng nghe một hàng đợi, RabbitMQ vẫn coi chúng là *competing consumers* và **chia nhau** các thông điệp theo vòng (ví dụ `Notification.Worker` lấy mất một phần số bài, `Grading.Worker` không bao giờ nhận được các bài đó nên chúng kẹt mãi ở trạng thái `Processing`).
- **Đề xuất cách sửa:** Mỗi dịch vụ phải có **hàng đợi riêng** (ví dụ `edusubmit.grading.jobs` cho `Grading.Worker`, `edusubmit.notifications` cho `Notification.Worker`). Khi muốn một sự kiện (như `SubmissionGraded`) được **mọi** dịch vụ quan tâm cùng nhận bản sao, dùng **`fanout` exchange** (hoặc `topic` exchange) nối tới từng hàng đợi riêng của mỗi dịch vụ (sẽ triển khai ở Bài 7).

---

## 4. Bảng phá thử (Tiêu chí 4)

### 4.1. Phá thử `TaskQueueDemo` (Phần 1)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|:---|:---|:---|:---|
| **Tắt RabbitMQ rồi chạy `MessageSender`** | Không kết nối được cổng `5672`, văng ngoại lệ | Văng `BrokerUnreachableException: Connection failed, host 127.0.0.1:5672` | Producer cần broker đang chạy để mở kết nối AMQP |
| **Gửi JSON hỏng (`hong`)** | Worker không giải mã được `TaskMessage` | `[W2] Thong diep hong, tu choi (nack, requeue=false): { day-khong-phai-json` | Bắt `JsonException` / `task is null` và từ chối không đưa lại hàng đợi |
| **Gửi việc lỗi tạm (`1 tam-thoi`)** | Worker từ chối và trả lại hàng đợi, lần sau xử lý xong | `[W2] TASK-0001 loi tam thoi -> nack, requeue=true` rồi nhận lại `(GIAO LAI)` và `ack` | `requeue: true` trả thông điệp về `Ready`, lần giao lại có `ea.Redelivered == true` |
| **Khai báo lại queue với `durable: false`** | Broker từ chối vì khác tham số ban đầu | Lỗi `406 PRECONDITION_FAILED - inequivalent arg 'durable'` | Cùng tên hàng đợi phải khai báo cùng tham số; muốn đổi phải xóa queue cũ |

### 4.2. Phá thử `AsyncQueueSubmissionSystem` (Phần 2 – EduSubmit)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|:---|:---|:---|:---|
| **POST thiếu `answerText`** | API kiểm tra đầu vào và từ chối trước khi đưa vào hàng đợi | Trả **`400 Bad Request`**: `{"error":"studentId va answerText la bat buoc."}` (không vào hàng đợi) | Đã bổ sung kiểm tra `IsNullOrWhiteSpace` ở `Submission.Api`; nếu bỏ qua bước kiểm tra này ở bản gốc, worker nhận chuỗi rỗng sẽ lỗi hoặc chấm sai |
| **POST `priority = 9` (ngoài `1..3`)** | API từ chối theo ràng buộc BT1 | Trả **`400 Bad Request`**: `{"error":"priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."}` | Kiểm tra hợp lệ ở cửa vào giúp không đưa việc sai vào RabbitMQ |
| **POST JSON hỏng `{ abc`** | Minimal API không đọc được thân JSON | Trả **`400 Bad Request`** (`BadHttpRequestException`), hàng đợi không tăng | ASP.NET Core từ chối ngay khi deserialize JSON lỗi |
| **Tắt RabbitMQ rồi `POST /api/submissions`** | API không kết nối được tới broker cổng `5672` | Trả **`500 Internal Server Error`** (`BrokerUnreachableException`) | Phụ thuộc thời gian lúc nhận bài chuyển từ dịch vụ chấm sang RabbitMQ broker |

---

## 5. Minh chứng kết quả chạy

### 5.1. Phần 1 – `TaskQueueDemo`
1. **Bước 1 – Khởi chạy RabbitMQ Docker (`rabbitmq:3-management`):**
![Bước 1 - RabbitMQ Docker](anh/b1-rabbitmq.jpg)
2. **Bước 2 – Tạo solution `TaskQueueDemo` và build 0 lỗi:**
![Bước 2 - Tạo solution](anh/b2-tao-solution.jpg)
3. **Bước 4 – `MessageSender` gửi 5 việc (`Ready = 5`) & trang quản trị Queues:**
![Bước 4 - MessageSender](anh/b4-messagesender.jpg)
![Bước 4 - RabbitMQ Queues Ready 5](anh/b4-rabbitmq-queues-ready5.png)
4. **Bước 6–7 – 2 worker (`W1`, `W2`) chia việc, `tam-thoi` (`requeue=true`) & `hong` (`requeue=false`):**
![Bước 7 - Worker W1](anh/b7-worker-w1.jpg)
![Bước 7 - Worker W2](anh/b7-worker-w2.jpg)
![Bước 7 - Sender và Queue](anh/b7-sender-queue.jpg)
5. **Luyện tập PI 6.2 – Gửi `3 gap 3` (ưu tiên 3 làm 1s) & thống kê khi dừng worker:**
![Luyện tập PI 6.2](anh/pi62-priority.jpg)
6. **Phá thử – Tắt RabbitMQ rồi chạy `MessageSender`:**
![Phá thử tắt RabbitMQ](anh/phathu-tat-rabbitmq.jpg)

### 5.2. Phần 2 – `AsyncQueueSubmissionSystem` (EduSubmit)
1. **E1 – Tạo solution `AsyncQueueSubmissionSystem` và build 0 lỗi:**
![E1 - Tạo solution](anh/e1-tao-solution.jpg)
2. **E3 – Chạy `Submission.Api` khi chưa có worker (`202 Accepted`, `400`, `404`, `Ready = 4`):**
![E3 - API 202](anh/e3-api-202.jpg)
![E3 - RabbitMQ Queues Ready 4](anh/e3-rabbitmq-queues-ready4.png)
3. **E5 – Bật `Grading.Worker` chấm 4 bài tồn đọng (`Da cham`, hàng đợi về `0`):**
![E5 - Grading.Worker](anh/e5-grading-worker.jpg)
4. **BT2 – Chạy 3 `Grading.Worker` (`W1`, `W2`, `W3`) chia 10 bài (`3/4/3`):**
![BT2 - 3 Workers](anh/bt2-3-workers.jpg)
5. **BT3 – Tắt `W1` trước khi `ack` (`Unacked 1` $\rightarrow$ `Ready 1`) rồi bật `W2` (`GIAO LAI`):**
![BT3 - Giao lại](anh/bt3-giao-lai.jpg)
6. **Phá thử EduSubmit – Tắt RabbitMQ rồi `POST /api/submissions` (`500 BrokerUnreachableException`):**
![Phá thử EduSubmit 500](anh/phathu-edusubmit-500.jpg)

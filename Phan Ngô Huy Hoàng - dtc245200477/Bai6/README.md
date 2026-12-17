# BÀI 6: XỬ LÝ BẤT ĐỒNG BỘ VỚI HÀNG ĐỢI VÀ WORKER SERVICE (PHẦN 1 – TaskQueueDemo)

- **Họ và tên:** Phan Ngô Huy Hoàng
- **Mã sinh viên:** `dtc245200477`
- **Lớp:** CNTT K23C – Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Môn học:** Phát triển ứng dụng phân tán
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## 1. Cấu trúc thư mục (Phần 1 – TaskQueueDemo)

```text
Phan Ngô Huy Hoàng - dtc245200477/
└── Bai6/
    ├── README.md                          # Giải thích kỹ thuật, bảng phá thử & minh chứng kết quả chạy
    ├── anh/                               # Ảnh chụp kết quả từng câu lệnh & trang quản trị RabbitMQ
    └── TaskQueueDemo/                     # Solution demo RabbitMQ & Worker Service
        ├── TaskQueueDemo.slnx
        ├── .gitignore
        └── src/
            ├── Messaging.Contracts/       # QueueNames.TaskQueue ("demo.task.queue") & TaskMessage
            ├── MessageSender/             # Producer console gửi thông điệp JSON, hỗ trợ priority & hong
            └── TaskProcessor/             # Worker Service (BackgroundService, ack/nack, prefetch, recovery)
```

---

## 2. Tóm tắt kiến thức & Kỹ thuật áp dụng

1. **Hàng đợi tách rời thời gian (Temporal Decoupling):**
   - **Producer (`MessageSender`)** gửi thông điệp vào hàng đợi `demo.task.queue` qua `BasicPublishAsync` (kiểu *put không chặn*) rồi thoát ngay, không cần biết worker có đang bật hay không.
   - **Broker (`RabbitMQ`)** lưu giữ thông điệp bền vững (`durable: true`, `Persistent = true`) đến khi có worker nhận.
   - **Consumer (`TaskProcessor`)** chạy nền bằng `BackgroundService`, đăng ký `AsyncEventingBasicConsumer` + `BasicConsumeAsync` (kiểu *notify*), chỉ gửi `BasicAckAsync` sau khi xử lý xong.
2. **Xác nhận thông điệp (`ack` / `nack`) với `autoAck: false`:**
   - **Thành công:** `BasicAckAsync(ea.DeliveryTag, multiple: false)` $\rightarrow$ broker xóa thông điệp.
   - **Lỗi tạm thời (`tam-thoi` lần đầu):** `BasicNackAsync(..., requeue: true)` $\rightarrow$ trả lại hàng đợi để worker khác (hoặc chính nó) nhận lại với cờ `Redelivered = true` (`GIAO LAI`).
   - **Thông điệp hỏng (`hong`, JSON không hợp lệ):** `BasicNackAsync(..., requeue: false)` $\rightarrow$ loại bỏ khỏi hàng đợi để tránh lặp vô tận.
3. **Chia việc công bằng với `Prefetch` (`BasicQosAsync`):**
   - Đặt `prefetchCount: 1` để mỗi worker chỉ giữ tối đa 1 thông điệp chưa `ack`, giúp nhiều worker (`W1`, `W2`) chia đều công việc theo tốc độ xử lý thật (*competing consumers*).
4. **Luyện tập PI 6.2 (Mức ưu tiên & thống kê khi dừng worker):**
   - `MessageSender` nhận đối số thứ 3 là mức ưu tiên (`1–3`) và gắn vào `TaskMessage.Priority`.
   - `TaskProcessor` in mức ưu tiên; việc có `Priority >= 3` chỉ xử lý `1` giây thay vì `2` giây; khi dừng (`Ctrl+C` / `CTRL_BREAK_EVENT`) in tổng số việc đã xong và số lần `nack`.

---

## 3. Bảng phá thử `TaskQueueDemo`

| Thao tác | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|:---|:---|:---|:---|
| **Tắt RabbitMQ rồi chạy `MessageSender`** | Không kết nối được cổng `5672`, văng ngoại lệ | Văng `BrokerUnreachableException: Connection failed, host 127.0.0.1:5672` | Producer cần broker đang chạy để mở kết nối AMQP |
| **Gửi JSON hỏng (`hong`)** | Worker không giải mã được `TaskMessage` | `[W2] Thong diep hong, tu choi (nack, requeue=false): { day-khong-phai-json` | Bắt `JsonException` / `task is null` và từ chối không đưa lại hàng đợi |
| **Gửi việc lỗi tạm (`1 tam-thoi`)** | Worker từ chối và trả lại hàng đợi, lần sau xử lý xong | `[W2] TASK-0001 loi tam thoi -> nack, requeue=true` rồi nhận lại `(GIAO LAI)` và `ack` | `requeue: true` trả thông điệp về `Ready`, lần giao lại có `ea.Redelivered == true` |
| **Khai báo lại queue với `durable: false`** | Broker từ chối vì khác tham số ban đầu | Lỗi `406 PRECONDITION_FAILED - inequivalent arg 'durable'` | Cùng tên hàng đợi phải khai báo cùng tham số; muốn đổi phải xóa queue cũ |
| **Đặt `autoAck: true`, tắt worker khi đang xử lý** | Thông điệp bị mất khi worker sập | Broker xóa ngay khi giao nên việc đang làm dở bị mất | Phải dùng `autoAck: false` và `BasicAckAsync` sau khi làm xong |
| **Bên nhận gõ sai tên hàng đợi** | Không báo lỗi nhưng worker không nhận được việc | Worker chờ mãi; trên broker xuất hiện 2 hàng đợi khác nhau | `QueueDeclareAsync` tự tạo mới nếu tên chưa tồn tại; dùng hằng `QueueNames.TaskQueue` để tránh gõ sai |

---

## 4. Minh chứng kết quả từng bước

### 4.1. Bước 1 – Khởi chạy RabbitMQ bằng Docker (`rabbitmq:3-management`)
![Bước 1 - RabbitMQ Docker](anh/b1-rabbitmq.jpg)

### 4.2. Bước 2 – Tạo solution `TaskQueueDemo` (3 project) và build 0 lỗi
![Bước 2 - Tạo solution](anh/b2-tao-solution.jpg)

### 4.3. Bước 4 – Chạy `MessageSender` gửi 5 việc khi chưa có worker (`Ready = 5`)
![Bước 4 - MessageSender](anh/b4-messagesender.jpg)

Ảnh chụp trang quản trị RabbitMQ (`http://localhost:15672/#/queues`) hiển thị `demo.task.queue` với `Ready = 5`, `Unacked = 0`, `Total = 5`:
![Bước 4 - RabbitMQ Queues Ready 5](anh/b4-rabbitmq-queues-ready5.png)

### 4.4. Bước 6–7 – Chạy 2 worker (`W1`, `W2`) chia việc, xử lý `tam-thoi` (`requeue=true`) và `hong` (`requeue=false`)
- Worker `W1`:
![Bước 7 - Worker W1](anh/b7-worker-w1.jpg)

- Worker `W2`:
![Bước 7 - Worker W2](anh/b7-worker-w2.jpg)

- Gửi `1 tam-thoi`, `hong` và kiểm tra hàng đợi về `0`:
![Bước 7 - Sender và Queue](anh/b7-sender-queue.jpg)

### 4.5. Luyện tập PI 6.2 – Gửi `3 gap 3` (ưu tiên 3 làm 1 giây) và thống kê khi dừng worker
![Luyện tập PI 6.2](anh/pi62-priority.jpg)

### 4.6. Phá thử – Tắt RabbitMQ rồi chạy `MessageSender` (`BrokerUnreachableException`)
![Phá thử tắt RabbitMQ](anh/phathu-tat-rabbitmq.jpg)

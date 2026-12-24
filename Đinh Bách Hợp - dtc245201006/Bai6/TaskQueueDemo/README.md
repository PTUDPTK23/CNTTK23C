# Bài 6 – Phần 2: TaskQueueDemo (RabbitMQ & Worker Service)

- **Sinh viên:** Đinh Bách Hợp
- **MSSV:** dtc245201006
- **Lớp:** CNTTK23C

## 1. Cấu trúc solution

- `Messaging.Contracts`: Chứa hằng số tên hàng đợi (`QueueNames.TaskQueue = "demo.task.queue"`) và record `TaskMessage`.
- `MessageSender` (Producer): Kết nối RabbitMQ, khai báo hàng đợi `durable: true`, tuần tự hóa JSON sang UTF-8 byte và gửi thông điệp (`Persistent = true`).
- `TaskProcessor` (Consumer / Worker Service): Chạy nền bằng `BackgroundService`, dùng `BasicQosAsync` (prefetch = 1), nhận thông điệp với `autoAck: false`, xử lý 3 nhánh `ack` / `nack` và đọc cấu hình từ `appsettings.json`.

## 2. Kết quả thực hiện từng bước (Bước 1 – Bước 8)

### Bước 1: Bật RabbitMQ bằng Docker

![Overview RabbitMQ](anh/b1-management-overview.png)

### Bước 2: Tạo solution và 3 project

![Build solution](anh/b2-build-ok.png)

### Bước 3: Hợp đồng dùng chung (`Messaging.Contracts`)

![Tạo TaskMessage](anh/b3-tao-task.png)

### Bước 4: `MessageSender` gửi 5 việc khi chưa có worker (`Ready = 5`)

![MessageSender gửi việc](anh/b4-sender.png)
![Queues Ready = 5](anh/b4-queues-ready5.png)

### Bước 5: Khung Worker Service (`TaskProcessor`)

![Build Worker Service](anh/b5-build-ok.png)

### Bước 6: Consumer trong `BackgroundService` (chưa `ack`, chưa `prefetch`)

Worker nhận toàn bộ 5 việc cùng lúc nhưng chưa gọi `BasicAckAsync`, nên trên RabbitMQ hiện `Ready = 0`, `Unacked = 5`. Khi tắt worker (`Ctrl+C`), 5 việc tự quay về `Ready = 5`.
![Worker nhận 5 việc](anh/b6-worker-nhan-viec.png)
![Queues Unacked = 5](anh/b6-queues-unacked5.png)

### Bước 7: `ack` / `nack` 3 trường hợp và `prefetch = 1`

Chạy song song 2 worker (`W1`, `W2`) chia nhau 5 việc không trùng lặp; thử nghiệm lỗi tạm thời (`tam-thoi` → `nack, requeue=true`, được giao lại với nhãn `GIAO LAI`) và thông điệp hỏng (`hong` → `nack, requeue=false`).
![Hai worker chia việc và ack/nack](anh/b7-hai-worker-ack-nack.png)
![Queues sạch về 0](anh/b7-queues-sach.png)

### Bước 8: Cấu hình `appsettings.json` và vòng đời kết nối

Ghi đè cấu hình bằng đối số dòng lệnh (`--Worker:Name=W-Test --Worker:DelaySeconds=1`) mà không cần sửa code.
![Test cấu hình Bước 8](anh/b8phathu.png)

---

## 3. Phá thử TaskQueueDemo

| Thao tác                                       | Dự đoán                                                      | Kết quả thật                                                               | Giải thích                                                            |
| :--------------------------------------------- | :----------------------------------------------------------- | :------------------------------------------------------------------------- | :-------------------------------------------------------------------- |
| Đặt `autoAck: true`, tắt worker khi đang xử lý | Thông điệp đang làm dở sẽ bị mất, không quay lại hàng đợi    | Thông điệp MẤT (hàng đợi về `Ready = 0`, `Unacked = 0` dù chưa xử lý xong) | Broker xóa thông điệp ngay khi vừa giao, không chờ worker xác nhận    |
| Quên gọi `BasicAckAsync`                       | Thông điệp nằm kẹt ở `Unacked`, tắt worker sẽ trả về `Ready` | `Unacked = 5` giữ mãi; tắt worker (`Ctrl+C`) → quay về `Ready = 5`         | Broker chờ xác nhận; khi mất kết nối TCP, broker đẩy việc về hàng đợi |
| Khai báo lại hàng đợi với `durable: false`     | RabbitMQ sẽ báo lỗi vì khác tham số đã tạo trước đó          | Lỗi `406 PRECONDITION_FAILED` (`inequivalent arg 'durable'`)               | Hàng đợi cùng tên bắt buộc phải khai báo trùng khớp tham số           |
| Tắt RabbitMQ rồi chạy `MessageSender`          | Không kết nối được tới broker và báo lỗi                     | Ném ngoại lệ `BrokerUnreachableException`                                  | Không có broker đang chạy thì producer không thể gửi thông điệp       |

### Ảnh minh chứng các ca phá thử

- **Ca 2 – Tắt RabbitMQ rồi chạy `MessageSender`:**
  ![Phá thử ca 2](anh/b8testca2.png)
- **Ca 3 – Khai báo lại `durable: false`:**
  ![Phá thử ca 3](anh/b8testca3.png)
- **Ca 4 – Đặt `autoAck: true` và tắt ngang worker:**
  ![Phá thử ca 4 terminal](anh/b8testca4.png)
  ![Phá thử ca 4 RabbitMQ](anh/b8testweb.png)

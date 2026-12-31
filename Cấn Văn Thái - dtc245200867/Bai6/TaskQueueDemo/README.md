# Bài 6 – Phần 2: TaskQueueDemo (Hàng đợi công việc với RabbitMQ)

* **Sinh viên thực hiện:** Cấn Văn Thái – MSSV: `DTC245200867` – Lớp: `CNTTK23C`
* **Môi trường thực hiện:**
  * **Host:** Windows 10 (VS Code, .NET SDK, `RabbitMQ.Client` `7.2.2`)
  * **Broker:** RabbitMQ `3.13.7` chạy trên máy ảo VMware Ubuntu (`192.168.119.128`)
  * **Cổng kết nối:** `5672` (AMQP), `15672` (Management Web UI)

---

## 1. Cấu trúc thư mục

```text
TaskQueueDemo/
├── TaskQueueDemo.slnx
├── images/
│   ├── buoc1.png
│   ├── buoc2.png
│   ├── buoc3.png
│   ├── buoc4.png
│   ├── buoc5.png
│   ├── buoc6.png
│   └── buoc7.png
├── src/
│   ├── Messaging.Contracts/      # Định nghĩa message contract (TaskMessage, QueueNames)
│   ├── MessageSender/            # Producer gửi công việc vào hàng đợi
│   └── TaskProcessor/            # Worker Service (Consumer) nhận và xử lý công việc
└── README.md
```

---

## 2. Mục tiêu & Cơ chế hoạt động

* **Producer (`MessageSender`):** Đóng gói đối tượng `TaskMessage` thành JSON và đẩy vào hàng đợi bền vững `demo.task.queue` (`durable: true`). Producer gửi xong là kết thúc, không cần chờ Worker xử lý.
* **Broker (RabbitMQ):** Lưu trữ an toàn các thông điệp trong `demo.task.queue` cho đến khi có Worker sẵn sàng nhận.
* **Consumer (`TaskProcessor` – `QueueWorker`):**
  * Đăng ký `IConnection` dạng Singleton với `AutomaticRecoveryEnabled = true` để tự động kết nối lại khi mất mạng.
  * Sử dụng `BasicQosAsync(prefetchCount: 1)` để mỗi Worker chỉ nhận xử lý 1 công việc tại một thời điểm.
  * Dùng cơ chế xác nhận thủ công (`autoAck: false`):
    * Xử lý thành công (giả lập 2 giây) → gửi `BasicAckAsync` để RabbitMQ xóa công việc khỏi hàng đợi.
    * Thông điệp lỗi / không giải mã được JSON → gửi `BasicNackAsync(..., requeue: false)` để từ chối và tránh lặp vô hạn.

---

## 3. Hướng dẫn chạy

### Bước 1: Kiểm tra RabbitMQ
Đảm bảo RabbitMQ đang chạy trên máy ảo Ubuntu (`192.168.119.128`). Mở trình duyệt truy cập `http://192.168.119.128:15672` (tài khoản mặc định: `guest` / `guest`).

### Bước 2: Build solution
Mở Terminal tại thư mục `TaskQueueDemo/`:
```powershell
dotnet build TaskQueueDemo.slnx
```

### Bước 3: Chạy Producer (`MessageSender`) gửi 5 công việc
```powershell
$env:RabbitMQ__HostName="192.168.119.128"
dotnet run --project src/MessageSender
```
Kết quả mẫu:
```text
[15:10:00.931] Da gui TASK-0001: Cham bai 1 (107 byte)
[15:10:00.937] Da gui TASK-0002: Cham bai 2 (107 byte)
[15:10:00.937] Da gui TASK-0003: Cham bai 3 (107 byte)
[15:10:00.937] Da gui TASK-0004: Cham bai 4 (107 byte)
[15:10:00.937] Da gui TASK-0005: Cham bai 5 (107 byte)
Xong. Da dua 5 cong viec vao 'demo.task.queue' tai 192.168.119.128. Khong cho ai xu ly!
```
> Trên RabbitMQ UI (tab **Queues**), hàng đợi `demo.task.queue` hiển thị **`Ready = 5`**, **`Unacked = 0`**, **`Total = 5`**.

### Bước 4: Chạy Worker (`TaskProcessor`) xử lý công việc
Đảm bảo file `src/TaskProcessor/appsettings.json` đã cấu hình `"HostName": "192.168.119.128"`, sau đó chạy:
```powershell
dotnet run --project src/TaskProcessor
```
Kết quả mẫu:
```text
[W1] Nhan TASK-0001: Cham bai 1 -> dang xu ly 2s...
[W1] Xong TASK-0001 -> ack. Tong da xu ly: 1
[W1] Nhan TASK-0002: Cham bai 2 -> dang xu ly 2s...
[W1] Xong TASK-0002 -> ack. Tong da xu ly: 2
[W1] Nhan TASK-0003: Cham bai 3 -> dang xu ly 2s...
[W1] Xong TASK-0003 -> ack. Tong da xu ly: 3
[W1] Nhan TASK-0004: Cham bai 4 -> dang xu ly 2s...
[W1] Xong TASK-0004 -> ack. Tong da xu ly: 4
[W1] Nhan TASK-0005: Cham bai 5 -> dang xu ly 2s...
[W1] Xong TASK-0005 -> ack. Tong da xu ly: 5
```
> Kiểm tra lại trên RabbitMQ UI (tab **Queues**): hàng đợi `demo.task.queue` trở về **`Ready = 0`**, **`Unacked = 0`**.

---

## 4. Minh chứng thực hiện

* **Hàng đợi chờ xử lý (`Ready = 5`, `Unacked = 0`):**
  ![Bước 4 - Hàng đợi có 5 message](images/buoc4.png)

* **Worker xử lý xong và gửi `ack` đủ 5 việc:**
  ![Bước 7 - Worker ack](images/buoc7.png)

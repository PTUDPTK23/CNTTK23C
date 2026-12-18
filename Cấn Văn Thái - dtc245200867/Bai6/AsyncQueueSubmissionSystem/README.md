# Bài 6 – Phần 3: AsyncQueueSubmissionSystem (Hệ thống EduSubmit bất đồng bộ với RabbitMQ)

* **Sinh viên thực hiện:** Cấn Văn Thái – MSSV: `DTC245200867` – Lớp: `CNTTK23C`
* **Môi trường thực hiện:**
  * **Host:** Windows 10 (VS Code, .NET SDK, `RabbitMQ.Client` `7.2.2`)
  * **Broker:** RabbitMQ `3.13.7` chạy trên máy ảo VMware Ubuntu (`192.168.119.128`)
  * **Cổng kết nối:** `5672` (AMQP), `15672` (Management Web UI)
  * **API:** `http://localhost:5046`

---

## 1. Cấu trúc thư mục

```text
AsyncQueueSubmissionSystem/
├── AsyncQueueSubmissionSystem.slnx
├── requests.http
├── images/
│   ├── buoc1.png
│   ├── buoc2.png
│   ├── buoc3.1.png
│   ├── buoc3.2.png
│   ├── buoc4.png
│   ├── buoc5.1.png
│   └── buoc5.2.png
├── src/
│   ├── EduSubmit.Contracts/      # Message contract & tên hàng đợi (edusubmit.grading.jobs)
│   ├── Submission.Api/           # API nhận bài nộp, lưu trạng thái, đẩy job vào queue, trả 202
│   └── Grading.Worker/           # Console worker nhận job, chấm điểm (2s), gửi ack/nack
└── README.md
```

---

## 2. Cơ chế hoạt động

1. **Client** gửi `POST /api/submissions` tới `Submission.Api`.
2. **`Submission.Api`** thực hiện 3 việc:
   * Cấp `submissionId` tự tăng (`Interlocked.Increment`) và lưu trạng thái `"Processing"` vào `SubmissionStore` (`ConcurrentDictionary<int, string>`).
   * Dùng `RabbitMqPublisher` đẩy `GradingJobMessage` (persistent) vào hàng đợi bền vững `edusubmit.grading.jobs`.
   * Trả ngay **`HTTP/1.1 202 Accepted`** kèm header `Location` và `statusUrl`.
3. **`Grading.Worker`** (Console App):
   * Đọc địa chỉ RabbitMQ từ biến môi trường `RabbitMq__HostName`.
   * Lắng nghe `edusubmit.grading.jobs` với `autoAck: false`.
   * Giả lập chấm bài trong **2 giây**, tính điểm theo độ dài `answerText`:
     * `≥ 80` ký tự: **10**
     * `≥ 40` ký tự: **8**
     * `≥ 12` ký tự: **6**
     * Ngắn hơn: **3**
   * **Chấm xong mới gọi `BasicAckAsync`** để tránh mất bài nếu worker dừng đột ngột; nếu message lỗi/null thì gọi `BasicNackAsync(..., requeue: false)`.

---

## 3. Hướng dẫn chạy

### Bước 1: Đảm bảo RabbitMQ đang chạy
Truy cập `http://192.168.119.128:15672` (tài khoản mặc định: `guest` / `guest`).

### Bước 2: Build solution
```powershell
dotnet build AsyncQueueSubmissionSystem.slnx
```

### Bước 3: Chạy `Submission.Api` (Terminal 1)
```powershell
dotnet run --project src/Submission.Api
```
API lắng nghe tại `http://localhost:5046`.

### Bước 4: Test gửi bài bằng `requests.http` (khi chưa bật worker)
Gửi 4 lần `POST /api/submissions` hợp lệ:
* Cả 4 lần đều trả về **`HTTP/1.1 202 Accepted`** kèm `"status": "Processing"`.
* `GET /api/submissions/9999` trả `404`.
* `POST` JSON hỏng `{ abc` trả `400` (không vào hàng đợi).
* Trên RabbitMQ UI: `edusubmit.grading.jobs` hiển thị **`Ready = 4`**, **`Unacked = 0`**.

### Bước 5: Chạy `Grading.Worker` (Terminal 2)
```powershell
$env:RabbitMq__HostName="192.168.119.128"
dotnet run --project src/Grading.Worker
```
Kết quả mẫu:
```text
Grading.Worker dang lang nghe 'edusubmit.grading.jobs' tai 192.168.119.128...
Da cham submission 1: score=8, student=DTC245200867, assignment=LAB06
Da cham submission 2: score=8, student=DTC245200867, assignment=LAB06
Da cham submission 3: score=8, student=DTC245200867, assignment=LAB06
Da cham submission 4: score=8, student=DTC245200867, assignment=LAB06
```
> Kiểm tra lại RabbitMQ UI (tab **Queues and Streams**): `edusubmit.grading.jobs` trở về **`Ready = 0`**, **`Unacked = 0`**.

---

## 4. Giải thích kiến trúc & Câu hỏi lý thuyết

### Vì sao `POST /api/submissions` trả `202 Accepted` thay vì `200 OK`?
* Chấm bài mất nhiều thời gian (mô phỏng 2 giây, thực tế có thể lâu hơn). Nếu trả `200 OK`, client phải treo chờ worker chấm xong mới nhận được phản hồi.
* Trả `202 Accepted` nghĩa là **"yêu cầu đã được tiếp nhận và đang đưa vào xử lý"**, giúp giải phóng client ngay lập tức (~10ms) và trả kèm `statusUrl` để client chủ động kiểm tra lại sau.

### Luồng 5 bước
1. Client gửi `POST /api/submissions` tới `Submission.Api`.
2. `Submission.Api` cấp `submissionId` (trạng thái `"Processing"`) và lưu vào `SubmissionStore`.
3. `Submission.Api` đẩy `GradingJobMessage` vào hàng đợi `edusubmit.grading.jobs` trên RabbitMQ.
4. `Submission.Api` trả ngay `202 Accepted` kèm `Location` / `statusUrl` cho Client.
5. `Grading.Worker` kéo việc từ `edusubmit.grading.jobs`, chấm 2 giây rồi gửi `BasicAckAsync` để RabbitMQ xóa việc.

### `Ready` và `Unacked` khác nhau thế nào?
* **`Ready`:** Số lượng message đang nằm chờ trong hàng đợi, chưa được worker nào lấy.
* **`Unacked`:** Số lượng message đã được giao cho worker nhưng worker **chưa gửi `ack`** (đang xử lý hoặc bị kẹt lỗi trước `ack`).

### Bảng BT2 – Chạy 3 worker, 10 bài (chia tải)
| Worker | Vai trò / Bài đã chấm | Tổng số bài |
| :--- | :--- | :--- |
| **W1** | Nhận và chấm tuần tự qua `edusubmit.grading.jobs` (ví dụ: 1002, 1006, 1009) | 3 |
| **W2** | Nhận và chấm tuần tự qua `edusubmit.grading.jobs` (ví dụ: 1003, 1005, 1008) | 3 |
| **W3** | Nhận và chấm tuần tự qua `edusubmit.grading.jobs` (ví dụ: 1001, 1004, 1007, 1010) | 4 |
| **Tổng** | **Không bài nào trùng**, rút ngắn thời gian từ ~20s (1 worker) xuống ~8s (3 worker) | **10** |

### Trả lời BT4 – Vì sao không cho `Notification.Worker` nghe chung queue `edusubmit.grading.jobs`?
* Một queue dùng cơ chế **cạnh tranh (competing consumers)**: mỗi message chỉ giao cho **một** consumer duy nhất.
* Nếu `Notification.Worker` nghe chung queue với `Grading.Worker`, nó sẽ lấy mất một phần bài nộp khiến các bài đó không được chấm và bị kẹt ở trạng thái `Processing` mãi mãi.

---

## 5. Phá thử (Kiểm thử lỗi & trường hợp biên)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| **`POST` thiếu `answerText`** | Worker lỗi hoặc điểm mặc định thấp | `202` khi gửi; worker lỗi trước `ack` (hoặc `nack` nếu đã bắt lỗi null) | Không kiểm tra đầu vào ở API; nếu lỗi xảy ra trước `ack` thì message bị kẹt ở `Unacked = 1` |
| **`POST` JSON hỏng `{ abc`** | Trả lỗi `400` ngay | `400 Bad Request`, không vào hàng đợi | Minimal API từ chối khi đọc và deserialize JSON body |
| **Tắt RabbitMQ rồi `POST`** | API báo lỗi kết nối | `500 BrokerUnreachableException` | Phụ thuộc đã chuyển từ gRPC sang RabbitMQ broker |
| **Đổi tên `GradingQueue` ở worker** | Worker không nhận được bài | Worker chờ mãi; xuất hiện 2 hàng đợi trên `15672` | Gõ khác tên queue sẽ tự khai báo một hàng đợi mới |

---

## 6. Minh chứng thực hiện

* **Bước 1 – Tạo solution và 3 project:**
  ![Bước 1](images/buoc1.png)

* **Bước 2 – Định nghĩa `EduSubmit.Contracts`:**
  ![Bước 2](images/buoc2.png)

* **Bước 3 – `Submission.Api` trả `202 Accepted` khi nhận bài:**
  ![Bước 3.1 - API 202](images/buoc3.1.png)

* **Bước 3 – Hàng đợi giữ 4 việc khi chưa có worker (`Ready = 4`, `Unacked = 0`):**
  ![Bước 3.2 - Ready 4](images/buoc3.2.png)

* **Bước 4 – Code `Grading.Worker` (chấm 2s rồi mới ack):**
  ![Bước 4](images/buoc4.png)

* **Bước 5 – Worker chấm xong 4 bài (`score=8`):**
  ![Bước 5.1 - Worker done](images/buoc5.1.png)

* **Bước 5 – Hàng đợi sạch sau khi worker ack (`Ready = 0`, `Unacked = 0`):**
  ![Bước 5.2 - Queue empty](images/buoc5.2.png)

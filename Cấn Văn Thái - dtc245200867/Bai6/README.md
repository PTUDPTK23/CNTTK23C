# Bài thực hành số 6: Hệ thống nộp bài và chấm bài bất đồng bộ với RabbitMQ (`AsyncQueueSubmissionSystem`)

## 1. Thông tin sinh viên
* **Họ và tên:** Cấn Văn Thái
* **MSSV:** DTC245200867
* **Lớp:** CNTTK23C
* **Đường dẫn dự án:** `D:\Code_demo\Cấn Văn Thái - dtc245200867\Bai6`
* **Nhánh (branch):** `bai6`
* **Mã commit ngắn:** `503c4a8`

## 2. Môi trường và kiến trúc hệ thống
Hệ thống sử dụng mô hình **Producer – Queue – Consumer** bất đồng bộ:
* **RabbitMQ Broker:** chạy trong Docker container trên máy ảo Ubuntu (`192.168.119.128`)
  * AMQP Port: `5672`
  * Management UI: `http://192.168.119.128:15672`
  * Hàng đợi (queue): `edusubmit.grading.jobs` (`classic`, `durable: true`)
* **Submission.Api (.NET):** chạy trên Windows (`http://localhost:5046`), tiếp nhận bài nộp qua HTTP REST API, đẩy job vào RabbitMQ và trả ngay `202 Accepted`.
* **Grading.Worker (.NET):** chạy trên Windows, lắng nghe `edusubmit.grading.jobs`, chấm bài giả lập theo biến môi trường `GRADING_DELAY_SECONDS` và gửi `ack` thủ công sau khi chấm xong.

### Cấu trúc thư mục
```text
Bai6/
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
└── AsyncQueueSubmissionSystem/
    ├── requests.http
    └── src/
        ├── Submission.Api/
        ├── Grading.Worker/
        └── ...
```

## 3. Hướng dẫn chạy nhanh

### Bước 1: Khởi động RabbitMQ trên Ubuntu VM (`192.168.119.128`)
```bash
docker start rabbitmq
docker ps
```

### Bước 2: Chạy `Submission.Api` (Terminal 1 – PowerShell)
```powershell
git rev-parse --short HEAD
$env:RabbitMq__HostName="192.168.119.128"
dotnet run --project AsyncQueueSubmissionSystem/src/Submission.Api
```

### Bước 3: Chạy `Grading.Worker` (Terminal 2 – PowerShell)
```powershell
git rev-parse --short HEAD
$env:RabbitMq__HostName="192.168.119.128"
$env:WORKER_NAME="W1"
$env:GRADING_DELAY_SECONDS="2"
dotnet run --project AsyncQueueSubmissionSystem/src/Grading.Worker
```

## 4. Kết quả kiểm thử và ảnh minh chứng

| Mã ca | Mô tả kịch bản | Kết quả mong đợi | Kết quả thực tế | Ảnh minh chứng |
| :--- | :--- | :--- | :--- | :--- |
| **CD1** | Nộp bài hợp lệ khi hệ thống đang chạy | API trả `202 Accepted`, trạng thái `Processing` | API trả `202 Accepted` kèm `Location` và `statusUrl` | ![CD1](anh/CD1.png) |
| **CD2** | Worker nhận và chấm bài thành công | Worker in log chấm xong, RabbitMQ về `0` | Worker xử lý xong bài và queue trở về `Ready = 0`, `Unacked = 0` | ![CD2](anh/CD2.png) |
| **PT1** | Gửi request thiếu `answerText` (mục 5 `requests.http`) | API vẫn trả `202`, Worker lỗi trước khi `ack`, queue kẹt `Unacked = 1` | API trả `202 Accepted` (`submissionId: 6`), Worker dừng ở `[W1] Nhan #6, cham 2s...` (không in `Da cham`), RabbitMQ hiện `Ready = 0, Unacked = 1, Total = 1` | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ (`docker stop rabbitmq`) rồi `POST` bài mới (mục 7) | API trả `500 Internal Server Error` kèm `BrokerUnreachableException` | Sau khi khởi động lại API trong lúc RabbitMQ đang tắt, API trả `500 Internal Server Error` kèm `RabbitMQ.Client.Exceptions.BrokerUnreachableException` | ![PT2](anh/PT2.png) |
| **PT3a** | Chạy `W1` với delay lớn (`60s`), nộp 1 bài | `W1` đang giữ message chưa `ack`, RabbitMQ hiện `Unacked = 1` | `Submission.Api` trả `202 Accepted` (`submissionId: 4`), `W1` in `[W1] Nhan #4, cham 60s...`, RabbitMQ hiện `Ready = 0, Unacked = 1, Total = 1` | ![PT3a](anh/PT3a.png) |
| **PT3b** | Tắt `W1` bằng `Ctrl + C` trước khi hết `60s`, bật `W2` (`2s`) | RabbitMQ tự giao lại message cho `W2` (`GIAO LAI`) và chấm xong | `W2` in `[W2] Nhan #1 GIAO LAI, cham 2s...` và `Da cham submission 1: score=8, student=DTC245200867`, RabbitMQ về `Ready = 0, Unacked = 0` | ![PT3b](anh/PT3b.png) |
| **PT4a** | Tắt Worker, gửi 3 bài hợp lệ liên tiếp (mục 2) | Hàng đợi giữ nguyên 3 job chờ (`Ready = 3, Unacked = 0`) | `Submission.Api` trả `202 Accepted` cho cả 3 bài, RabbitMQ hiện `Ready = 3, Unacked = 0, Total = 3` | ![PT4a](anh/PT4a.png) |
| **PT4b** | Bật lại Worker (`W1`, delay `2s`) | Worker chấm đủ 3 bài tồn, queue về `0` | `W1` in đủ 3 dòng `Da cham submission 2`, `3`, `4` (`student=DTC245200867, assignment=LAB06`), RabbitMQ về `Ready = 0, Unacked = 0, Total = 0` | ![PT4b](anh/PT4b.png) |

## 5. Chi tiết kiểm tra từng nhóm ca

### Nhóm cơ bản (CD1, CD2)
![CD1](anh/CD1.png)
![CD2](anh/CD2.png)

### Ca PT1 – Gửi thiếu `answerText`
![PT1](anh/PT1.png)

### Ca PT2 – Tắt RabbitMQ rồi gửi bài
![PT2](anh/PT2.png)

### Ca PT3a & PT3b – Worker sập giữa lúc chấm và cơ chế giao lại (`GIAO LAI`)
![PT3a](anh/PT3a.png)
![PT3b](anh/PT3b.png)

### Ca PT4a & PT4b – Worker tắt tạm thời, hàng đợi giữ bài và xử lý bù khi bật lại
![PT4a](anh/PT4a.png)
![PT4b](anh/PT4b.png)

## 6. Nhận xét
* **Tách rời API và tác vụ nặng:** `Submission.Api` phản hồi ngay `202 Accepted` mà không chờ chấm bài xong.
* **Cơ chế Manual Ack và Redelivery:** Nhờ chỉ gọi `ack` sau khi chấm xong, khi worker lỗi (PT1) hoặc dừng đột ngột giữa chừng (PT3), message không bị mất mà được kẹt ở `Unacked` và tự động giao lại cho worker khác (`GIAO LAI`) khi kết nối đóng.
* **Lưu trữ bền vững trong hàng đợi:** Khi worker ngừng hoạt động (PT4a), các bài nộp vẫn nằm an toàn trong `edusubmit.grading.jobs` (`Ready = 3`) và được xử lý hết khi worker chạy lại (PT4b).

# BÀI 6: HÀNG ĐỢI RABBITMQ VÀ WORKER

## 1. Mục tiêu bài thực hành

- Tìm hiểu cơ chế hàng đợi tin nhắn RabbitMQ.
- Xây dựng ứng dụng gửi và nhận thông điệp.
- Xây dựng hệ thống tiếp nhận bài nộp và chấm bài bất đồng bộ.
- Thực hành xử lý thông điệp bằng Worker.
- Tìm hiểu ACK, Ready, Unacked và Priority.

## 2. Môi trường và công nghệ sử dụng

- Hệ điều hành: Windows
- Ngôn ngữ: C#
- Nền tảng: .NET 10
- Công cụ lập trình: Visual Studio Code
- Message Broker: RabbitMQ
- RabbitMQ Client: RabbitMQ.Client
- Docker Desktop

## 3. Cấu trúc thư mục dự án

```text
Bai6
├── TaskQueueDemo
│   ├── Messaging.Contracts
│   ├── MessageSender
│   └── TaskProcessor
│
└── AsyncQueueSubmissionSystem
    ├── src
    │   ├── EduSubmit.Contracts
    │   ├── Submission.Api
    │   └── Grading.Worker
    ├── README.md
    ├── requests.http
    └── AsyncQueueSubmissionSystem.slnx
```

## 4. Phần 1: TaskQueueDemo

### 4.1. Giới thiệu

Xây dựng chương trình minh họa cơ chế gửi và nhận công việc thông qua RabbitMQ.

### 4.2. Các thành phần

- Messaging.Contracts: Khai báo dữ liệu dùng chung.
- MessageSender: Gửi công việc vào hàng đợi.
- TaskProcessor: Nhận và xử lý công việc.

### 4.3. Kết quả thực hiện

Chương trình gửi 5 công việc vào RabbitMQ. Worker nhận các thông điệp và thực hiện xử lý thành công.

### 4.4. Minh chứng cấu trúc dự án

![Cấu trúc TaskQueueDemo](![cau truc du án](image-7.png))

### 4.5. Minh chứng Worker xử lý công việc

![Worker xử lý 5 công việc](![work xu li cong viec](image-6.png))

## 5. Phần 2: AsyncQueueSubmissionSystem

### 5.1. Giới thiệu

Xây dựng hệ thống tiếp nhận bài nộp và xử lý chấm bài bất đồng bộ sử dụng RabbitMQ.

### 5.2. Các thành phần

**EduSubmit.Contracts**

- Khai báo các record dùng chung.
- Khai báo tên hàng đợi GradingQueue.

**Submission.Api**

- Tiếp nhận yêu cầu nộp bài.
- Kiểm tra dữ liệu đầu vào.
- Tạo mã bài nộp.
- Gửi thông điệp vào RabbitMQ.
- Trả về HTTP 202 Accepted.

**Grading.Worker**

- Nhận thông điệp từ RabbitMQ.
- Đọc nội dung bài nộp.
- Tính điểm.
- Gửi ACK khi xử lý thành công.

### 5.3. Luồng xử lý

1. Sinh viên gửi bài đến Submission API.
2. API kiểm tra thông tin bài nộp.
3. API tạo thông điệp GradingJobMessage.
4. API gửi thông điệp vào RabbitMQ.
5. API trả về HTTP 202 Accepted.
6. Grading Worker nhận thông điệp và chấm bài.
7. Worker xác nhận hoàn thành bằng ACK.

### 5.4. Minh chứng cấu trúc dự án

![Cấu trúc AsyncQueueSubmissionSystem](![cau truc du an](image-4.png))

### 5.5. Minh chứng Build thành công

![buid thanh cong](image-1.png)

### 5.6 Minh chứng API tiếp nhận bài nộp

![API 202 Accepted](![API tiep nhan bai nop](image-3.png))

### 5.7 Minh chứng Worker chấm bài

![Worker chấm bài](../MinhChung/07_Worker_ChamBai.png)

### 5.2.1. Minh chứng EduSubmit.Contracts

![EduSubmit.Contracts](![minh chung edusubmit](image-2.png))

### 5.2.2. Khai báo thông điệp dùng chung

![Messages.cs](![noi dung message.cs](image-8.png))

### 5.2.3. Minh chứng Submission API

![Submission API]![submission.png)

### 5.2.4. Minh chứng gửi thông điệp RabbitMQ

![RabbitMqPublisher]![alt text](image-12.png)

### 5.2.5. Minh chứng Grading Worker

![Grading Worker]![alt text](image-13.png)()

## 6. Cài đặt và chạy chương trình

### 6.1. Khởi động RabbitMQ

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

RabbitMQ Management:

- Địa chỉ: http://localhost:15672
- Username: guest
- Password: guest

### 6.2. Chạy Submission API

```powershell
dotnet run --project .\src\Submission.Api\Submission.Api.csproj --urls http://localhost:5000
```

### 6.3. Chạy Grading Worker

Mở cửa sổ PowerShell khác:

```powershell
dotnet run --project .\src\Grading.Worker\Grading.Worker.csproj
```

## 7. Bài tập bổ sung BT1: Priority

### 7.1. Yêu cầu

Bổ sung trường Priority vào yêu cầu nộp bài và thông điệp chấm bài.

### 7.2. Kết quả cài đặt

- Priority = 1: Ưu tiên thấp.
- Priority = 2: Ưu tiên trung bình.
- Priority = 3: Ưu tiên cao.
- API chỉ chấp nhận giá trị từ 1 đến 3.
- Giá trị không hợp lệ trả về HTTP 400 Bad Request.
- Worker hiển thị Priority khi nhận thông điệp.

**Lưu ý:** Phiên bản hiện tại chỉ truyền và hiển thị Priority, chưa thiết lập ưu tiên xử lý thực sự trong RabbitMQ. Muốn xử lý theo mức ưu tiên cần cấu hình queue với `x-max-priority` và đặt thuộc tính priority cho message.

### 7.3. Minh chứng kiểm tra Priority

![Kiểm tra Priority](../MinhChung/08_BT1_Priority.png)

## 8. Tìm hiểu trạng thái hàng đợi

- Ready: Số lượng thông điệp đang chờ được nhận.
- Unacked: Số lượng thông điệp đã được Worker nhận nhưng chưa xác nhận.
- ACK: Xác nhận thông điệp đã xử lý thành công.
- NACK: Xác nhận xử lý thất bại.

### 8.1. Minh chứng RabbitMQ Management

![RabbitMQ Management](![minh chung rabbit](image-5.png))

## 9. Tìm hiểu mở rộng

### 9.1. BT2 - Multiple Workers

Nhiều Worker có thể cùng nhận thông điệp từ một queue. RabbitMQ phân phối công việc giữa các Worker, không gửi bản sao của cùng một thông điệp cho tất cả Worker.

### 9.2. BT4 - Fanout Exchange

Fanout Exchange cho phép gửi một thông điệp đến nhiều queue được liên kết. Mỗi queue nhận một bản sao thông điệp.

## 10. Bảng xử lý lỗi

| STT | Tình huống               | Kết quả mong đợi | Cách xử lý               |
| --- | ------------------------ | ---------------- | ------------------------ |
| 1   | Thiếu answerText         | HTTP 400         | Bổ sung nội dung bài nộp |
| 2   | Thiếu studentId          | HTTP 400         | Bổ sung mã sinh viên     |
| 3   | Priority ngoài 1..3      | HTTP 400         | Chọn Priority hợp lệ     |
| 4   | RabbitMQ không hoạt động | HTTP 503         | Khởi động RabbitMQ       |
| 5   | JSON sai định dạng       | HTTP 400         | Kiểm tra cú pháp JSON    |

## 11. Danh sách kiểm tra API

Các trường hợp kiểm tra được lưu trong file `requests.http`:

1. GET kiểm tra API.
2. POST gửi bài hợp lệ.
3. POST gửi bài với Priority = 3.
4. GET truy vấn trạng thái bài nộp.
5. GET mã bài nộp không tồn tại.
6. POST thiếu answerText.
7. POST Priority không hợp lệ.
8. POST thiếu studentId.
9. POST JSON sai định dạng.

## 12. Minh chứng thực hiện

Các ảnh minh chứng được lưu trong thư mục `MinhChung`:

1. Cấu trúc dự án TaskQueueDemo.
2. Kết quả Worker xử lý công việc.
3. Giao diện RabbitMQ Management.
4. Cấu trúc AsyncQueueSubmissionSystem.
5. Kết quả Build thành công.
6. API trả về HTTP 202 Accepted.
7. Worker nhận và chấm bài.
8. Kết quả kiểm tra BT1 Priority.

## 13. Kết luận

Qua bài thực hành, đã xây dựng chương trình gửi và nhận công việc qua RabbitMQ, xây dựng API tiếp nhận bài nộp và Worker xử lý chấm bài bất đồng bộ. Đồng thời tìm hiểu cơ chế ACK, NACK, Ready, Unacked và bổ sung trường Priority cho thông điệp.

# BÀI 8 - DOCKER COMPOSE VÀ VẬN HÀNH HỆ THỐNG

**Sinh viên:** Hoàng Trung Kiên  
**MSSV:** dtc245200484  
**Lớp:** CNTT K23C

## 1. Nội dung bài làm

Bài 8 gồm hai phần:

- **OpsDemo:** Triển khai WebApi và BackendWorker, cấu hình Docker Compose, kiểm tra health, timeout, retry và Idempotency-Key.
- **EduSubmitCompose:** Đóng gói hệ thống EduSubmit bằng Docker Compose, gồm Submission.Api, Notification.Api, Grading.Worker và RabbitMQ.

## 2. Cấu trúc thư mục

```text
Bai8/
├── OpsDemo/
├── EduSubmitCompose/
│   ├── docker/
│   ├── src/
│   ├── compose.yaml
│   ├── .env
│   └── .dockerignore
├── anh/
└── README.md
3. Phần 1 - OpsDemo

3.1. Công nghệ sử dụng

.NET 10

Docker

Docker Compose

HTTP API

3.2. Nội dung thực hiện

Xây dựng WebApi và BackendWorker.

Cấu hình địa chỉ kết nối giữa các service.

Bổ sung health check để kiểm tra trạng thái hoạt động.

Tạo Dockerfile để đóng gói ứng dụng.

Cấu hình Docker Compose và biến môi trường.

Kiểm tra timeout và retry khi backend xử lý chậm.

Xây dựng API POST /api/jobs để gửi công việc.

Kiểm tra Idempotency-Key nhằm hạn chế xử lý trùng yêu cầu.

Thực hành dừng, khởi động và theo dõi container.

3.3. Chạy chương trình

Mở PowerShell tại thư mục OpsDemo:

docker compose up -d --build
docker compose ps

Theo dõi log:

docker compose logs -f

Dừng hệ thống:

docker compose down

4. Phần 2 - EduSubmitCompose

4.1. Công nghệ sử dụng

.NET 10

Docker và Docker Compose

RabbitMQ

SignalR

4.2. Các service trong hệ thống

Service

Chức năng

Submission.Api

Tiếp nhận bài nộp của sinh viên

Notification.Api

Cung cấp thông tin và thông báo

Grading.Worker

Nhận và xử lý yêu cầu chấm bài

RabbitMQ

Trung gian truyền và lưu trữ message

Submission.RealtimeClient

Theo dõi kết quả chấm bài qua SignalR

4.3. Cấu hình cổng

Thành phần

Cổng máy host

Submission.Api

5200

Notification.Api

5300

RabbitMQ

5673

RabbitMQ Management

15673

RabbitMQ Management được truy cập tại:

http://localhost:15673

Tài khoản sử dụng trong môi trường thực hành:

Username: guest

Password: guest

4.4. Khởi động hệ thống

Mở PowerShell tại thư mục EduSubmitCompose:

docker compose up -d --build
docker compose ps

Theo dõi log của Grading.Worker:

docker compose logs -f grading-worker

Chạy Realtime Client:

docker compose run --rm --no-deps realtime-client

Dừng hệ thống:

docker compose down

5. Kiểm thử và kết quả

5.1. Kiểm tra Docker Compose

Build các image của hệ thống.

Khởi động các container bằng Docker Compose.

Kiểm tra trạng thái hoạt động và health check.

Kiểm tra kết nối giữa các service.

5.2. Kiểm tra RabbitMQ

Kiểm tra RabbitMQ Management.

Kiểm tra queue edusubmit.grading.jobs.

Dừng Grading.Worker và gửi các bài nộp để tạo message đang chờ.

Khởi động lại worker để xử lý các message trong queue.

Theo dõi log xử lý và sự kiện SubmissionGraded.

5.3. Kiểm tra SignalR

Khởi chạy Submission.RealtimeClient.

Gửi bài nộp lên Submission.Api.

Theo dõi quá trình xử lý chấm bài.

Kiểm tra thông báo kết quả chấm điểm được gửi về client.

5.4. Kiểm tra khi RabbitMQ gặp sự cố

Dừng RabbitMQ và gửi yêu cầu nộp bài để kiểm tra lỗi.

Khởi động lại RabbitMQ.

Gửi yêu cầu mới và kiểm tra hệ thống xử lý lại bình thường.

Kiểm tra trường hợp cấu hình sai hostname RabbitMQ thành localhost.

Quan sát lỗi BrokerUnreachableException và Connection refused.

Khôi phục hostname đúng là rabbitmq và kiểm tra worker hoạt động trở lại.

6. Ảnh minh chứng

Các ảnh chụp màn hình quá trình thực hiện và kiểm thử được lưu trong thư mục anh.

Ảnh minh chứng bao gồm các nội dung:

Quá trình xây dựng và vận hành OpsDemo.

Trạng thái các container trong Docker Compose.

Kết nối RabbitMQ và kết quả xử lý bài nộp.

Kiểm tra queue khi worker dừng và khi worker hoạt động trở lại.

Kiểm tra thông báo kết quả qua SignalR.

Kiểm tra lỗi kết nối RabbitMQ và khôi phục hệ thống.

7. Kết luận

Qua bài thực hành, em đã hiểu rõ hơn cách đóng gói ứng dụng .NET bằng Docker và triển khai nhiều service bằng Docker Compose. Em đã thực hành cấu hình môi trường, kiểm tra health check, xử lý timeout và retry, sử dụng Idempotency-Key, truyền message qua RabbitMQ và nhận thông báo bằng SignalR.

Bên cạnh đó, em đã kiểm tra một số tình huống lỗi khi service gặp sự cố, từ đó hiểu rõ hơn cách theo dõi log, xác định nguyên nhân và khôi phục hệ thống hoạt động bình thường.

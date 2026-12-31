\# BÀI 8 - DOCKER COMPOSE VÀ VẬN HÀNH HỆ THỐNG



\*\*Sinh viên:\*\* Hoàng Trung Kiên  

\*\*MSSV:\*\* dtc245200484  

\*\*Lớp:\*\* CNTT K23C



\## 1. Giới thiệu



Bài thực hành gồm hai phần chính: OpsDemo và EduSubmitCompose. Nội dung tập trung vào việc đóng gói ứng dụng .NET bằng Docker, triển khai nhiều service bằng Docker Compose và kiểm tra hoạt động của hệ thống trong các tình huống khác nhau.



\## 2. Cấu trúc thư mục



```text

Bai8/

├── OpsDemo/

│   ├── src/

│   └── requests.http

├── EduSubmitCompose/

│   ├── docker/

│   ├── src/

│   ├── compose.yaml

│   ├── .env

│   └── .dockerignore

├── anh/

└── README.md

```



\## 3. Phần 1 - OpsDemo



\### 3.1. Công nghệ sử dụng



\- .NET 10

\- Docker

\- Docker Compose

\- HTTP API



\### 3.2. Nội dung thực hiện



\- Xây dựng WebApi và BackendWorker.

\- Cấu hình kết nối giữa các service.

\- Bổ sung health check.

\- Tạo Dockerfile để đóng gói ứng dụng.

\- Cấu hình Docker Compose và biến môi trường.

\- Kiểm tra timeout và retry.

\- Xây dựng API POST `/api/jobs`.

\- Kiểm tra Idempotency-Key để hạn chế xử lý trùng yêu cầu.

\- Thực hành dừng, khởi động và theo dõi container.



\### 3.3. Lệnh chạy



```powershell

docker compose up -d --build

docker compose ps

```



Theo dõi log:



```powershell

docker compose logs -f

```



Dừng hệ thống:



```powershell

docker compose down

```



\## 4. Phần 2 - EduSubmitCompose



\### 4.1. Công nghệ sử dụng



\- .NET 10

\- Docker và Docker Compose

\- RabbitMQ

\- SignalR



\### 4.2. Các service



| Service | Chức năng |

|---|---|

| Submission.Api | Tiếp nhận bài nộp |

| Notification.Api | Cung cấp thông báo |

| Grading.Worker | Xử lý chấm bài |

| RabbitMQ | Trung gian truyền message |

| Submission.RealtimeClient | Nhận kết quả qua SignalR |



\### 4.3. Cổng kết nối



| Thành phần | Cổng máy host |

|---|---:|

| Submission.Api | 5200 |

| Notification.Api | 5300 |

| RabbitMQ | 5673 |

| RabbitMQ Management | 15673 |



Địa chỉ RabbitMQ Management:



`http://localhost:15673`



Tài khoản thực hành:



\- Username: `guest`

\- Password: `guest`



\### 4.4. Khởi động hệ thống



```powershell

docker compose up -d --build

docker compose ps

```



Theo dõi Grading.Worker:



```powershell

docker compose logs -f grading-worker

```



Chạy Realtime Client:



```powershell

docker compose run --rm --no-deps realtime-client

```



Dừng hệ thống:



```powershell

docker compose down

```



\## 5. Kiểm thử hệ thống



Các nội dung đã thực hiện:



\- Build image và khởi động các container.

\- Kiểm tra trạng thái hoạt động và health check.

\- Kiểm tra kết nối giữa các service.

\- Gửi yêu cầu nộp bài và theo dõi kết quả xử lý.

\- Dừng Grading.Worker để kiểm tra message đang chờ trong RabbitMQ.

\- Khởi động lại worker và kiểm tra quá trình xử lý message.

\- Kiểm tra sự kiện SubmissionGraded.

\- Kiểm tra thông báo kết quả chấm bài qua SignalR.

\- Dừng RabbitMQ để kiểm tra tình huống mất kết nối.

\- Khởi động lại RabbitMQ và kiểm tra hệ thống hoạt động bình thường.

\- Cố tình cấu hình sai hostname RabbitMQ thành `localhost` để quan sát lỗi kết nối.

\- Khôi phục hostname đúng là `rabbitmq` và kiểm tra worker hoạt động trở lại.



\## 6. Ảnh minh chứng



Các ảnh chụp màn hình quá trình thực hiện được lưu trong thư mục `anh`, bao gồm:



\- Ảnh minh chứng Docker Compose và trạng thái container.

\- Ảnh kiểm tra RabbitMQ và queue.

\- Ảnh kết quả gửi yêu cầu và xử lý bài nộp.

\- Ảnh kiểm tra thông báo SignalR.

\- Ảnh kiểm thử khi RabbitMQ gặp sự cố và khôi phục hệ thống.



\## 7. Kết luận



Qua bài thực hành, em đã làm quen với việc đóng gói ứng dụng .NET bằng Docker và triển khai nhiều service bằng Docker Compose. Em đã thực hành cấu hình môi trường, health check, timeout, retry, Idempotency-Key, truyền message qua RabbitMQ và nhận thông báo bằng SignalR.



Ngoài ra, em đã kiểm tra các tình huống service gặp sự cố, theo dõi log để xác định nguyên nhân và khôi phục hệ thống hoạt động bình thường.


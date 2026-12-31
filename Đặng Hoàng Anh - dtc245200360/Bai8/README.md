# BÀI 8 – GIAO TIẾP DỊCH VỤ, RETRY, IDEMPOTENCY VÀ XỬ LÝ BẤT ĐỒNG BỘ

**Họ và tên:** Đặng Hoàng Anh  
**MSSV:** dtc245200360  
**Nền tảng:** .NET 10, ASP.NET Core, Docker Compose, RabbitMQ, SignalR

> Ghi chú: Phần **Dự đoán** được viết trước theo yêu cầu bài thực hành. Những dự đoán này là nhận định ban đầu, không phải kết quả đo được. Phần **Kết quả quan sát** chỉ mô tả những gì có thể đối chiếu từ mã nguồn, request mẫu và ảnh minh chứng hiện có trong thư mục `anh/`.

---

## 1. Mục tiêu thực hành

Bài thực hành gồm hai mô hình:

1. **OpsDemo:** mô phỏng giao tiếp HTTP giữa `WebApi` và `BackendWorker`, kiểm tra Health Check, cơ chế retry/backoff, lỗi mạng giả lập và khóa idempotency.
2. **EduSubmitCompose:** mô phỏng hệ thống nộp bài theo hướng event-driven. `Submission.Api` đưa công việc vào RabbitMQ; `Grading.Worker` xử lý và phát sự kiện; `Notification.Api` nhận sự kiện rồi gửi thông báo realtime qua SignalR.

---

## 2. Công nghệ và cấu trúc dự án

- .NET 10 / ASP.NET Core Minimal API.
- `Microsoft.Extensions.Http.Resilience` và Polly để cấu hình timeout, retry và exponential backoff.
- Docker và Docker Compose để đóng gói, khởi chạy nhiều service.
- RabbitMQ làm message broker.
- SignalR để đẩy thông báo kết quả tới client realtime.

### Cấu trúc thư mục chính

```text
Bai8/
├── README.md
├── anh/
│   ├── b1/                 # Minh chứng chạy thử OpsDemo
│   ├── b2/                 # Minh chứng request và Docker build
│   ├── b3/                 # Minh chứng log retry
│   ├── b4.png              # Trạng thái container EduSubmitCompose
│   ├── b5.png              # RabbitMQ Management
│   └── b6.png              # Kết quả gửi submission (HTTP 202)
├── OpsDemo/
│   ├── compose.yaml
│   ├── requests.http
│   └── src/
│       ├── WebApi/
│       ├── BackendWorker/
│       └── Shared/
└── EduSubmitCompose/
    ├── compose.yaml
    ├── requests.http
    ├── docker/
    └── src/
        ├── EduSubmit.Contracts/
        ├── Submission.Api/
        ├── Grading.Worker/
        ├── Notification.Api/
        └── Submission.RealtimeClient/
```

---

## 3. PT1 – Kiểm tra Idempotency khi gửi yêu cầu

### 3.1. PT1a – Gửi POST không có `Idempotency-Key`

**Dự đoán (ghi trước khi chạy):**

Khi Backend đã tiếp nhận và tạo task nhưng phản hồi bị giả lập mất (`lose-reply`), WebApi có thể không biết task đã được tạo. Nếu cơ chế retry gửi lại yêu cầu mà không có khóa định danh, Backend sẽ xem mỗi lần gửi là một task mới. Vì vậy có khả năng xuất hiện task trùng lặp dù phía client chỉ gửi một yêu cầu ban đầu.

**Kết quả và đối chiếu mã nguồn:**

- Endpoint `POST /api/jobs` chuyển yêu cầu thành `POST /api/tasks` ở Backend.
- Khi không có header `Idempotency-Key`, `TaskStore` không có khóa để nhận diện yêu cầu cũ.
- Với chế độ `lose-reply`, Backend thêm task vào bộ nhớ trước, sau đó trả HTTP 500 để mô phỏng tình huống xử lý thành công nhưng mất phản hồi.
- Nếu yêu cầu được gửi lại, Backend có thể thêm một task mới. Đây chính là rủi ro xử lý trùng khi thiếu idempotency key.

**Giải thích:**

HTTP request có thể thất bại ở phía người gọi dù thao tác phía nhận đã được thực hiện. Chỉ dựa vào mã lỗi/timeout để quyết định gửi lại là chưa đủ an toàn. Không có khóa idempotency, Backend không thể phân biệt lần gửi lại với một yêu cầu mới.

### 3.2. PT1b – Gửi POST có `Idempotency-Key`

**Dự đoán (ghi trước khi chạy):**

Khi gửi cùng một yêu cầu với cùng `Idempotency-Key`, Backend sẽ nhận ra yêu cầu đã xử lý trước đó và trả lại kết quả cũ. Số task được tạo sẽ không tăng thêm do lần gửi lại.

**Kết quả và đối chiếu mã nguồn:**

- Request mẫu sử dụng khóa `dtc245200360-bai-01`.
- `TaskStore` lưu kết quả theo khóa trong `_byKey`.
- Nếu khóa đã tồn tại, hàm `Add()` trả về kết quả cũ với `Replay = true`, thay vì thêm task mới.
- Như vậy, các lần gửi lại có cùng khóa được xử lý theo hướng idempotent; Backend tránh tạo thêm task trùng.

**Giải thích:**

`Idempotency-Key` giúp định danh một thao tác logic. Khi phản hồi đầu tiên bị mất, client có thể gửi lại cùng khóa để lấy lại kết quả mà không lặp lại tác động tạo task. Khóa cần được giữ nguyên cho các lần retry của cùng một yêu cầu; yêu cầu mới phải dùng khóa khác.

**So sánh PT1a và PT1b:**

| Trường hợp | Có khóa idempotency | Hành vi khi gửi lại |
|---|---|---|
| PT1a | Không | Có nguy cơ tạo task trùng |
| PT1b | Có | Trả lại kết quả đã lưu, không tạo task mới |

---

## 4. PT2 – Kiểm tra Retry, Timeout và Health Check trong OpsDemo

### 4.1. Health Check

OpsDemo cung cấp hai endpoint:

- `GET /health`: kiểm tra WebApi còn hoạt động.
- `GET /health/ready`: kiểm tra WebApi có thể kết nối tới Backend hay không.

**Dự đoán:** `/health` vẫn có thể trả HTTP 200 khi Backend không hoạt động, vì endpoint này chỉ kiểm tra WebApi. Ngược lại, `/health/ready` sẽ báo Unhealthy nếu Backend không phản hồi.

**Kết quả và giải thích:** Mã nguồn đăng ký `BackendReachableCheck` với tag `ready`; endpoint `/health/ready` chỉ chạy các health check có tag này. Vì vậy hai endpoint có mục đích khác nhau: liveness kiểm tra tiến trình API, readiness kiểm tra khả năng phục vụ phụ thuộc Backend.

### 4.2. Retry khi Backend trả lỗi 503

**Dự đoán (ghi trước khi chạy):**

Khi Backend được cấu hình trả lỗi 503 trong hai lần gọi đầu, WebApi sẽ tự động thử lại. Nếu lần thử tiếp theo thành công trong giới hạn retry và timeout, client cuối cùng nhận HTTP 200.

**Kết quả quan sát trong log minh chứng:**

Log cho thấy WebApi đã ghi nhận các lần thử lại do HTTP 503, sau đó có request `/api/status` thành công. Điều này phù hợp với cấu hình retry trong mã nguồn.

**Giải thích:**

HttpClient `Backend` sử dụng `AddStandardResilienceHandler` với:
- Timeout cho mỗi lần thử: 2 giây.
- Tổng thời gian request: 15 giây.
- Tối đa 3 lần retry.
- Exponential backoff, độ trễ cơ sở 1 giây và có jitter.

Retry giúp hệ thống phục hồi trước lỗi tạm thời. Tuy nhiên, retry không bảo đảm mọi request đều thành công; khi lỗi kéo dài hoặc vượt giới hạn thời gian, API vẫn có thể trả lỗi.

### 4.3. Backend phản hồi chậm

**Dự đoán:**

Nếu Backend phản hồi chậm nhưng vẫn nằm trong giới hạn timeout, WebApi sẽ chờ và nhận được kết quả. Nếu vượt timeout, request có thể bị hủy và được retry theo chính sách.

**Kết quả và giải thích:**

`requests.http` cấu hình một lần phản hồi chậm 3.000 ms. Cấu hình timeout mỗi lần thử là 2 giây nên tình huống này có thể kích hoạt retry/timeout tùy thời điểm và kết quả thực tế. Không nên kết luận rằng mọi lần chậm 3 giây đều chắc chắn trả 200; hành vi phụ thuộc vào timeout và số lần thử còn lại.

### 4.4. Khi lỗi kéo dài vượt giới hạn retry

**Dự đoán:**

Nếu Backend liên tục trả 503 vượt số lần thử được cho phép, WebApi sẽ không thể lấy dữ liệu và trả HTTP 503 cho client.

**Kết quả và giải thích:**

Mã nguồn bắt các ngoại lệ liên quan đến HTTP, timeout và Polly timeout rồi trả `503 Service Unavailable` với thông tin Backend không phản hồi. Đây là cơ chế giới hạn retry để tránh chờ vô hạn.

### Minh chứng PT2

![Request kiểm tra Health Check, retry và cấu hình lỗi giả lập](anh/b1/Ảnh%20chụp%20màn%20hình%202026-12-31%20161236.png)

![Chạy BackendWorker và WebApi](anh/b1/Ảnh%20chụp%20màn%20hình%202026-12-31%20161246.png)

![Log WebApi khi gọi API và xử lý retry](anh/b1/Ảnh%20chụp%20màn%20hình%202026-12-31%20161253.png)

![Kết quả trả về từ endpoint api/status](anh/b1/Ảnh%20chụp%20màn%20hình%202026-12-31%20161303.png)

![Request HTTP và phản hồi kiểm tra trong OpsDemo](anh/b2/Ảnh%20chụp%20màn%20hình%202026-12-31%20162212.png)

![Log thể hiện các lần retry và kết quả api/status](anh/b3/Ảnh%20chụp%20màn%20hình%202026-12-31%20162347.png)

---

## 5. PT3 – Xây dựng hệ thống nộp bài xử lý bất đồng bộ với RabbitMQ

### 5.1. Kiến trúc và luồng xử lý

Hệ thống `EduSubmitCompose` gồm các thành phần:

1. **Submission.Api:** nhận yêu cầu nộp bài, tạo submission ở trạng thái `Processing`, sau đó publish `GradingJobMessage` vào queue `edusubmit.grading.jobs`.
2. **RabbitMQ:** lưu và chuyển message tới worker.
3. **Grading.Worker:** consume job, chấm điểm, tạo `SubmissionGradedEvent` rồi publish lên topic exchange `edusubmit.submission.events` với routing key `submission.graded`.
4. **Notification.Api:** subscribe exchange thông qua queue `edusubmit.notifications.submission-graded`, lưu thông báo và phát sự kiện `SubmissionGraded` qua SignalR.
5. **Submission.RealtimeClient:** kết nối SignalR, gửi yêu cầu nộp bài, đăng ký theo dõi submission và chờ thông báo kết quả.

Luồng tổng quát:

```text
Client
  |
  | POST /api/submissions
  v
Submission.Api
  |
  | publish GradingJobMessage
  v
RabbitMQ - edusubmit.grading.jobs
  |
  v
Grading.Worker
  |
  | publish SubmissionGradedEvent
  v
RabbitMQ - edusubmit.submission.events
  |
  v
Notification.Api
  |
  | SignalR: SubmissionGraded
  v
Realtime Client
```

### 5.2. Dự đoán và kết quả kiểm tra

**Dự đoán (ghi trước khi chạy):**

- Khi các container khởi động bình thường, hai API sẽ trả HTTP 200 tại `/health`.
- Khi gửi bài, Submission.Api sẽ trả HTTP 202 Accepted ngay, không chờ worker chấm xong.
- Sau khi worker xử lý message, Notification.Api sẽ lưu kết quả và có thể trả thông tin thông báo cho submission tương ứng.
- Nếu RabbitMQ tắt, Submission.Api không thể publish message; yêu cầu nộp bài sẽ thất bại thay vì được xử lý hoàn tất.

**Kết quả quan sát được từ minh chứng:**

- Docker Compose đã khởi chạy các container RabbitMQ, Submission.Api, Notification.Api và Grading.Worker.
- Request nộp bài trả về `HTTP/1.1 202 Accepted`.
- Response có `status: "Processing"` và `statusUrl` trỏ tới `/api/submissions/36003`.
- Ảnh RabbitMQ Management cho thấy RabbitMQ đang hoạt động và giao diện quản lý truy cập được.

**Giải thích:**

HTTP 202 cho biết yêu cầu đã được tiếp nhận để xử lý, không đồng nghĩa công việc chấm điểm đã hoàn tất. Việc chấm điểm diễn ra ở worker độc lập thông qua message queue. Khi có kết quả, Notification.Api nhận event và gửi thông báo realtime bằng SignalR.

> Lưu ý: Ảnh hiện có xác nhận container đang chạy và phản hồi 202 lúc gửi bài. Không có ảnh response của endpoint notification hoặc log SignalR trong gói minh chứng, vì vậy không khẳng định các bước đó đã được chụp lại thành công.

### 5.3. Trường hợp RabbitMQ bị tắt

**Dự đoán (ghi trước khi chạy):**

Khi RabbitMQ dừng, Submission.Api không thể mở kết nối hoặc publish message. Request nộp bài có thể trả lỗi server. Sau khi RabbitMQ hoạt động trở lại, cần gửi lại request hoặc triển khai cơ chế lưu bền/transactional outbox nếu muốn bảo đảm không mất yêu cầu.

**Giải thích:**

Message broker là thành phần trung gian quan trọng của kiến trúc. Nếu broker không sẵn sàng, producer không thể chuyển job cho worker. Hệ thống cần xử lý lỗi kết nối, retry phù hợp và cân nhắc cơ chế lưu trữ bền vững để tăng độ tin cậy.

### Minh chứng PT3

![Docker Compose khởi chạy các container của EduSubmitCompose](anh/b4.png)

![RabbitMQ Management – trạng thái broker và các thành phần](anh/b5.png)

![Submission.Api trả về HTTP 202 Accepted và submissionId 36003](anh/b6.png)

---

## 6. PT4 – Quan sát và quản lý hệ thống bằng Docker Compose và RabbitMQ Management

**Dự đoán (ghi trước khi kiểm tra):**

Khi Docker Compose khởi chạy thành công, các service sẽ được tạo thành những container riêng. RabbitMQ Management có thể dùng để quan sát connection, channel, exchange, queue, consumer và số lượng message đang chờ.

**Kết quả quan sát:**

- Docker Desktop hiển thị các container thuộc project `edusubmit-dtc245200360` đang chạy; RabbitMQ có health check.
- RabbitMQ Management truy cập được tại cổng `15672`.
- Giao diện Overview cung cấp các chỉ số tổng quan như Connections, Channels, Exchanges, Queues và Consumers.

**Giải thích:**

Docker Compose giúp mô tả và khởi chạy toàn bộ các thành phần của hệ thống bằng cấu hình tập trung. RabbitMQ Management hỗ trợ theo dõi broker và luồng message, thuận tiện cho việc kiểm tra queue, consumer và tình trạng xử lý.

---

## 7. Hướng dẫn chạy chương trình

### 7.1. Yêu cầu môi trường

- .NET SDK 10.
- Docker Desktop đang chạy.
- Docker Compose v2.
- Visual Studio Code hoặc IDE có hỗ trợ file `.http` (không bắt buộc).

### 7.2. Chạy OpsDemo

Mở PowerShell tại thư mục `OpsDemo`:

```powershell
cd OpsDemo
docker compose up -d --build
docker compose ps
```

Các địa chỉ kiểm tra:

| Thành phần | Địa chỉ |
|---|---|
| WebApi | `http://localhost:5000` |
| BackendWorker | `http://localhost:5100` |
| Health | `http://localhost:5000/health` |
| Readiness | `http://localhost:5000/health/ready` |
| RabbitMQ | Không dùng trong OpsDemo |

Có thể mở `OpsDemo/requests.http` và chạy lần lượt các request theo thứ tự đã ghi trong file.

Dừng hệ thống:

```powershell
docker compose down
```

### 7.3. Chạy EduSubmitCompose

Mở PowerShell tại thư mục `EduSubmitCompose`:

```powershell
cd EduSubmitCompose
docker compose up -d --build
docker compose ps
```

Các địa chỉ:

| Thành phần | Địa chỉ |
|---|---|
| Submission.Api | `http://localhost:5200` |
| Notification.Api | `http://localhost:5300` |
| RabbitMQ Management | `http://localhost:15672` |

Thông tin đăng nhập RabbitMQ Management được cấu hình trong file `.env`/compose của môi trường chạy. Không đưa mật khẩu thực tế vào README hoặc kho Git công khai.

Chạy client realtime theo profile `client`:

```powershell
docker compose --profile client run --rm realtime-client
```

Mở `EduSubmitCompose/requests.http` để chạy các request kiểm tra API.

Dừng hệ thống:

```powershell
docker compose down
```

---

## 8. Kết luận

Qua bài thực hành, em tìm hiểu và kiểm tra được:

- Vai trò của Health Check và Readiness Check trong việc đánh giá tình trạng service.
- Cơ chế retry, timeout và exponential backoff khi giao tiếp HTTP gặp lỗi tạm thời.
- Rủi ro tạo dữ liệu trùng khi gửi lại request mà không có idempotency key.
- Cách dùng RabbitMQ để tách producer và worker, giúp xử lý công việc bất đồng bộ.
- Cách phát sự kiện kết quả và gửi thông báo realtime bằng SignalR.
- Cách dùng Docker Compose để khởi chạy và quản lý nhiều service cùng lúc.

**Kết luận chung:** Retry giúp tăng khả năng phục hồi trước lỗi tạm thời, nhưng cần kết hợp idempotency để hạn chế tác động lặp. Với tác vụ xử lý nền, message queue giúp tách rời các thành phần và hỗ trợ hệ thống mở rộng linh hoạt hơn.

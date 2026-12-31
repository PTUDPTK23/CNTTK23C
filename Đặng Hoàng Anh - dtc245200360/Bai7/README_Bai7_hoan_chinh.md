# Bài 7 – Hệ thống xử lý sự kiện và thông báo bất đồng bộ

**Học phần:** Phát triển ứng dụng phân tán  
**Sinh viên:** Đặng Hoàng Anh
**MSSV:** `dtc245200360`

## 1. Mục tiêu

Bài thực hành minh họa hai cách giao tiếp bất đồng bộ sử dụng RabbitMQ:

- **Publish/Subscribe (Pub/Sub):** Publisher phát sự kiện lên Topic Exchange; Subscriber nhận sự kiện thông qua queue được bind bằng routing key.
- **Message Queue và dịch vụ nền:** Submission API tiếp nhận bài nộp, đưa công việc vào queue; Grading Worker xử lý độc lập; Notification API nhận sự kiện kết quả và gửi thông báo thời gian thực qua SignalR.

Các ví dụ tập trung vào định tuyến sự kiện, xử lý thông điệp trùng lặp, khả năng tiếp tục nhận việc khi một dịch vụ tạm dừng và sự khác nhau giữa queue công việc với event exchange.

## 2. Công nghệ sử dụng

- .NET SDK / C# – các project trong gói đang đặt `TargetFramework` là `net11.0`.
- RabbitMQ.Client `7.2.2`.
- RabbitMQ Management – theo dõi exchange, queue, message và trạng thái broker.
- ASP.NET Core Minimal API.
- ASP.NET Core SignalR – đẩy thông báo kết quả tới client.
- Docker Desktop – khởi chạy RabbitMQ trong môi trường thực hành.

> Cần cài .NET SDK tương thích với `net11.0`, Docker Desktop và bảo đảm RabbitMQ đang chạy trước khi khởi động các chương trình.

## 3. Cấu trúc thư mục

```text
Bai7/
├── README.md
├── setup.ps1
├── requests.http
├── anh/                              # Thư mục ảnh phụ trợ (hiện chỉ có .keep)
├── minh chung/                       # Ảnh chụp quá trình chạy và kết quả
├── src_pub/                          # Mã nguồn mẫu Pub/Sub dùng bởi setup.ps1
├── src_edu/                          # Mã nguồn mẫu hệ thống nộp bài dùng bởi setup.ps1
├── PubSubDemo/
│   ├── PubSubDemo.slnx
│   └── src/
│       ├── EventContracts/
│       ├── EventPublisher/
│       └── EventSubscriber/
└── EventDrivenNotificationSystem/
    ├── EventDrivenNotificationSystem.slnx
    ├── requests.http
    └── src/
        ├── EduSubmit.Contracts/
        ├── Submission.Api/
        ├── Grading.Worker/
        ├── Notification.Api/
        └── Submission.RealtimeClient/
```

### Vai trò các project

| Project | Chức năng |
|---|---|
| `EventContracts` | Khai báo tên exchange, routing key và cấu trúc sự kiện dùng chung. |
| `EventPublisher` | Phát các sự kiện mẫu lên Topic Exchange `demo.events`. |
| `EventSubscriber` | Tạo queue, bind theo pattern và nhận sự kiện phù hợp. |
| `EduSubmit.Contracts` | Chứa DTO, message contract và thông tin sinh viên dùng chung. |
| `Submission.Api` | Nhận yêu cầu nộp bài, tạo mã submission và gửi grading job vào queue. |
| `Grading.Worker` | Nhận job, chấm điểm mô phỏng và phát event `submission.graded`. |
| `Notification.Api` | Nhận event kết quả, lưu thông báo và phát SignalR tới nhóm client theo submission. |
| `Submission.RealtimeClient` | Kết nối SignalR, nộp bài và chờ sự kiện `SubmissionGraded`. |

## 4. Kiến trúc và luồng xử lý

### 4.1. Ví dụ Pub/Sub

```text
EventPublisher
     |
     | publish event + routing key
     v
Topic Exchange: demo.events
     |
     +---- binding order.* ----> Queue của Subscriber order.*
     |
     +---- binding order.# ----> Queue của Subscriber order.#
```

- `order.*` khớp với đúng một thành phần sau `order.`; ví dụ `order.created`.
- `order.#` khớp với không hoặc nhiều thành phần sau `order.`; do đó cũng có thể nhận `order.created.v2`.
- Publisher chỉ phát sự kiện, không cần biết Subscriber nào đang nhận.

### 4.2. Hệ thống nộp bài và thông báo

```text
Client
  |
  | POST /api/submissions
  v
Submission.Api
  |
  | publish grading job
  v
RabbitMQ queue: edusubmit.grading.jobs
  |
  v
Grading.Worker
  |
  | publish event: submission.graded
  v
Topic Exchange: edusubmit.submission.events
  |
  | binding: submission.graded
  v
Queue: edusubmit.notifications.submission-graded
  |
  v
Notification.Api
  |
  | SignalR: SubmissionGraded
  v
Client đang theo dõi submission tương ứng
```

Submission API trả về `202 Accepted` với trạng thái ban đầu `Processing`, thay vì chờ Worker chấm xong. Worker xử lý nền rồi phát event. Notification API nhận event, lưu kết quả trong bộ nhớ và gửi thông báo tới SignalR group `submission:{submissionId}`.

**Lưu ý:** trạng thái submission và thông báo trong phiên bản hiện tại được lưu bằng `ConcurrentDictionary` trong bộ nhớ tiến trình; chưa phải cơ sở dữ liệu lâu dài.

## 5. Cách cài đặt và chạy

### 5.1. Khởi động RabbitMQ

Khởi động RabbitMQ bằng Docker Desktop hoặc môi trường RabbitMQ đã cài đặt. Mở RabbitMQ Management tại:

- `http://localhost:15672`
- Đăng nhập bằng tài khoản đã cấu hình trong môi trường RabbitMQ của máy.

Ảnh `minh chung/docker sever starup.png` và `minh chung/Server startup complete b1.png` là ảnh minh chứng khởi động Docker/RabbitMQ và giao diện quản lý.

### 5.2. Kiểm tra và build solution

Mở PowerShell tại thư mục `Bai7`:

```powershell
dotnet --info

dotnet build .\PubSubDemo\PubSubDemo.slnx
dotnet build .\EventDrivenNotificationSystem\EventDrivenNotificationSystem.slnx
```

Nếu build thất bại, kiểm tra SDK .NET tương thích với `net11.0`, kết nối mạng khi restore NuGet và thông báo lỗi cụ thể trong terminal.

### 5.3. Chạy ví dụ Pub/Sub

Mở các cửa sổ PowerShell riêng, chuyển vào thư mục:

```powershell
cd .\PubSubDemo
```

Chạy Subscriber thứ nhất:

```powershell
dotnet run --project .\src\EventSubscriber -- "order.*"
```

Chạy Subscriber thứ hai ở cửa sổ khác:

```powershell
dotnet run --project .\src\EventSubscriber -- "order.#"
```

Phát các routing key mẫu:

```powershell
dotnet run --project .\src\EventPublisher -- all
```

Thử routing key nhiều cấp:

```powershell
dotnet run --project .\src\EventPublisher -- order.created.v2
```

Thử phát hai thông điệp cùng EventId:

```powershell
dotnet run --project .\src\EventPublisher -- dup
```

Có thể dừng từng Subscriber bằng `Ctrl+C`. Các tham số `all`, `dup`, `v2` được xử lý trong `EventPublisher/Program.cs`.

### 5.4. Chạy hệ thống EventDrivenNotificationSystem

Mở PowerShell tại thư mục solution:

```powershell
cd .\EventDrivenNotificationSystem
```

Khởi chạy lần lượt trong các cửa sổ riêng:

**Cửa sổ 1 – Submission API**
```powershell
dotnet run --project .\src\Submission.Api
```
Mặc định lắng nghe `http://localhost:5200`.

**Cửa sổ 2 – Notification API**
```powershell
dotnet run --project .\src\Notification.Api
```
Mặc định lắng nghe `http://localhost:5300`.

**Cửa sổ 3 – Grading Worker**
```powershell
dotnet run --project .\src\Grading.Worker
```

**Cửa sổ 4 – Gửi bài và nhận SignalR**
```powershell
dotnet run --project .\src\Submission.RealtimeClient
```

Có thể gửi request HTTP trong file `EventDrivenNotificationSystem/requests.http` bằng REST Client của VS Code. Kiểm tra MSSV và mã submission trong request trước khi chạy; mã submission khởi tạo dựa trên bốn chữ số cuối MSSV.

### 5.5. Các endpoint chính

| Phương thức | Endpoint | Ý nghĩa |
|---|---|---|
| GET | `http://localhost:5200/` | Kiểm tra Submission API. |
| POST | `http://localhost:5200/api/submissions` | Gửi bài nộp; phản hồi dự kiến `202 Accepted`. |
| GET | `http://localhost:5200/api/submissions/{id}` | Tra cứu trạng thái submission. |
| GET | `http://localhost:5300/` | Kiểm tra Notification API. |
| GET | `http://localhost:5300/api/submissions/{id}/notifications` | Lấy thông báo kết quả đã nhận. |
| SignalR Hub | `http://localhost:5300/hubs/submissions` | Kết nối nhận thông báo thời gian thực. |

Trong `requests.http` đã có các tình huống kiểm tra response thành công, trạng thái `Processing`/`Graded`, mã không tồn tại, JSON sai định dạng và SignalR negotiate.

## 6. Các yêu cầu thực nghiệm và nhận xét

### PT1 – So sánh `order.*` và `order.#` với `order.created.v2`

**Thiết lập:** chạy hai Subscriber với binding pattern `order.*` và `order.#`, sau đó Publisher phát routing key `order.created.v2`.

**Kết quả thể hiện trong ảnh:** Subscriber `order.#` nhận sự kiện `order.created.v2`; Subscriber `order.*` không hiển thị sự kiện này. Event được phát với phiên bản `v1.0`.

**Giải thích:** `*` chỉ đại diện cho một từ trong routing key, còn `#` đại diện cho không hoặc nhiều từ. Routing key `order.created.v2` có hai thành phần sau `order`, nên không khớp `order.*` nhưng khớp `order.#`.

**Minh chứng:** `minh chung/anhPT1.png`.

![PT1 – Kết quả routing order.* và order.#](minh%20chung/anhPT1.png)

### PT2 – Tắt Notification API và gửi bài hai lần

**Mục đích:** quan sát sự khác nhau giữa việc tiếp nhận công việc và việc gửi thông báo. Khi Notification API dừng, queue thông báo vẫn có thể lưu event đã được publish nếu queue đã được khai báo/bind và còn tồn tại. Khi dịch vụ hoạt động lại, consumer có thể tiếp tục nhận các message còn trong queue.

**Cách thực hiện:**
1. Khởi động RabbitMQ, Submission API và Grading Worker.
2. Dừng `Notification.Api`.
3. Gửi hai bài nộp bằng endpoint `POST /api/submissions`.
4. Quan sát queue `edusubmit.notifications.submission-graded` trên RabbitMQ Management.
5. Khởi động lại Notification API và kiểm tra log/endpoint thông báo.

**Nhận xét theo ảnh hiện có:** ảnh `anhpt2a.png` ghi lại trang Queues của RabbitMQ Management, trong đó có queue `edusubmit.grading.jobs` và `edusubmit.notifications.submission-graded`; tại thời điểm chụp, cả hai queue hiển thị `Ready = 0`, `Unacked = 0`, `Total = 0`. Ảnh `anhpt2b.png` là ảnh màn hình mã nguồn/cấu hình trong quá trình thực hiện. Bộ ảnh hiện tại chưa thể hiện rõ một thời điểm queue thông báo có đúng hai message đang chờ, vì vậy nên chụp bổ sung trạng thái `Ready = 2` khi Notification API đang dừng để minh chứng trọn vẹn phép thử.

**Giải thích:** queue giúp tách rời thời điểm phát event và thời điểm Notification API xử lý event. Tuy nhiên, khả năng giữ message phụ thuộc queue còn tồn tại, cấu hình durable và cơ chế acknowledge; nếu queue chưa được bind khi event phát ra thì event không tự động được lưu lại cho queue đó.

**Minh chứng:** `minh chung/anhpt2a.png`, `minh chung/anhpt2b.png`.

![PT2 – RabbitMQ Queues](minh%20chung/anhpt2a.png)

### PT3 – Sai routing key `submission.grade`

**Mục đích:** kiểm tra ảnh hưởng của routing key không khớp binding key. Notification API bind queue bằng routing key `submission.graded` (xem `MessagingNames.SubmissionGradedRoutingKey` trong `EduSubmit.Contracts/Messages.cs`). Nếu Worker phát nhầm `submission.grade`, event sẽ không khớp binding này.

**Kết quả mong đợi theo cấu hình:** event không được định tuyến vào queue `edusubmit.notifications.submission-graded`; do đó Notification API không nhận event để lưu thông báo và phát SignalR cho submission đó. Việc Submission API đã trả `202 Accepted` chỉ xác nhận đã tiếp nhận yêu cầu/đưa job vào queue, không xác nhận client đã nhận thông báo kết quả.

**Cách kiểm tra:** tạm sửa routing key phía Worker thành `submission.grade`, chạy lại thử nghiệm, quan sát RabbitMQ và endpoint `/api/submissions/{id}/notifications`; sau đó khôi phục về `submission.graded`.

**Nhận xét theo ảnh hiện có:** `anhpt3a.png` và `anhpt3b.png` ghi lại quá trình chạy lại Worker/client và log dịch vụ. Ảnh client thể hiện đã gửi submission nhưng chờ hết thời gian mà không nhận được `SubmissionGraded`. Đây phù hợp với tình huống client không nhận được thông báo; để khẳng định nguyên nhân routing key, cần đối chiếu thêm cấu hình key lúc chạy và trạng thái queue/exchange.

**Minh chứng:** `minh chung/anhpt3a.png`, `minh chung/anhpt3b.png`.

![PT3 – Log khi kiểm tra thông báo](minh%20chung/anhpt3a.png)

### PT4 – Bỏ qua thông điệp trùng lặp và phát `dup`

**Mục đích:** Publisher phát hai message có cùng `EventId` bằng chế độ `dup`. Subscriber sử dụng `ConcurrentDictionary` `processedIds` để ghi nhận EventId đã xử lý; nếu nhận lại ID đã có, Subscriber in `Bo qua trung lap` và acknowledge message thay vì xử lý lần nữa.

**Giải thích:** cơ chế này minh họa idempotency ở mức consumer trong phạm vi một tiến trình đang chạy. Danh sách ID hiện lưu trong bộ nhớ, nên không bảo đảm chống trùng lặp sau khi Subscriber khởi động lại hoặc trên nhiều instance. Trong hệ thống thực tế, có thể lưu khóa xử lý đã hoàn tất vào kho dữ liệu bền vững và đặt ràng buộc duy nhất.

**Nhận xét theo ảnh hiện có:** ảnh `anhpt4a.png` thể hiện lần chạy gặp lỗi kết nối RabbitMQ (`Connection refused` tới `127.0.0.1:5672`), nên lần chạy đó chưa chứng minh được kết quả xử lý trùng lặp. Ảnh `anhpt4b.png` ghi lại thao tác tiếp theo nhưng chưa thể hiện rõ đầy đủ hai dòng nhận lần đầu và bỏ qua lần trùng. Cần chạy lại khi RabbitMQ hoạt động và chụp log có `Bo qua trung lap` để hoàn thiện minh chứng.

**Cách chạy lại:**
1. Đảm bảo RabbitMQ đang chạy và Subscriber đang lắng nghe.
2. Chạy `dotnet run --project .\src\EventPublisher -- dup`.
3. Quan sát Subscriber: cùng một EventId chỉ được xử lý lần đầu; lần sau được báo bỏ qua trùng lặp.

**Minh chứng:** `minh chung/anhpt4a.png`, `minh chung/anhpt4b.png`.

![PT4 – Kiểm tra phát thông điệp trùng](minh%20chung/anhpt4a.png)

## 7. Tổng hợp kết quả

| Nội dung | Kết luận |
|---|---|
| Topic routing `order.*` | Chỉ khớp một thành phần routing key. |
| Topic routing `order.#` | Khớp không hoặc nhiều thành phần routing key. |
| Queue và dịch vụ nền | Cho phép API tiếp nhận công việc nhanh, Worker xử lý độc lập. |
| Routing key không khớp | Event không đi vào queue được bind bằng key khác; consumer không nhận được event đó. |
| Chống trùng lặp | Consumer có thể nhận diện EventId đã xử lý; ví dụ hiện tại chỉ lưu dấu trong bộ nhớ tiến trình. |
| SignalR | Notification API gửi sự kiện `SubmissionGraded` đến client theo dõi đúng submission group. |

## 8. Những điểm cần lưu ý / giới hạn hiện tại

- Điền họ tên sinh viên vào phần thông tin đầu README trước khi nộp.
- Các ảnh PT2 và PT4 hiện chưa chứng minh trọn vẹn trạng thái queue có message chờ và log bỏ qua EventId trùng lặp; nên bổ sung ảnh sau khi chạy lại.
- Ảnh PT4a ghi nhận lỗi RabbitMQ không chạy/không truy cập được tại thời điểm thử. Cần bật broker trước khi chạy Publisher hoặc Subscriber.
- `processedIds`, `SubmissionStore` và `NotificationStore` đều là dữ liệu trong bộ nhớ, không tồn tại sau khi tiến trình dừng.
- Trong code Pub/Sub, kiểm tra trùng lặp là ví dụ minh họa ở Subscriber; đây không phải cơ chế exactly-once của RabbitMQ.
- Cần giữ routing key phát và binding key thống nhất là `submission.graded` trong phiên bản chạy đúng.

## 9. Danh sách ảnh minh chứng

Các ảnh gốc được giữ nguyên trong thư mục `minh chung/`.

| Ảnh | Nội dung |
|---|---|
| `anhPT1.png` | Thử nghiệm `order.*` và `order.#` với `order.created.v2`. |
| `anhpt2a.png`, `anhpt2b.png` | RabbitMQ Queues và màn hình trong quá trình thử PT2. |
| `anhpt3a.png`, `anhpt3b.png` | Log/API/client trong quá trình thử PT3. |
| `anhpt4a.png`, `anhpt4b.png` | Quá trình thử PT4; ảnh 4a có lỗi kết nối broker. |
| `docker sever starup.png`, `Server startup complete b1.png` | Khởi động Docker/RabbitMQ và giao diện quản lý. |
| `b2*.png`, `b3.png`, `b4*.png`, `b5.png`, `b6.png` | Ảnh giao diện RabbitMQ Management, queue, exchange và thao tác kiểm thử. |

---

**Kết thúc Bài 7.**

# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ tên:** `<Điền họ tên>`
- **MSSV:** `dtc245200354`
- **4 chữ số cuối MSSV:** `0354`
- **Hostname RabbitMQ:** `rabbit@rmq-dtc245200354`
- **Môi trường:** .NET 10, RabbitMQ 3.13 (`rabbitmq:3-management`), REST Client (VS Code)

---

## 1. Cấu trúc thư mục

```text
bai7/
├── PubSubDemo/                      # Phần 2: Một bên phát, nhiều bên nhận theo mẫu order.*, user.*, #
│   ├── PubSubDemo.slnx
│   └── src/
│       ├── EventContracts/
│       ├── EventPublisher/
│       └── EventSubscriber/
├── EventDrivenNotificationSystem/   # Phần 3: EduSubmit 7.3 + SignalR
│   ├── EventDrivenNotificationSystem.slnx
│   ├── requests.http
│   └── src/
│       ├── EduSubmit.Contracts/
│       ├── Submission.Api/          # Cổng 5200
│       ├── Grading.Worker/
│       ├── Notification.Api/        # Cổng 5300
│       └── Submission.RealtimeClient/
├── anh/                             # Ảnh minh chứng trích xuất từ 1.docx
├── 1.docx
└── README.md
```

---

## 2. Khởi chạy RabbitMQ mang MSSV

```powershell
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200354 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Trang quản trị: `http://localhost:15672` (`guest` / `guest`).

---

## 3. Ảnh minh chứng (trích xuất từ `1.docx`)

### 3.1. Chuẩn bị – RabbitMQ `rabbit@rmq-dtc245200354` (B1)

![B1 - RabbitMQ Overview](anh/image1.png)
![B1 - PowerShell docker run](anh/image2.png)

### 3.2. Phần 2 – PubSubDemo

#### Bước 2 – Hợp đồng sự kiện và MSSV (`StudentInfo.cs`)
![PubSubDemo Bước 2 - StudentInfo và EventPublisher](anh/image3.png)

#### Bước 3 / B3 – Exchanges & Bindings trên RabbitMQ Management (`demo.events`)
![B3 - RabbitMQ Exchanges](anh/B3.png)
![B3 - RabbitMQ Bindings](anh/image4.png)

#### Bước 4 – Publisher phát 5 sự kiện vào exchange `demo.events`
![PubSubDemo Bước 4 - Phát 5 sự kiện](anh/image5.png)

#### Bước 5 – Tab Queues trên RabbitMQ Management
![PubSubDemo Bước 5 - Queues](anh/image6.png)

#### Bước 6 / B2 – 4 cửa sổ Split Terminal (`order.*`, `user.*`, `#`, `EventPublisher`)
![B2 - PubSubDemo 4 terminals](anh/B2.jpg)
![B2 - PubSubDemo Bước 6](anh/image7.png)

#### Bước 7 – Chống trùng (`-- dup`) và tương thích tiến (`-- v2`)
![PubSubDemo Bước 7 - dup và v2](anh/image8.png)

### 3.3. Phần 3 – EduSubmit 7.3 + SignalR

#### B4 – Chạy 4 cửa sổ end-to-end (`Submission.Api`, `Notification.Api`, `Grading.Worker`, `Submission.RealtimeClient`)
Máy khách nộp bài `35401` (`status=Processing`) và nhận thông báo SignalR: `SignalR: submission 35401 da cham xong, score=8`.

![B4 - EduSubmit 7.3 SignalR](anh/image9.png)

#### B5 – Trang quản trị RabbitMQ: Tab Connections
Hiển thị kết nối `Grading.Worker-dtc245200354`, `Notification.Api-dtc245200354` và `rabbit@rmq-dtc245200354`.

![B5 - RabbitMQ Connections](anh/B5.png)

#### B6 – Kiểm thử `requests.http`

**Ca 1:** `GET http://localhost:5200/` → `200 OK` (`Submission.Api (Bai 7) [dtc245200354] dang chay.`)
![requests.http Ca 1](anh/image10.png)

**Ca 2:** `GET http://localhost:5300/` → `200 OK` (`Notification.Api`, `student: dtc245200354`)
![requests.http Ca 2](anh/image11.png)

**Ca 3:** `POST http://localhost:5200/api/submissions` → `202 Accepted` (`submissionId: 35402`, `status: Processing`)
![requests.http Ca 3](anh/image12.png)

**Ca 4:** `GET http://localhost:5200/api/submissions/35401` → `200 OK` (`status: Processing`)
![requests.http Ca 4](anh/image13.png)

**Ca 5 (B6):** `GET http://localhost:5300/api/submissions/35401/notifications` → `200 OK` (`score: 8`, `status: Graded`)
![B6 - requests.http Ca 5](anh/image14.png)

**Ca 6:** `GET http://localhost:5300/api/submissions/99999/notifications` → `404 Not Found`
![requests.http Ca 6](anh/image15.png)

---

## 4. Kết quả kiểm thử nhanh

| Phần | Mã ca | Mong đợi | Thực tế | Trạng thái |
|---|---|---|---|---|
| Chuẩn bị | P0-1 | Overview hiện `rabbit@rmq-dtc245200354` | `rabbit@rmq-dtc245200354` | ĐẠT |
| PubSubDemo | P2 | In MSSV, 5 routing key, `EVT-0354-...` | `[dtc245200354]`, `5`, `EVT-0354-afc827` | ĐẠT |
| PubSubDemo | P4 | Phát 5 sự kiện vào `demo.events` | Đã phát 5 sự kiện (`order.*`, `user.*`) | ĐẠT |
| PubSubDemo | P6 | `order.*`, `user.*`, `#` lắng nghe và nhận sự kiện | Đã chạy đủ 3 subscriber & publisher | ĐẠT |
| PubSubDemo | P7 | Chống trùng (`-- dup`) và tương thích tiến (`-- v2`) | Đã phát trùng `EVT-0354-9347c5` và v2 `EVT-0354-7f05b9` | ĐẠT |
| EduSubmit 7.3 | E8 | Máy khách nhận SignalR sau ~2 giây | `35401` nhận `score=8` qua SignalR | ĐẠT |
| EduSubmit 7.3 | Ca 1–6 | 200, 200, 202, 200, 200 Graded, 404 | Khớp kết quả mẫu | ĐẠT |

---

## 5. Phá thử PT1 – PT4 (bổ sung nếu có)

### PT1 – Routing key 3 cấp (`order.created.v2`) với `order.*` và `order.#`
- **Dự đoán:** Chỉ subscriber dùng `#` / `order.#` nhận được `order.created.v2`; subscriber `order.*` không nhận được.
- **Kết quả thật:** Publisher phát `EVT-0354-d24939 key=order.created.v2 (164 byte)`.
- **Giải thích:** Trong topic exchange, `*` chỉ khớp **đúng 1 từ**, còn `#` khớp **0 hoặc nhiều từ** nên `order.created.v2` (3 từ) không khớp `order.*` nhưng khớp `order.#` và `#`.
- **Ảnh minh chứng:**

![PT1](anh/PT1.jpg)

### PT2 – Tắt `Notification.Api`, gửi ca 3 hai lần, sau đó bật lại
- **Dự đoán:** `<Điền dự đoán trước khi chạy>`
- **Kết quả thật:** `<Điền kết quả thật>`
- **Giải thích:** `<Tự giải thích vì sao>`

### PT3 – Sửa sai routing key ở `Grading.Worker` (`submission.grade`)
- **Dự đoán:** `<Điền dự đoán trước khi chạy>`
- **Kết quả thật:** `<Điền kết quả thật>`
- **Giải thích:** `<Tự giải thích vì sao>`

### PT4 – Chống xử lý trùng (`-- dup`) có và không có `processedIds`
- **Dự đoán:** `<Điền dự đoán trước khi chạy>`
- **Kết quả thật:** `<Điền kết quả thật>`
- **Giải thích:** `<Tự giải thích vì sao>`

---

## 6. Cách chạy lại

### PubSubDemo
```powershell
cd PubSubDemo
dotnet build
dotnet run --no-build --project src/EventSubscriber -- "order.*"
dotnet run --no-build --project src/EventSubscriber -- "user.*"
dotnet run --no-build --project src/EventSubscriber -- "#"
dotnet run --no-build --project src/EventPublisher
```

### EduSubmit 7.3
```powershell
cd EventDrivenNotificationSystem
dotnet build
dotnet run --no-build --project src/Submission.Api
dotnet run --no-build --project src/Notification.Api
dotnet run --no-build --project src/Grading.Worker
dotnet run --no-build --project src/Submission.RealtimeClient
```

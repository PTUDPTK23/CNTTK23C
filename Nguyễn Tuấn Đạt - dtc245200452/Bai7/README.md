# Bài 7: Event-driven và Pub/Sub với RabbitMQ

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452` (4 số cuối: `0452`, mã bài nộp đầu tiên: `45201`)
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai7/`

```text
Bai7/
├── PubSubDemo/                       # Phần 2: topic exchange demo.events (order.*, user.*, #)
├── EventDrivenNotificationSystem/    # Phần 3: EduSubmit 7.3 (5 project + requests.http)
├── anh/                              # Ảnh minh chứng: B1..B6 (+ B7), PT1, PT2a/b, PT3, PT4a/b
└── README.md
```

---

## 2. Lệnh chuẩn bị & chạy RabbitMQ (Bước 0)

```powershell
docker rm -f edusubmit-rabbitmq
docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200452 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

- Trang quản trị: `http://localhost:15672` (`guest` / `guest`)
- Node kiểm tra (`P0-1`): `rabbit@rmq-dtc245200452`
- Ảnh minh chứng Bước 0: ![B1 - RabbitMQ mang MSSV dtc245200452](anh/B1.png)

---

## 3. Ảnh minh chứng dự kiến

| Ảnh | Nội dung theo hướng dẫn | Trạng thái |
| :--- | :--- | :--- |
| `anh/B1.png` | PowerShell/Terminal chạy `docker run ... --hostname rmq-dtc245200452` + Overview có `rabbit@rmq-dtc245200452` | Đã hoàn thành (`P0-1`, `P0-2` đạt) |
| `anh/B2.png` | 4 cửa sổ `PubSubDemo`: publisher + `order.*` (3) + `user.*` (2) + `#` (5) | Đã chụp (`EVT-0452-...`, `P6-1`..`P6-4` đạt) |
| `anh/B3.png` | Exchanges → `demo.events` → bảng Bindings 3 dòng + `rabbit@rmq-dtc245200452` | Đã chụp (`P6-5` đạt) |
| `anh/B4.png` | 4 cửa sổ `EduSubmit 7.3` in `SignalR: submission ... da cham xong` | Đã chụp (`45201`, `score=8`, `E8-1`..`E8-2` đạt) |
| `anh/B5.png` | Tab Connections có `Grading.Worker-dtc245200452` và `Notification.Api-dtc245200452` | Đã chụp (`E8-3` đạt) |
| `anh/B6.png` | VS Code `requests.http` bên trái + phản hồi ca 5 (`200`, `"status":"Graded"`) bên phải | Đã chụp (`45201`, `score=8`, 8/8 ca đạt) |

---

## 4. Phá thử PT1–PT4 (ghi dự đoán trước khi chạy)

| Mã | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Tự giải thích vì sao | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **PT1** | `PubSubDemo`: đang chạy `order.*`, bật thêm `order.#`, phát `-- order.created.v2` | *(điền trước khi chạy)* | — | — | `anh/PT1.png` |
| **PT2** | `EduSubmit`: `Ctrl+C` `Notification.Api`, gửi ca 3 hai lần, xem Queues rồi bật lại `Notification.Api` | *(điền trước khi chạy)* | — | — | `anh/PT2a.png`, `anh/PT2b.png` |
| **PT3** | `EduSubmit`: sửa tạm `Grading.Worker` thành `routingKey: "submission.grade"`, chạy lại worker + máy khách | *(điền trước khi chạy)* | — | — | `anh/PT3.png` |
| **PT4** | `PubSubDemo`: chạy `order.*`, phát `-- dup`; sau đó comment khối `if (!processedIds.TryAdd(...))` rồi phát `-- dup` lần nữa | *(điền trước khi chạy)* | — | — | `anh/PT4a.png`, `anh/PT4b.png` |

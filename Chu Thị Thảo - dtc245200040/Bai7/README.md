# Bài 7 – Event-driven và Pub/Sub với RabbitMQ

- **Họ và tên:** Chu Thị Thảo
- **MSSV:** `dtc245200040`
- **Container RabbitMQ:** `edusubmit-rabbitmq` (hostname: `rmq-dtc245200040`, ports: `5672`, `15672`)

## 1. Cấu trúc hệ thống (`EventDrivenNotificationSystem`)

Hệ thống gồm 4 thành phần chính giao tiếp bất đồng bộ qua **RabbitMQ** và đẩy thông báo thời gian thực qua **SignalR**:

1. **`Submission.Api`** (`http://localhost:5200`): Tiếp nhận yêu cầu nộp bài (`POST /api/submissions`), trả về `202 Accepted` và đẩy job chấm bài vào hàng đợi RabbitMQ (`edusubmit.grading.jobs`).
2. **`Grading.Worker`**: Lắng nghe job từ hàng đợi `edusubmit.grading.jobs`, thực hiện chấm bài, sau đó phát sự kiện `submission.graded` lên RabbitMQ.
3. **`Notification.Api`** (`http://localhost:5300`): Lắng nghe sự kiện `submission.graded` từ RabbitMQ và gửi thông báo thời gian thực đến nhóm SignalR theo từng bài nộp (`submission:{id}`).
4. **`Submission.RealtimeClient`**: Kết nối SignalR hub, nộp bài thử nghiệm và nhận kết quả chấm theo thời gian thực.

## 2. Minh chứng chạy hệ thống

### 2.1. Khởi chạy 4 dịch vụ (`anh/B4.png`)
![B4](anh/B4.png)
- `Submission.Api` nhận bài `4001` và đẩy job vào hàng đợi.
- `Grading.Worker` chấm bài `4001` (`score=8`) và phát event `submission.graded`.
- `Notification.Api` nhận sự kiện và gửi thông báo qua nhóm SignalR `submission:4001`.
- `Submission.RealtimeClient` in kết quả: `SignalR: submission 4001 da cham xong, score=8`.

### 2.2. Kết nối RabbitMQ Management (`anh/B5.png`)
![B5](anh/B5.png)
- Cụm RabbitMQ: `rabbit@rmq-dtc245200040`.
- Hiển thị đầy đủ 2 kết nối đang hoạt động (`running`): `Grading.Worker-dtc245200040` và `Notification.Api-dtc245200040`.

### 2.3. Kiểm thử API với `requests.http` (`anh/B6.png`)
![B6](anh/B6.png)

| Ca | Request | Kết quả mong đợi | Kết quả thực tế |
|---|---|---|---|
| 1 | `GET {{api}}/` | `200 OK` | `200 OK` (`Submission.Api (Bai 7) [dtc245200040] dang chay.`) |
| 2 | `GET {{noti}}/` | `200 OK` | `200 OK` (`Notification.Api`, `student: dtc245200040`) |
| 3 | `POST {{api}}/api/submissions` | `202 Accepted` | `202 Accepted` (`status: Processing`) |
| 4 | `GET {{api}}/api/submissions/{{id}}` | `200 OK` | `200 OK` (`status: Processing`) |
| 5 | `GET {{noti}}/api/submissions/{{id}}/notifications` | `200 OK` | `200 OK` (`status: Graded`, `score: 8`) |
| 6 | `GET {{noti}}/api/submissions/99999/notifications` | `404 Not Found` | `404 Not Found` |
| 7 | `GET {{api}}/api/submissions/99999` | `404 Not Found` | `404 Not Found` |
| 8 | `POST {{api}}/api/submissions` (JSON hỏng) | `400 Bad Request` | `400 Bad Request` |
| 9 | `POST {{noti}}/hubs/submissions/negotiate?negotiateVersion=1` | `200 OK` | `200 OK` (hub SignalR sẵn sàng) |

## 3. Kết quả 4 bài phá thử (Fault-Tolerance Tests)

- **PT1 – Tắt `Grading.Worker` (Queue Retention):**
  - Khi dừng `Grading.Worker` và nộp bài mới (`4004`, `4005`), `Submission.Api` vẫn trả về `202 Accepted` và hàng đợi `edusubmit.grading.jobs` giữ bền vững 2 message (`Ready = 2`, `Features: D`).
  - Khi khởi động lại `Grading.Worker`, worker tự động lấy và chấm bù cả 2 bài `4004` và `4005`, hàng đợi trở về `Ready = 0`, `Notification.Api` nhận đủ thông báo.
  - ![PT1](anh/PT1.png)

- **PT2 – Tắt `Notification.Api` (Service Isolation):**
  - Khi dừng `Notification.Api`, `Submission.Api` vẫn tiếp nhận các bài `4007`–`4009` (`202 Accepted`) và `Grading.Worker` vẫn chấm liên tục các bài `4006`–`4008` bình thường mà không bị gián đoạn.
  - Khi bật lại `Notification.Api`, dịch vụ nhận lại đầy đủ thông báo bù cho các bài `4006`–`4009`.
  - ![PT2](anh/PT2.png)

- **PT3 – Tắt `RabbitMQ` (Broker Failure Handling):**
  - Khi dừng container (`docker stop edusubmit-rabbitmq`) và gửi `POST /api/submissions`, hệ thống báo lỗi rõ ràng `HTTP/1.1 500 Internal Server Error` với ngoại lệ `BrokerUnreachableException` (`127.0.0.1:5672`), không bị treo ngầm.
  - ![PT3](anh/PT3.png)

- **PT4 – Dữ liệu không hợp lệ / ID không tồn tại:**
  - Truy vấn ID `99999` không tồn tại trên cả `Submission.Api` và `Notification.Api` đều trả về đúng `404 Not Found`.
  - Gửi payload JSON hỏng lên `POST /api/submissions` bị chặn và trả về `400 Bad Request`, không đẩy dữ liệu rác vào RabbitMQ.
  - ![PT4](anh/PT4.png)
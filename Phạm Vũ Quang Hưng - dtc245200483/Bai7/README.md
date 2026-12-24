# BÁO CÁO THỰC HÀNH BÀI 7: EVENT-DRIVEN & PUB/SUB VỚI RABBITMQ

* **Họ và tên:** Phạm Vũ Quang Hưng
* **MSSV:** `dtc245200483`
* **Cấu trúc thư mục `Bai7`:**
  * `PubSubDemo/` (Phần 2)
  * `EventDrivenNotificationSystem/` (Phần 3)
  * `anh/` (Ảnh minh chứng từng bước `B1...`, `PT1...`)
  * `README.md`

---

## PHẦN 1: BƯỚC 0 — KIỂM TRA MÁY VÀ BẬT RABBITMQ MANG MSSV (`B1`)

* **Lệnh khởi chạy RabbitMQ mang MSSV:**
  ```powershell
  docker run --name edusubmit-rabbitmq --hostname rmq-dtc245200483 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
  ```
* **Kiểm tra (`P0-1`, `P0-2`):**

| Mã | Kiểm tra | Mong đợi | Kết quả thực tế |
|:---:|:---|:---|:---|
| **P0-1** | Trang Overview (`http://localhost:15672`), góc phải trên | `rabbit@rmq-dtc245200483` | Đạt — hiện đúng `Cluster rabbit@rmq-dtc245200483` và Node `rabbit@rmq-dtc245200483` |
| **P0-2** | Trạng thái ban đầu (`Connections`, `Exchanges`, `Queues`) | Chỉ có 7 exchange mặc định (`amq.*` và `(AMQP default)`), `Queues: 0` | Đạt — `Connections: 0`, `Channels: 0`, `Exchanges: 7`, `Queues: 0`, `Consumers: 0` |

* **Minh chứng Bước 0 (`B1`):**
  ![B1a - PowerShell bật RabbitMQ mang hostname rmq-dtc245200483](anh/B1a.jpg)
  ![B1b - RabbitMQ Management Overview hiện rabbit@rmq-dtc245200483](anh/B1b.png)

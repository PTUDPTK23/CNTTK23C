# Bài 7 - Event-driven & Pub/Sub (Nguyễn Thanh Hải - dtc245200272)

## Bảng ảnh các bước (B1 - B6)
| Ảnh | Bước | Nội dung |
| :--- | :--- | :--- |
| ![B1](anh/B1.png) | Bước 0 | RabbitMQ `rmq-dtc245200272` + Overview |
| ![B2](anh/B2.png) | PubSubDemo | 4 cửa sổ `order.*`, `user.*`, `#`, Publisher |
| ![B3](anh/B3.png) | Bindings | `demo.events` 3 bindings |
| ![B4](anh/B4.png) | EduSubmit 7.3 | 4 cửa sổ + SignalR `27201` |
| ![B5](anh/B5.png) | Connections | `Grading.Worker-dtc245200272`, `Notification.Api-dtc245200272` |
| ![B6](anh/B6.png) | requests.http | Ca 5 `200 Graded` (`27201`, `dtc245200272`) |

## Bảng phá thử (PT1 - PT4)
| Ca | Thao tác | Dự đoán | Kết quả thực tế | Giải thích | Ảnh |
| :--- | :--- | :--- | :--- | :--- | :--- |
| PT1 | Thêm `order.#`, phát `order.created.v2` | `order.*` không nhận, `order.#` & `#` nhận | | | ![PT1](anh/PT1.png) |
| PT2 | Tắt `Notification.Api`, gửi 2 bài, bật lại | `Ready 2`, bật lại nhận đủ 2 sự kiện | | | ![PT2a](anh/PT2a.png) ![PT2b](anh/PT2b.png) |
| PT3 | Sửa tạm routing key `submission.grade` | Client quá thời gian 15s | Chưa chạy được (thiếu workspace EduSubmit 7.3 trong `Bai7`) | Lệch routing key khiến worker không nhận, client chờ hết timeout 15s | *(chưa có ảnh)* |
| PT4 | Chạy `dup` có & bỏ `TryAdd` | Có: bỏ qua trùng; bỏ: xử lý 2 lần | Chưa chạy được (thiếu workspace EduSubmit 7.3 trong `Bai7`) | Cần idempotency/dedup theo `EventId` để tránh xử lý lặp | *(chưa có ảnh)* |
## 3 câu hỏi giải thích
1. **Sự kiện khác yêu cầu thế nào & luồng `27201`:**
2. **Mỗi subscriber một hàng đợi riêng vs Bài 6 (dẫn B2, PT1):**
3. **Phát trước ACK sau & chống trùng `EventId` (dẫn PT4):**

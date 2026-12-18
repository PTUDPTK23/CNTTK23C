# Bài 6: Hàng đợi thông điệp với RabbitMQ

Bài thực hành gồm 2 hệ thống:
1. **`TaskQueueDemo`**: Demo cơ bản với `MessageSender` (Producer) và `TaskProcessor` (Consumer) chạy song song 2 Worker (`W1`, `W2`), xử lý mức ưu tiên, cơ chế `ack`/`nack` và loại bỏ thông điệp hỏng.
2. **`AsyncQueueSubmissionSystem`**: Áp dụng kiến trúc bất đồng bộ vào EduSubmit — `Submission.Api` nhận bài trả về `202 Accepted` ngay lập tức và đẩy việc vào RabbitMQ, `Grading.Worker` tiêu thụ hàng đợi và chấm bài ở tiến trình nền.

---

## Cấu trúc thư mục

```text
Bai 6/
├── TaskQueueDemo/                 # Demo hàng đợi demo.task.queue (2 Worker W1, W2)
├── AsyncQueueSubmissionSystem/    # Hệ thống EduSubmit bất đồng bộ
│   ├── AsyncQueueSubmissionSystem.slnx
│   └── src/
│       ├── EduSubmit.Contracts/   # Tên hàng đợi (MessagingNames) & 4 record hợp đồng
│       ├── Submission.Api/        # Producer: Web API cổng 5000, trả 202 Accepted
│       └── Grading.Worker/        # Consumer: Console worker chấm bài nền (2s/bài)
├── docs/                          # Ảnh chụp màn hình minh chứng
└── README.md
```
# Bài 6: RabbitMQ và Worker Service
- **Họ tên:** Lý Kiều Trang
- **MSSV:** dtc245200573

## Giải thích
1. **Vì sao `Submission.Api` trả về `202 Accepted` thay vì `200 OK`?**  
   Vì API không chờ chấm bài xong ngay mà chỉ xác thực sơ bộ rồi đẩy yêu cầu (message) vào hàng đợi RabbitMQ để `Grading.Worker` xử lý bất đồng bộ. Mã `202 Accepted` báo cho client biết yêu cầu đã được tiếp nhận và sẽ xử lý sau, giúp API phản hồi nhanh và chịu tải tốt.
2. **Cơ chế Manual ACK (`autoAck: false`) trong `Grading.Worker` có tác dụng gì?**  
   Đảm bảo không bị mất bài khi worker gặp sự cố giữa chừng. Tin nhắn chỉ bị xóa khỏi RabbitMQ sau khi worker xử lý xong và gửi tín hiệu `BasicAck`. Nếu worker tắt đột ngột khi chưa ACK, RabbitMQ sẽ chuyển tin nhắn từ `Unacked` về lại `Ready` để giao cho worker khác xử lý lại.
3. **Lợi ích khi dùng RabbitMQ để tách rời API và Worker?**  
   Giúp giảm sự phụ thuộc giữa hai dịch vụ (loose coupling): khi Worker tắt để bảo trì hoặc bị quá tải, `Submission.Api` vẫn tiếp nhận bài nộp bình thường và lưu tạm trong hàng đợi (Ready tăng). Khi Worker bật lại sẽ tự động lấy tin nhắn ra xử lý tiếp mà không mất dữ liệu.

4. **Ý nghĩa của `Ready` và `Unacked` trên RabbitMQ?**
   - `Ready`: số lượng message đang nằm chờ trong hàng đợi, chưa được worker nào nhận.
   - `Unacked`: số lượng message đã được worker nhận về xử lý nhưng chưa gửi tín hiệu xác nhận (`BasicAck`). Nếu worker tắt đột ngột khi message còn ở `Unacked`, RabbitMQ sẽ tự động chuyển message đó về lại `Ready` để giao cho worker khác.

5. **Khi có nhiều worker cùng đọc một hàng đợi (hoặc có thêm `Notification.Worker`) thì điều gì xảy ra?**
   - Khi nhiều `Grading.Worker` cùng đọc một hàng đợi (`edusubmit.grading.jobs`), RabbitMQ sẽ phân phối mỗi message cho đúng một worker (cơ chế cân bằng tải - round-robin), giúp tăng tốc độ xử lý và không chấm trùng bài.
   - Nếu có thêm dịch vụ khác như `Notification.Worker` muốn nhận cùng sự kiện đó thì không dùng chung một hàng đợi, mà phải tạo hàng đợi riêng gắn với Exchange (fanout/topic) để mỗi dịch vụ nhận một bản sao message độc lập.
## Ảnh chạy đúng
![CD1](anh/CD1.png)
![CD2](anh/CD2.png)

## Bảng phá thử
| Mã ca | Thao tác phá thử | Kết quả mong đợi | Kết quả thực tế | Ảnh minh chứng |
| :--- | :--- | :--- | :--- | :--- |
| **PT1** | Gửi request thiếu `answerText` | API vẫn 202, worker lỗi, Unacked = 1 | *(Điền khớp với ảnh bạn chụp)* | ![PT1](anh/PT1.png) |
| **PT2** | Tắt RabbitMQ rồi gửi POST | API trả 500 `BrokerUnreachableException` | *(Điền khớp với ảnh bạn chụp)* | ![PT2](anh/PT2.png) |
| **PT3** | Tắt `Grading.Worker` giữa lúc chấm, bật worker khác | `Unacked` 1 chuyển sang `Ready` 1, worker mới in `GIAO LAI` | *(Điền khớp với ảnh bạn chụp)* | ![PT3](anh/PT3.png) |
| **PT4** | Tắt worker, nộp 3 bài liên tiếp rồi bật lại worker | `Ready` tăng lên 3, sau khi bật worker giảm về 0 | *(Điền khớp với ảnh bạn chụp)* | ![PT4](anh/PT4.png) |

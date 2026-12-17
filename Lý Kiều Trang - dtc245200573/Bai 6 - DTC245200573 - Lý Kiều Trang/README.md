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
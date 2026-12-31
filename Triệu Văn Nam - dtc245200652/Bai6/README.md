# Bài 6 — RabbitMQ & Worker Service (EduSubmit)

- Sinh viên: Triệu Văn Nam (dtc245200652) — Lớp: CNTTK23C
- Luồng xử lý: API tiếp nhận bài nộp, đẩy message vào queue RabbitMQ và trả về HTTP 202 Accepted; Worker tiêu thụ message, xử lý/chấm bài và xác nhận (ACK/NACK) thủ công.
- Trạng thái queue: Ready là số message đang chờ worker nhận; Unacked là số message đã giao cho worker nhưng chưa ACK.

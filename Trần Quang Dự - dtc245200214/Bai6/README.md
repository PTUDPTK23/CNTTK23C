# Bài 6: Xử lý bất đồng bộ với hàng đợi và Worker Service

## Phần 1 (PI 6.1) - Kiến thức nền tảng & Câu hỏi kiểm tra
- Hàng đợi tách rời thời gian (temporal decoupling) giữa bên gửi và bên nhận, hấp thụ tải đột biến và tránh nghẽn luồng chính.
- Dùng REST/gRPC khi cần phản hồi ngay; dùng hàng đợi khi tác vụ chạy lâu, dễ gặp tải đột biến hoặc cần chịu lỗi.
- Câu 1: Trả HTTP 202 sau ~10 ms không làm việc chấm nhanh hơn (vẫn mất 2s), chỉ chuyển việc chấm sang worker nền.
- Câu 2: Tắt worker gửi 3 bài -> API vẫn trả 202, queue hiển thị Ready = 3, Unacked = 0.
- Câu 3: Worker sập trước khi ACK -> thông điệp quay lại Ready để giao lại (at-least-once).
- Câu 4: Nhiều worker nghe chung queue -> mỗi bài chỉ do 1 worker xử lý (competing consumers).

# Bai 6: AsyncQueueSubmissionSystem
- Sinh vien: Nguyen Thi Thanh Thao (`dtc245200137`)
- Mon: PTUDPT-K23C

## 1. Chay he thong
- Chay RabbitMQ (`rabbitmq:3-management`) va cac project/worker.
- Minh chung chay duoc:
  - ![CD1](anh/CD1.png)
  - ![CD2](anh/CD2.png)

## 2. Bang pha thu
| Ca | Kich ban | Ky vong | Thuc te | Anh |
| --- | --- | --- | --- | --- |
| PT1 | Nop bai hop le | `202 Accepted`, vao queue | Khop anh | ![PT1](anh/PT1.png) |
| PT2 | Sai `priority` / thieu truong | `400 Bad Request` | Khop anh | ![PT2](anh/PT2.png) |
| PT3 | Worker dung khi chua ACK (`redelivered`) | Giao lai cho worker khac | Khop anh | ![PT3](anh/PT3.png) |
| PT4 | Broker dung khi gui bai | Loi ket noi / `500` | Khop anh | ![PT4](anh/PT4.png) |

## 3. Giai thich

1. **Vì sao trả `202 Accepted` thay vì `200 OK`?**
   - Trong kiến trúc xử lý bất đồng bộ của `AsyncQueueSubmissionSystem`, khi sinh viên gửi bài qua `Submission.Api`, hệ thống chỉ thực hiện các bước nhẹ ở tầng biên: xác thực dữ liệu đầu vào (`priority`, trường bắt buộc, định dạng), sinh mã/bản ghi tiếp nhận và publish message vào RabbitMQ broker. Quá trình chấm bài thực tế (chạy test, tính điểm, ghi log, gửi thông báo) được giao cho `Grading.Worker` xử lý ở nền nên không thể hoàn tất ngay trong vòng đời của một HTTP request.
   - Mã `200 OK` mang ngữ nghĩa đồng bộ: server đã xử lý xong toàn bộ nghiệp vụ và trả về kết quả cuối cùng của request. Nếu cố ép trả `200 OK` cho bài nộp bất đồng bộ thì hoặc phải giữ kết nối mở chờ worker chấm xong (dễ gây timeout, nghẽn thread pool của ASP.NET Core / Kestrel khi nhiều sinh viên nộp cùng lúc), hoặc phải trả kết quả giả/chưa hoàn tất làm sai lệch hợp đồng HTTP.
   - Mã `202 Accepted` phản ánh đúng trạng thái thực tế: yêu cầu đã được chấp nhận hợp lệ, đã đưa vào hàng đợi để xử lý sau, và client có thể tra cứu trạng thái/kết quả chấm ở bước tiếp theo (hoặc nhận thông báo khi xong). Cách tách này cũng giúp cô lập sự cố: nếu worker chậm hoặc tạm dừng, API vẫn tiếp nhận và xếp hàng bài nộp thay vì làm sập luồng nộp bài.

2. **Ý nghĩa `Ready` và `Unacked` trong RabbitMQ Queues (và cơ chế khôi phục lỗi)**
   - `Ready` là số lượng message đang nằm chờ trong queue và chưa được bất kỳ consumer nào nhận. Khi `Grading.Worker` (hoặc `edusubmit-rabbitmq` có consumer kết nối tới) rảnh và sẵn sàng theo hạn mức `prefetch`, broker sẽ đẩy message từ `Ready` sang cho worker.
   - `Unacked` là số lượng message đã được broker phân phối cho consumer nhưng chưa nhận được xác nhận hoàn tất (`ACK`). Trong thời gian message còn ở `Unacked`, broker vẫn giữ trách nhiệm theo dõi phiên làm việc của consumer đó.
   - Ý nghĩa cốt lõi khi xảy ra sự cố (như ở ca phá thử `PT3` khi worker dừng trước khi ACK): nếu worker bị kill, treo, mất kết nối TCP hoặc crash giữa chừng, RabbitMQ phát hiện channel/connection đóng mà chưa có `ACK` nên tự động trả/đưa message về trạng thái sẵn sàng giao lại (kèm cờ `redelivered` ở lần nhận tiếp theo) cho worker khác đang hoạt động. Nhờ vậy bài nộp không bị nuốt mất khi worker chết.
   - Để cơ chế này hoạt động chắc chắn trong thực tế, cần đi kèm hàng đợi bền (`durable`), message bền (`persistent`) và `manual ACK` kết hợp `prefetch` hợp lý: nếu `prefetch` quá lớn, 1 worker chết có thể kéo theo nhiều message bị kẹt `Unacked` lâu trước khi re-queue; nếu `prefetch` quá nhỏ, độ trễ mạng giữa các lần kéo job sẽ làm giảm thông lượng.

3. **Nhiều worker / `Notification.Worker` cùng đọc 1 hàng đợi (và thiết kế mở rộng đa kênh)**
   - Khi có nhiều instance của `Grading.Worker` cùng đăng ký tiêu thụ trên một queue chấm bài, RabbitMQ vận hành theo mô hình **competing consumers**: mỗi message chỉ được giao cho một worker tại một thời điểm, giúp chia đều tải chấm bài theo chiều ngang và tận dụng tốt hơn CPU/I/O.
   - Với `Notification.Worker`, nếu mục tiêu chỉ là mở rộng số lượng tiến trình gửi thông báo cho **cùng một loại tác vụ** (ví dụ cùng đọc 1 queue thông báo để chia tải gửi), việc nhiều worker cùng đọc queue đó là hợp lý, miễn có cơ chế chống gửi trùng (idempotency key theo `submissionId`/eventId) vì trường hợp `redelivered` vẫn có thể xảy ra.
   - Ngược lại, nếu cần tách biệt luồng chấm điểm với luồng thông báo, hoặc muốn nhiều loại thông báo chạy song song độc lập (ví dụ vừa lưu lịch sử thông báo, vừa gửi email, vừa đẩy realtime/WebSocket), không nên dồn tất cả vào chung một queue rồi tranh nhau đọc. Thay vào đó nên dùng **exchange** (như `topic` hoặc `fanout`) để định tuyến bản sao tới từng queue riêng cho từng nhóm worker, giúp mỗi kênh tự cấu hình `prefetch`, retry/DLQ và `ACK` mà không ảnh hưởng lẫn nhau.
# AsyncQueueSubmissionSystem — Phần 3, PI 6.3

Triển khai mô hình EduSubmit của slide 46–65: `Submission.Api` nhận bài và trả `202 Accepted`, `Grading.Worker` đọc queue và chấm ở tiến trình riêng. `EduSubmit.Contracts` chia sẻ queue name và các record. `Notification.Worker` là chương trình thử nghiệm BT4, cố ý nghe cùng queue để thấy competing consumers.

## Luồng

```text
Client --POST /api/submissions--> Submission.Api --JSON persistent--> RabbitMQ
       <--202 + submissionId + statusUrl--                         |
Client --GET statusUrl--> Submission.Api                          v
                                                     Grading.Worker (chấm, rồi ACK)
```

API chỉ nhận và xếp việc; nó không đợi phần chấm. Queue `edusubmit.grading.jobs` là durable, message persistent. `GET statusUrl` trả `Processing` trong bản giáo trình này: worker chỉ in kết quả rồi ACK; chưa gọi ngược API để báo trạng thái `Graded`. Việc gọi API báo kết quả là phần mở rộng có thêm phụ thuộc ngược, không thuộc luồng một chiều chính của bài.

Queue dùng chung có semantics chia việc: mỗi message được giao cho **một** consumer. Không chạy `Notification.Worker` cùng lúc với `Grading.Worker` khi muốn chấm đủ bài; Notification có thể nhận và ACK mất bài khỏi luồng chấm. Muốn mỗi dịch vụ đều nhận sự kiện, cần fanout exchange cùng queue riêng cho từng dịch vụ (nội dung Bài 7).

## Chạy thử

Cần Docker Desktop đang chạy. Mở 3 cửa sổ PowerShell trong thư mục `AsyncQueueSubmissionSystem`.

**1. RabbitMQ**

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

Nếu container `edusubmit-rabbitmq` từ Phần 2 vẫn đang chạy, giữ nguyên cửa sổ đó và bỏ qua lệnh `docker run` này.

**2. Build rồi chạy API**

```powershell
dotnet build AsyncQueueSubmissionSystem.slnx
dotnet run --project src/Submission.Api
```

**3. Chạy worker chấm**

```powershell
dotnet run --project src/Grading.Worker
```

Gửi các request trong [requests.http](requests.http) bằng REST Client của VS Code, hoặc dùng curl. Request hợp lệ nhận HTTP 202 cùng `submissionId` và `statusUrl`. Khi worker nhận việc, nó in priority, chấm giả lập 2 giây, in điểm rồi ACK. RabbitMQ Management ở `http://localhost:15672` (`guest`/`guest`); xem queue `edusubmit.grading.jobs`, `Ready` là message đang chờ và `Unacked` là message worker đang xử lý/chưa xác nhận.

## BT1 — Priority và xác thực đầu vào

`priority` nằm cuối hai record và mặc định là 1 để tương thích request cũ. API chấp nhận 1–3, giá trị khác trả 400; worker in priority. Priority hiện để quan sát, không điều khiển thứ tự dequeue. Mức điểm dựa trên độ dài đáp án: từ 80 ký tự được 10, từ 40 được 8, từ 12 được 6, còn lại 3.

## BT2 — Ba worker, mười bài

Chạy ba cửa sổ worker, mỗi cửa sổ đặt tên riêng trước khi chạy:

```powershell
$env:WORKER_NAME='W1'; dotnet run --project src/Grading.Worker
$env:WORKER_NAME='W2'; dotnet run --project src/Grading.Worker
$env:WORKER_NAME='W3'; dotnet run --project src/Grading.Worker
```

Gửi 10 request hợp lệ (nhân bản các POST trong `requests.http`). Mỗi bài phải xuất hiện đúng một lần trong log của W1/W2/W3; tổng 10 bài. Phân phối có thể khác nhau theo lịch chạy, ví dụ 3/3/4. Ba worker xử lý đồng thời nên thời gian gần 8 giây thay vì khoảng 20 giây cho một worker với delay mặc định 2 giây.

Lần chạy xác minh trong [verification.md](evidence/verification.md) phân phối W1=4 bài, W2=3, W3=3; tổng 10, không trùng.

## BT3 — Worker dừng giữa lúc chấm

Ở cửa sổ worker đặt `$env:GRADING_DELAY_SECONDS='10'`, chạy worker, POST một bài và đợi đến khi worker in `Nhan`. Dừng tiến trình đột ngột trước khi hết 10 giây (đóng cửa sổ tiến trình đó). RabbitMQ đóng channel chưa ACK nên đưa message về queue: `Unacked` về 0 và `Ready` tăng 1. Bật worker mới với delay mặc định; log phải có `GIAO LAI`, chấm xong rồi ACK. Đây là giao ít nhất một lần; ứng dụng thật nên xử lý trùng dựa trên `SubmissionId`.

## BT4 — Hai worker nghe chung queue

Chỉ dùng bài thử riêng: chạy `Grading.Worker` và `Notification.Worker` đồng thời rồi gửi vài submission. Log sẽ cho thấy các consumer chia nhau message; Notification có thể ACK một bài khiến Grading.Worker không chấm bài đó. Đề xuất sửa: phát `SubmissionGraded` qua fanout exchange và tạo queue riêng cho Grading, Notification, Audit. Fanout sao chép sự kiện tới từng queue thay vì cho các dịch vụ tranh cùng một queue.

## Ma trận phá thử

| Thao tác | Kết quả mong đợi | Ý nghĩa |
| --- | --- | --- |
| POST thiếu `answerText` hoặc `studentId` | 400, không có message | API kiểm tra trước khi xếp việc |
| POST JSON sai cú pháp | 400, không có message | Request body hỏng bị ASP.NET từ chối |
| POST priority = 9 | 400 | Chỉ cho phép 1–3 |
| GET submission ID chưa tồn tại | 404 | Không có trạng thái tương ứng |
| Tắt RabbitMQ rồi POST hợp lệ | 503, bài không được báo đã nhận | API không xác nhận khi chưa publish được |
| Chạy Notification cùng queue Grading | Notification có thể nhận/ACK, bài không được Grading chấm | Một queue chia việc giữa các consumer |
| Dừng worker giữa lúc chấm | Unacked trở về Ready; worker mới log `GIAO LAI` | Broker giao lại message chưa ACK |

Kết quả lần build và chạy đã ghi trong [evidence/verification.md](evidence/verification.md). Năm ảnh tổng hợp từ các log thật nằm trong [images](images/); chúng là bản trình bày log, không phải ảnh chụp trực tiếp màn hình terminal.

## Lưu ý giới hạn bản demo

Submission store nằm trong RAM, nên trạng thái mất khi API khởi động lại. Worker chấm xong chỉ ghi log, vì thiết kế một chiều của bài chưa có callback cập nhật `Graded` cho API. Đưa vào môi trường thật cần CSDL, retry/dead-letter, idempotency, giới hạn hàng đợi và cơ chế báo kết quả.

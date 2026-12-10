# GrpcSubmissionSystem — EduSubmit gRPC (Bài 5 - Phần 3 & Bài tập cuối chương)

## 1. Kiến trúc và 5 câu hỏi thiết kế gRPC (Trang 50)

1. **Ranh giới**: `Submission.GrpcApi` (cổng `5000`) là cửa trước hướng máy khách dùng REST/JSON; phía sau nó gọi nội bộ sang `Grading.GrpcService` (cổng `5101`) qua gRPC. Vì API cần điểm chấm ngay để trả phản hồi cho sinh viên nên dùng RPC đồng bộ (`await`).
2. **Thủ tục**:
   - `GradeSubmission` (unary): chấm một bài nộp và trả về kết quả chấm.
   - `GetSubmissionHistory` (unary — BT1): lấy danh sách lịch sử các bài đã chấm theo `student_id`.
   - `WatchSubmissions` (server streaming — BT2): đăng ký một lần theo `student_id` để nhận luồng các bài mới chấm theo thời gian thực.
3. **Thông điệp**:
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest`: `student_id = 1`; `HistoryReply`: `student_id = 1`, `repeated GradeRecord records = 2`.
   - `GradeRecord`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`.
   - `WatchRequest`: `student_id = 1`.
4. **Lỗi và thời gian**:
   - Đặt `deadline: DateTime.UtcNow.AddSeconds(3)` và truyền `cancellationToken: httpContext.RequestAborted` cho mọi lời gọi từ `Submission.GrpcApi` sang `Grading.GrpcService`.
   - Khi dịch vụ chấm tắt, quá hạn hoặc gặp lỗi `RpcException`, API biên bắt lỗi và trả HTTP `503 Service Unavailable` rõ ràng (không để lọt HTTP `500`).
5. **Kết nối**:
   - Hợp đồng `grading.proto` đặt tại `src/Grading.GrpcService/Protos/grading.proto`.
   - `Submission.GrpcApi` đọc cấu hình `"GradingUrl"` (mặc định `http://localhost:5101`), đăng ký `GrpcChannel` và `GradingService.GradingServiceClient` dạng `Singleton` trong DI.

## 2. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?

- Trong `Grading.GrpcService.csproj`, khai báo `GrpcServices="Server"` để `Grpc.Tools` sinh lớp message và lớp cơ sở `GradingService.GradingServiceBase` nhằm **kế thừa và override** logic nghiệp vụ.
- Trong `Submission.GrpcApi.csproj` và `Submission.GrpcClient.csproj`, khai báo `GrpcServices="Client"` trỏ cùng tới `..\Grading.GrpcService\Protos\grading.proto` để sinh lớp message và **client stub** `GradingService.GradingServiceClient` dùng để gọi dịch vụ; không sinh thừa `Base` bên phía gọi và đảm bảo chỉ có một hợp đồng duy nhất.

## 3. API hướng máy khách (bên ngoài) và API nội bộ (bên trong)

- **Bên ngoài (`Submission.GrpcApi`, REST/JSON, cổng `5000`)**: phục vụ trình duyệt, ứng dụng di động, PowerShell/`requests.http`. Dữ liệu JSON dễ đọc, dễ gỡ lỗi bằng công cụ HTTP chuẩn và giữ tương thích cho người dùng ngoài.
- **Bên trong (`Grading.GrpcService`, gRPC/Protobuf + HTTP/2, cổng `5101`)**: nằm sau cổng API, giao tiếp giữa các dịch vụ nội bộ. Protobuf nhị phân gọn hơn, kiểm tra kiểu ngay lúc biên dịch qua `.proto`, dùng một kết nối HTTP/2 đa luồng (multiplexing) và hỗ trợ streaming.

## 4. Số đo JSON vs Protobuf (chạy thật từ `Submission.GrpcClient`)

### a. Kích thước 1 yêu cầu và 1 phản hồi (`answerText` dài 60 ký tự)

| Thành phần | REST / JSON | gRPC / Protobuf (+5 B framing) | Tỷ lệ gRPC / JSON |
| --- | ---: | ---: | ---: |
| Yêu cầu (`GradeSubmissionRequest`) | 134 B | 79 B | 59,0% |
| Phản hồi (`GradeSubmissionReply`) | 127 B | 84 B | 66,1% |
| **Tổng 1 lượt** | **261 B** | **163 B** | **62,5%** |

### b. So sánh 100 lần gọi qua socket thật (BT3 — `studentId = "BENCH"`)

Đo bằng `SocketsHttpHandler.ConnectCallback` bọc `NetworkStream` trên `POST http://localhost:5102/api/grading` (REST HTTP/1.1) và `GradingService/GradeSubmission` trên `http://localhost:5101` (gRPC HTTP/2):

| Phương thức (100 lần) | Gửi (B) | Nhận (B) | Tổng trên dây (B) | Thời gian (ms) |
| --- | ---: | ---: | ---: | ---: |
| REST (`HTTP/1.1 + JSON`) | 27 200 | 28 700 | **55 900** | 37 ms |
| gRPC (`HTTP/2 + Protobuf`) | 32 390 | 11 668 | **44 058** | 46 ms |
| **gRPC / REST** | — | — | **78,8%** | — |

**Giải thích**:
- Ở mức nội dung (payload), Protobuf không gửi tên trường (như `"submissionId"`, `"answerText"`) mà chỉ gửi số thứ tự trường + giá trị, nên gọn hơn rõ rệt (`163 B` so với `261 B`).
- Ở mức 100 lần gọi qua socket, khoảng cách thu hẹp lại còn `78,8%` do HTTP/2 phải gửi thêm header/frame điều khiển, còn trên cùng máy localhost thì chi phí mã hóa/khung HTTP/2 làm thời gian 100 gói nhỏ (`46 ms`) không nhanh hơn REST (`37 ms`). Lợi thế tốc độ của gRPC thể hiện rõ khi truyền qua mạng thật, gọi song song nhiều luồng trên 1 kết nối HTTP/2, thông điệp lớn hoặc streaming.

## 5. Sửa lỗi thực tế: thiếu `answerText` (Trang 59)

- **Nguyên nhân**: trước khi sửa, nếu client gửi JSON thiếu `answerText`, `System.Text.Json` gán `request.AnswerText = null`. Khi gán vào thuộc tính `string` của message Protobuf (`AnswerText = submission.AnswerText`), thư viện `Google.Protobuf` ném `ArgumentNullException` khiến `Submission.GrpcApi` trả lỗi **HTTP 500**.
- **Cách sửa**: cho phép `string? AnswerText` trong `SubmitAssignmentRequest` và chuẩn hóa bằng `request.AnswerText ?? ""` (đồng thời `(answerText ?? "").Trim()` trong `SubmissionStore`). Sau khi sửa, gửi JSON thiếu `answerText` không còn lỗi 500 mà trả `200 OK` (điểm 3 do độ dài = 0).

## 6. Bảng Phá thử EduSubmit gRPC

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| Tắt `Grading.GrpcService` rồi gọi `POST /api/submissions` | API không gọi được gRPC và trả lỗi 503 | HTTP `503` ("gRPC Unavailable: Error connecting to subchannel.") | `Submission.GrpcApi` bắt `RpcException` và ánh xạ sang `503` |
| Gửi JSON thiếu `answerText` (trước khi sửa code) | Protobuf không chấp nhận chuỗi `null` | HTTP `500 ArgumentNullException` (sau khi sửa `?? ""` trả `200`, score 3) | Chuỗi trong Protobuf3 không cho phép `null` |
| Gửi JSON hỏng cú pháp tới `POST /api/submissions` | ASP.NET Core từ chối trước khi vào handler | HTTP `400 Bad Request` | Tầng JSON deserialization của REST biên kiểm tra trước |
| Mở `http://localhost:5101` bằng trình duyệt | Trình duyệt không nói được HTTP/2 + Protobuf | HTTP `400` ("HTTP/1.x request ... HTTP/2 only endpoint") | Dịch vụ nội bộ chỉ phục vụ HTTP/2 |
| Xóa `"Protocols": "Http2"` trong `Grading.GrpcService/appsettings.json` | Máy khách báo lỗi giao thức | API trả `503` (`gRPC Internal: HTTP_1_1_REQUIRED`) | Kestrel không TLS mặc định từ chối HTTP/2 nếu không ép `Http2` |

## 7. Giải thích BT1, BT2, BT3, BT4

- **BT1 (`GetSubmissionHistory`)**: lưu mỗi lần chấm vào `SubmissionStore` (trừ `"BENCH"`), trả về `HistoryReply` đúng tên và số thứ tự trường của `GradeRecord`; `student_id` rỗng ném `StatusCode.InvalidArgument`.
- **BT2 (`WatchSubmissions`)**: dùng `System.Threading.Channels.Channel` cho từng client đăng ký theo `student_id`, chỉ đẩy các bài vừa chấm đúng sinh viên đó.
  - **Khác biệt khi gỡ lỗi streaming so với unary**: lời gọi unary chỉ có 1 request -> 1 response rồi kết thúc ngay; còn server streaming mở kết nối dài, dữ liệu về rải rác theo thời gian, lỗi (`DeadlineExceeded`, `Cancelled`, rớt mạng) có thể xảy ra **giữa luồng** sau khi đã nhận một phần dữ liệu. Khi debug cần đặt breakpoint trong vòng `await foreach`, theo dõi log cả hai phía và đảm bảo dọn subscriber trong khối `finally` khi client hủy hoặc hết deadline.
- **BT3**: xem bảng số đo 100 lần ở mục 4b.
- **BT4 (`src/Grading.GrpcService/Protos/notification.proto`)**:
  - `SendNotification` chọn **unary**: bên gửi (dịch vụ chấm/API) cần biết chắc thông báo đã được tiếp nhận (`notification_id`, `accepted`).
  - `WatchNotifications` chọn **server streaming**: client đăng ký một lần theo `student_id` và nhận liên tục nhiều thông báo mới khi phát sinh.
  - `enum NotificationKind` có `NOTIFICATION_KIND_UNSPECIFIED = 0` đúng chuẩn `proto3` để tương thích khi client cũ không gửi trường này.

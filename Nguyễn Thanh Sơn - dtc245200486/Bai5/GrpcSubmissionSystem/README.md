# Bài 5: EduSubmit gRPC (`GrpcSubmissionSystem`)

## 1. Năm câu hỏi thiết kế gRPC
1. **Ranh giới**: `Submission.GrpcApi` (cổng 5000) nhận REST/JSON từ bên ngoài, rồi gọi nội bộ `Grading.GrpcService` (cổng 5101) bằng gRPC. Vì cần trả điểm ngay cho sinh viên nên dùng RPC đồng bộ (`await`).
2. **Thủ tục**: `GradeSubmission` (unary) để chấm một bài nộp; `GetSubmissionHistory` (unary, BT1) để lấy danh sách lịch sử chấm của một sinh viên.
3. **Thông điệp**:
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
4. **Lỗi và thời gian**: Đặt `deadline` 3 giây cho lời gọi gRPC nội bộ. Nếu dịch vụ chấm tắt hoặc quá hạn (`RpcException`), API biên bắt lỗi và trả về `503 Service Unavailable` thay vì để sập `500`.
5. **Kết nối**: `Submission.GrpcApi` giữ một `GrpcChannel` singleton tới `http://localhost:5101` (đọc từ `GradingUrl` trong `appsettings.json`). Tệp `grading.proto` đặt tại `Grading.GrpcService` (`GrpcServices="Server"`), còn `Submission.GrpcApi` và `Submission.GrpcClient` trỏ tới cùng tệp đó với `GrpcServices="Client"`.

## 2. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?
- **Server (`Grading.GrpcService`)**: `Grpc.Tools` sinh lớp cơ sở `GradingService.GradingServiceBase` để dịch vụ kế thừa và `override` các thủ tục nghiệp vụ.
- **Client (`Submission.GrpcApi`, `Submission.GrpcClient`)**: `Grpc.Tools` chỉ sinh `GradingService.GradingServiceClient` (client stub) dùng để gọi thủ tục từ xa, không sinh lớp Base. Cả hai phía dùng chung một tệp `.proto` nên đảm bảo khớp hợp đồng ngay lúc biên dịch.

## 3. API hướng máy khách (bên ngoài) và API nội bộ (bên trong)
- **Bên ngoài (`Submission.GrpcApi` - REST/JSON)**: Dễ gọi từ trình duyệt, ứng dụng di động, PowerShell/`curl`, dễ đọc và gỡ lỗi.
- **Bên trong (`Grading.GrpcService` - gRPC/Protobuf)**: Chạy trên HTTP/2 + nhị phân Protobuf, gói tin nhỏ gọn, kiểm tra kiểu chặt lúc biên dịch.

## 4. So sánh kích thước JSON (REST) và Protobuf (gRPC)
Kết quả đo thực tế từ `Submission.GrpcClient`:

| Thành phần | JSON (REST) | Protobuf (gRPC) | Tỷ lệ Protobuf / JSON |
| :--- | :---: | :---: | :---: |
| Yêu cầu (`GradeSubmissionRequest`) | 134 byte | 79 byte | ~59% |
| Phản hồi (`GradeSubmissionReply`) | 127 byte | 84 byte | ~66% |
| **Tổng** | **261 byte** | **163 byte** | **~62%** |

**Giải thích**: Protobuf không gửi tên trường (`submissionId`, `assignmentId`, `studentId`, `answerText`...) trên đường truyền mà chỉ gửi số thứ tự trường (`1`, `2`, `3`, `4`) kèm kiểu và giá trị nhị phân (cộng 5 byte khung gRPC), nên kích thước nhỏ hơn đáng kể so với JSON văn bản.

## 5. Bảng phá thử (dự đoán trước — chạy sau)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Tắt `Grading.GrpcService` rồi gọi `POST /api/submissions` | API trả lỗi 503 báo không kết nối được dịch vụ chấm | `503` — `gRPC Unavailable: Error connecting to subchannel.` | Dịch vụ nội bộ tắt, API biên bắt `RpcException` và map sang 503 |
| Đổi `GradingUrl` sang cổng `5999` | API trả lỗi 503 tương tự khi tắt dịch vụ | `503` — `gRPC Unavailable: Error connecting to subchannel.` | Sai địa chỉ nội bộ nên không mở được kết nối tới máy chủ gRPC |
| Xóa khối `Kestrel` (`Protocols: Http2`) ở `Grading.GrpcService` | Client/API báo lỗi giao thức HTTP/2 | API trả `503` (`gRPC Internal HTTP_1_1_REQUIRED`) | Chạy `http://` không TLS thì Kestrel mặc định không bật HTTP/2 |
| Đổi số thứ tự trường trong `.proto` phía client (`a = 2; b = 1` ở `CalcGrpc`) | Không báo lỗi biên dịch nhưng kết quả tính bị đảo ngược | `Subtract(10, 3) = -7` (lẽ ra `7`) | Trên dây chỉ truyền số thứ tự trường, đổi số làm hai bên đọc lệch |
| Gửi JSON thiếu trường `answerText` | Trước khi sửa sẽ lỗi `500 ArgumentNullException` vì Protobuf không nhận `null` | Sau khi sửa `request.AnswerText ?? ""` trả `200` (3 điểm) | Chuỗi trong Protobuf không cho phép `null`, cần gán mặc định rỗng ở API biên |

# Bài 5: Giao tiếp giữa các dịch vụ với gRPC (CalcGrpc & EduSubmit gRPC)

## 1. Trả lời 5 câu hỏi thiết kế gRPC cho EduSubmit
1. **Ranh giới:** `Submission.GrpcApi` (cổng 5000) là API hướng máy khách (REST/JSON) giao tiếp với bên ngoài; bên trong nội bộ, `Submission.GrpcApi` gọi sang `Grading.GrpcService` (cổng 5101) qua gRPC đồng bộ để nhận điểm trả ngay cho sinh viên.
2. **Thủ tục:** Sử dụng kiểu gọi **Unary** cho `GradeSubmission` (chấm 1 bài) và `GetSubmissionHistory` (lấy lịch sử chấm bài của sinh viên).
3. **Thông điệp:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest`: `student_id = 1` -> trả về `HistoryReply` gồm `student_id = 1` và danh sách `repeated GradeRecord records = 2`.
4. **Lỗi và thời gian:** Đặt `deadline` là 3 giây cho lời gọi nội bộ. Nếu dịch vụ chấm tắt hoặc quá hạn (`RpcException`), `Submission.GrpcApi` bắt lỗi và trả mã **HTTP 503** rõ ràng thay vì 500.
5. **Kết nối:** Tệp `grading.proto` đặt tại `Grading.GrpcService/Protos/`. Máy chủ dùng `GrpcServices="Server"`, trong khi `Submission.GrpcApi` và `Submission.GrpcClient` trỏ tới file này với `GrpcServices="Client"`. Địa chỉ `http://localhost:5101` được cấu hình qua `appsettings.json` (`GradingUrl`).

## 2. Phân biệt API ngoài / trong và vai trò Server / Client
- **API ngoài (REST/GraphQL):** Dùng JSON văn bản dễ đọc, hỗ trợ trình duyệt/di động, ưu tiên tính tương thích và dễ gỡ lỗi.
- **API trong (gRPC):** Dùng HTTP/2 + Protobuf nhị phân, tốc độ cao, gói tin gọn, kiểm tra kiểu chặt chẽ lúc biên dịch, không cho trình duyệt gọi trực tiếp.
- **Vai trò `GrpcServices`:** Khai báo `Server` sinh ra lớp cơ sở (`GradingServiceBase`) để máy chủ kế thừa và cài đặt logic; khai báo `Client` sinh ra lớp đại diện (`GradingServiceClient`) và mã đóng gói/mở gói để phía gọi sử dụng như gọi hàm cục bộ.

## 3. So sánh kích thước JSON và Protobuf
| Tiêu chí đo | REST / JSON | gRPC / Protobuf | Giải thích |
| :--- | :---: | :---: | :--- |
| **Nội dung 1 yêu cầu** | 134 Byte | 79 Byte (59%) | Protobuf không truyền tên trường (như `"submissionId"`), chỉ truyền số thứ tự trường + kiểu dữ liệu dưới dạng nhị phân. |
| **Nội dung 1 phản hồi** | 127 Byte | 84 Byte (66%) | Lược bỏ toàn bộ khóa JSON và dấu ngoặc kép/ngoặc nhọn. |
| **Tổng 1 cặp gọi** | 261 Byte | 163 Byte (62%) | Tiết kiệm ~38% băng thông dữ liệu thuần. |

## 4. Bảng kết quả "Phá thử" (Dự đoán -> Thực tế -> Giải thích)
| Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích nguyên nhân |
| :--- | :--- | :--- | :--- |
| Mở `http://localhost:5101` bằng trình duyệt | Trình duyệt báo lỗi không hỗ trợ giao thức | Trình duyệt hiển thị lỗi HTTP 400 (`HTTP/2 only endpoint`) | Dịch vụ gRPC chỉ nói chuyện qua HTTP/2, còn trình duyệt gửi yêu cầu mặc định qua HTTP/1.1. |
| Xóa khối `"Kestrel"` (`Protocols: Http2`) ở Server | Máy khách không kết nối được | Báo lỗi `Internal` / `HTTP_1_1_REQUIRED` (API trả 503) | Khi chạy `http://` không có TLS, Kestrel mặc định không bật HTTP/2 nếu không cấu hình ép buộc. |
| Tắt cửa sổ `Grading.GrpcService` rồi gửi bài qua cổng 5000 | API báo lỗi không gọi được dịch vụ chấm | API trả mã **503** (`gRPC Unavailable: Error connecting to subchannel`) | Dịch vụ nội bộ ngừng hoạt động, API biên bắt `RpcException` và chuyển thành 503 an toàn. |
| Đổi số thứ tự trường trong `.proto` của Client (`a = 2; b = 1`) | Kết quả tính toán bị đảo ngược | `Subtract(10, 3)` trả về `-7` thay vì `7` | Trên đường truyền chỉ gửi số thứ tự trường chứ không gửi tên biến nên hai bên đọc nhầm giá trị của nhau. |
| Gửi JSON thiếu trường `answerText` ở code gốc | Lỗi Null ở phía C# | Gặp `ArgumentNullException` (đã sửa bằng `request.AnswerText ?? ""`) | Kiểu `string` trong Protobuf không chấp nhận giá trị `null`, bắt buộc phải gán chuỗi rỗng mặc định. |
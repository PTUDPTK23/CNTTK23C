# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

- **Họ và tên:** Nguyễn Mạnh Kiên
- **Mã sinh viên:** `dtc245200598`
- **Tài khoản GitHub:** `dtc245200598-alt`

## 1. Năm câu hỏi thiết kế gRPC cho EduSubmit
1. **Ranh giới:** `Submission.GrpcApi` (cổng ngoài REST) nhận yêu cầu từ máy khách rồi gọi đồng bộ vào dịch vụ nội bộ `Grading.GrpcService` qua gRPC để nhận điểm trả về ngay cho sinh viên.
2. **Thủ tục:** `GradeSubmission` (unary) và `GetSubmissionHistory` (unary - BT1).
3. **Thông điệp:** `GradeSubmissionRequest` (`submission_id=1`, `assignment_id=2`, `student_id=3`, `answer_text=4`) và `GradeSubmissionReply` (`submission_id=1`, `score=2`, `feedback=3`, `grader=4`).
4. **Lỗi và thời gian:** Đặt `deadline` 3 giây và truyền `HttpContext.RequestAborted`; khi dịch vụ chấm tắt hoặc quá hạn thì bắt `RpcException` và trả về mã HTTP `503 Service Unavailable`.
5. **Kết nối:** Đọc `"GradingUrl"` (`http://localhost:5101`) từ `appsettings.json`, đăng ký `GrpcChannel` dạng `AddSingleton`.

## 2. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?
- `GrpcServices="Server"` ở `Grading.GrpcService` sinh ra lớp cơ sở `GradingServiceBase` để dịch vụ chấm kế thừa và ghi đè logic xử lý.
- `GrpcServices="Client"` ở `Submission.GrpcApi` và `Submission.GrpcClient` sinh ra `GradingServiceClient` (client stub) để gọi thủ tục từ xa qua `GrpcChannel`.

## 3. Phân biệt API hướng máy khách (bên ngoài) và API nội bộ (bên trong)
- **API hướng máy khách (`Submission.GrpcApi`):** Dùng REST + JSON qua HTTP/1.1 hoặc HTTP/2, văn bản dễ đọc và gỡ lỗi cho trình duyệt, ứng dụng di động.
- **API nội bộ (`Grading.GrpcService`):** Dùng gRPC + Protobuf nhị phân qua HTTP/2, hợp đồng `.proto` chặt chẽ, tối ưu hiệu năng giữa các dịch vụ sau tường lửa.

## 4. Số đo kích thước & thời gian: REST/JSON so với gRPC/Protobuf
| Chỉ số | REST / JSON | gRPC / Protobuf | Giải thích |
| :--- | :---: | :---: | :--- |
| **1 Request** | `134 B` | `79 B` (59%) | Protobuf chỉ truyền số thứ tự trường (`1, 2, 3, 4`), bỏ qua tên trường văn bản. |
| **1 Response** | `127 B` | `84 B` (66%) | Giảm dung lượng nhờ không lặp lại tên thuộc tính JSON. |
| **Tổng 1 cặp** | `261 B` | `163 B` (62%) | Nhỏ gọn hơn ~38% ở phần nội dung gói tin. |
| **100 lần gọi (cùng máy)** | `~35-75 ms` | `~55-68 ms` | Với gói nhỏ chạy localhost, gRPC không nhanh hơn do chi phí khung HTTP/2; ưu thế chỉ rõ khi qua mạng thật, tải lớn hoặc streaming. |

- **Sửa lỗi thiếu `answerText`:** Kiểm tra `request.AnswerText is null` tại `POST /api/submissions` để trả về `400 Bad Request` thay vì ném `ArgumentNullException` (500) khi gán `null` vào chuỗi Protobuf.

## 5. Bảng kết quả Phá thử (Dự đoán trước — Chạy sau)
| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Mở `http://localhost:5101` bằng trình duyệt | Báo lỗi không hỗ trợ HTTP/1.1 | HTTP 400: *"HTTP/1.x request was sent to an HTTP/2 only endpoint"* | Trình duyệt mặc định dùng HTTP/1.1 cho `http://`, còn máy chủ gRPC chỉ nghe HTTP/2. |
| Xóa khối `Kestrel` (`Protocols: Http2`) | Mất kết nối HTTP/2 | API trả `503` (`gRPC Internal: HTTP_1_1_REQUIRED`) | Chạy `http://` không TLS bắt buộc phải cấu hình ép Kestrel dùng `Http2`. |
| Tắt `Grading.GrpcService` (`:5101`) rồi gửi bài | API `:5000` trả về lỗi 503 | Nhận `503 Service Unavailable` (`gRPC Unavailable`) | API biên bắt được `RpcException` và chuyển thành mã 503 rõ ràng. |
| Đổi số thứ tự trường `a=2; b=1` ở Client `.proto` | Kết quả phép trừ/chia bị đảo ngược | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` | Trên dây mạng chỉ truyền số thứ tự trường, không truyền tên biến. |
| Đổi tên trường `so_thu_nhat = 1` ở Client `.proto` | Vẫn chạy đúng kết quả | `Subtract(10, 3) = 7` | Tên trường không đi trên dây nên không ảnh hưởng tương thích nhị phân. |

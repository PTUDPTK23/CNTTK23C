# Bài 5: EduSubmit gRPC (`GrpcSubmissionSystem`)
- **Họ và tên:** Nguyễn Trọng Nhuận
- **Mã sinh viên:** `dtc245200568`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây

Hệ thống EduSubmit được tách thành 2 dịch vụ giao tiếp nội bộ qua **gRPC** và 1 client console đo kích thước gói tin:

- `Grading.GrpcService` (cổng `5101`, HTTP/2): dịch vụ chấm bài gRPC nội bộ.
- `Submission.GrpcApi` (cổng `5000`, REST/JSON): API biên ngoài tiếp nhận bài nộp từ sinh viên và gọi gRPC sang `Grading.GrpcService`.
- `Submission.GrpcClient` (console): gọi gRPC trực tiếp tới cổng `5101`, so sánh kích thước JSON vs Protobuf và kiểm thử BT1 `GetSubmissionHistory`.

---

## 1. Năm câu hỏi thiết kế gRPC

1. **Ranh giới:** `Submission.GrpcApi` đứng ở biên ngoài nhận REST/JSON từ máy khách; giao tiếp nội bộ từ `Submission.GrpcApi` sang `Grading.GrpcService` dùng gRPC. Vì sinh viên cần nhận điểm ngay sau khi nộp nên dùng RPC đồng bộ (unary).
2. **Thủ tục:** `GradeSubmission` (unary) để chấm 1 bài nộp; BT1 `GetSubmissionHistory` (unary) trả danh sách lịch sử chấm; BT2 `WatchSubmissions` (server streaming) đẩy các bài vừa chấm theo thời gian thực.
3. **Thông điệp:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `GradeRecord` (BT1/BT2): `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`.
4. **Lỗi và thời gian:** Đặt `deadline` 3 giây và truyền `HttpContext.RequestAborted` cho mọi lời gọi gRPC nội bộ. Khi dịch vụ chấm tắt hoặc quá hạn (`RpcException`), API biên trả `503 Service Unavailable` rõ ràng thay vì `500`. Khi thiếu `answerText`, API trả `400 Bad Request` thay vì để `ArgumentNullException` (500).
5. **Kết nối:** Đọc địa chỉ dịch vụ chấm từ cấu hình `GradingUrl` (`http://localhost:5101`) trong `appsettings.json`, đăng ký `GrpcChannel` và `GradingServiceClient` dạng `Singleton` trong DI. Tệp hợp đồng `grading.proto` đặt duy nhất tại `Grading.GrpcService/Protos/grading.proto`.

---

## 2. Vì sao phân tách `GrpcServices="Server"` và `GrpcServices="Client"`?

- `Grading.GrpcService` là **máy chủ gRPC**, khai báo `GrpcServices="Server"` để `Grpc.Tools` sinh lớp cơ sở `GradingService.GradingServiceBase` cho dịch vụ kế thừa và `override`.
- `Submission.GrpcApi` (dù là Web API) và `Submission.GrpcClient` đều là **bên gọi gRPC**, nên khai báo `GrpcServices="Client"` để sinh lớp `GradingService.GradingServiceClient` dùng để gọi thủ tục từ xa.
- Cả hai phía trỏ chung về 1 tệp `grading.proto` duy nhất để đảm bảo kiểm tra kiểu ngay lúc biên dịch.

---

## 3. API biên ngoài (REST) vs API nội bộ (gRPC)

| Tiêu chí | API biên ngoài (`Submission.GrpcApi`) | API nội bộ (`Grading.GrpcService`) |
| --- | --- | --- |
| Giao thức & định dạng | HTTP/1.1 + JSON | HTTP/2 + Protobuf nhị phân |
| Đối tượng gọi | Trình duyệt, mobile, REST Client | Các dịch vụ nội bộ phía sau tường lửa |
| Ưu tiên | Dễ dùng, dễ gỡ lỗi, tương thích ngược | Hiệu năng, gói tin gọn, hợp đồng chặt, streaming |

---

## 4. So sánh kích thước JSON và Protobuf

Đo trực tiếp trên cùng một bài nộp (`submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`, `answerText` 60 ký tự) từ `Submission.GrpcClient`:

| Gói tin | JSON (REST) | Protobuf (+ 5 byte khung gRPC) | Tỷ lệ |
| --- | --- | --- | --- |
| Yêu cầu (`GradeSubmissionRequest`) | 134 byte | 79 byte | ~59.0% |
| Phản hồi (`GradeSubmissionReply`) | 127 byte | 84 byte | ~66.1% |
| **Tổng cộng** | **261 byte** | **163 byte** | **~62.5%** |

**Giải thích:** Protobuf không gửi tên trường (`submissionId`, `assignmentId`, `studentId`, `answerText`) mà chỉ gửi **số thứ tự trường (field number)** kèm kiểu dữ liệu và giá trị nhị phân. Phần lớn dung lượng còn lại là chuỗi văn bản `answerText` và `feedback`.

---

## 5. Bảng phá thử

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| Tắt `Grading.GrpcService` rồi gọi `POST /api/submissions` | API không kết nối được và trả lỗi 503 | Trả `503` với thông điệp `gRPC Unavailable: Error connecting to subchannel.` | `Submission.GrpcApi` bắt `RpcException` và chuyển thành HTTP 503 rõ ràng |
| Gửi JSON thiếu `answerText` (trước khi sửa) | Lỗi 500 do Protobuf không nhận chuỗi `null` | `500 ArgumentNullException` (sau khi sửa trả `400 Bad Request`) | Trường `string` trong Protobuf không chấp nhận `null`, cần kiểm tra đầu vào ở API biên |
| Mở `http://localhost:5101` bằng trình duyệt | Trình duyệt bị từ chối vì chỉ dùng HTTP/1.1 | `400` (`HTTP/1.x request ... HTTP/2 only endpoint`) | Dịch vụ gRPC cấu hình Kestrel chỉ nói HTTP/2 |
| Xóa khối `"Kestrel"` trong `Grading.GrpcService/appsettings.json` | Gọi gRPC không TLS bị lỗi giao thức | API trả `503` (`gRPC Internal ... HTTP_1_1_REQUIRED`) | Chạy `http://` không TLS bắt buộc phải ép `"Protocols": "Http2"` |

---

## 6. Cách chạy

```powershell
# Cửa sổ 1: chạy dịch vụ chấm gRPC (cổng 5101)
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2: chạy API nộp bài REST (cổng 5000)
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3: gửi bài qua REST bằng PowerShell
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'

# Hoặc chạy client console gọi trực tiếp gRPC & đo kích thước
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101
```
Ảnh minh chứng :
![alt text](<Ảnh chụp màn hình 2026-12-10 142227.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142243.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142258.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142348.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142403.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142454.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142531.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142547.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142643.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 142700.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 145935.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 150142.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 150147.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 150236.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 151733.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 154733.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 154737.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 155106.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 155733.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161611.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161626.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161636.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161644.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161654.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161659.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161716.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161721.png>)
![alt text](<Ảnh chụp màn hình 2026-12-10 161040.png>)

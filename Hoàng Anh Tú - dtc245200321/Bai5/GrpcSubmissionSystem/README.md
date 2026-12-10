# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

**Họ tên:** Hoàng Anh Tú  
**MSSV:** DTC245200321  
**Lớp:** CNTT K23C

## Phần 3 - EduSubmit gRPC

Submission.GrpcApi nhận REST/JSON từ máy khách, chuyển request thành Protobuf rồi gọi Grading.GrpcService qua gRPC/HTTP/2. API chờ kết quả chấm để trả JSON về. Hợp đồng gRPC nằm tại `src/Grading.GrpcService/Protos/grading.proto` và được sinh cho cả server lẫn hai client.

## Chạy chương trình

Yêu cầu .NET SDK 11. Mở ba terminal tại thư mục `GrpcSubmissionSystem`.

Terminal 1 - dịch vụ chấm (gRPC, cổng 5101):

```powershell
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
```

Terminal 2 - API nộp bài (REST, cổng 5000):

```powershell
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
```

Terminal 3 - gọi gRPC trực tiếp và xem lịch sử/ước lượng kích thước payload:

```powershell
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101
```

Build solution:

```powershell
dotnet build GrpcSubmissionSystem.slnx
```

Mở `requests.http` để thử các ca REST. Bài nộp hợp lệ trả điểm và `grader = Grading.GrpcService`; dừng dịch vụ chấm rồi gửi lại sẽ khiến API trả 503. Dữ liệu lịch sử lưu trong bộ nhớ của tiến trình grading, nên mất khi khởi động lại dịch vụ.

## Năm câu hỏi thiết kế gRPC

1. **Ranh giới giao tiếp:** trình duyệt/ứng dụng ngoài chỉ gọi REST của Submission.GrpcApi; các dịch vụ nội bộ gọi gRPC. API chờ kết quả chấm để phản hồi đồng bộ.
2. **Thủ tục:** `GradeSubmission` là unary vì một bài gửi vào và một kết quả điểm trả về. `GetSubmissionHistory` cũng unary; `WatchSubmissions` dùng server streaming để nhận nhiều bài vừa chấm.
3. **Thông điệp:** request gồm `submission_id=1`, `assignment_id=2`, `student_id=3`, `answer_text=4`; reply gồm `submission_id=1`, `score=2`, `feedback=3`, `grader=4`. BT1 dùng `HistoryRequest.student_id=1`, `HistoryReply.student_id=1` và `records=2`; mỗi `GradeRecord` giữ số trường theo hợp đồng trong proto.
4. **Lỗi và thời gian:** lời gọi nội bộ đặt deadline 3 giây. API đổi lỗi gRPC nội bộ, hết hạn hoặc không kết nối thành HTTP 503; dữ liệu đầu vào REST thiếu được trả HTTP 400.
5. **Kết nối và sinh mã:** API đọc `GradingUrl` từ appsettings, giữ một `GrpcChannel` dùng chung qua DI. Server sinh `GradingServiceBase`; API và console sinh `GradingServiceClient` từ cùng proto.

Không đổi field number hoặc kiểu của trường đã phát hành. Khi cần mở rộng hợp đồng, thêm trường mới với số chưa dùng.

## So sánh nội dung request

Client console tuần tự hóa cùng dữ liệu thành JSON UTF-8 và đo `CalculateSize()` của Protobuf. Phần gRPC hiển thị thêm 5 byte prefix message; đây là ước lượng payload, chưa gồm HTTP/2 headers. Kích thước thực tế phụ thuộc nội dung và cách serialize JSON; số trong ví dụ lớp là JSON khoảng 134 byte và Protobuf 79 byte. Payload Protobuf nhỏ hơn do không gửi tên trường, nhưng số byte nhỏ hơn không đảm bảo thời gian luôn nhanh hơn trên máy cục bộ.

## Các ca phá thử

| Thao tác | Kết quả dự kiến | Giải thích |
|---|---|---|
| Dừng Grading.GrpcService rồi POST bài hợp lệ | HTTP 503, gRPC `Unavailable` | API bắt `RpcException` và ánh xạ lỗi dịch vụ nội bộ. |
| Đặt `GradingUrl` thành cổng không mở | HTTP 503 | Client không kết nối được tới server gRPC. |
| Bỏ `answerText` khỏi JSON | HTTP 400 | API kiểm tra đầu vào trước khi tạo message Protobuf. |
| Gửi JSON lỗi cú pháp | HTTP 400 | ASP.NET Core không thể bind body thành DTO. |
| Mở cổng 5101 trong trình duyệt | HTTP 400 / HTTP/2 only | Endpoint 5101 chỉ phục vụ gRPC qua HTTP/2. |
| Đổi `GrpcServices="Client"` thành `Server` trong API | Lỗi build, thiếu client stub | Tùy chọn này quyết định loại mã được sinh. |

## Kết quả chạy đã ghi nhận

Console gRPC trả `score=8`, sau đó `GetSubmissionHistory(SV001)` trả một bản ghi. Với cùng request mẫu, JSON body là 134 byte; Protobuf là 74 byte, cộng 5 byte prefix gRPC thành 79 byte (chưa tính HTTP/2 headers).

POST `/api/submissions` trả HTTP 200 với `grader: "Grading.GrpcService"`; GET `/api/submissions/history/SV002` trả lại bài vừa chấm. Khi tắt dịch vụ cổng 5101, API chuyển lỗi nội bộ thành HTTP 503.

## Ảnh minh chứng

Xem [8 ảnh minh chứng từng bước](images/README.md).

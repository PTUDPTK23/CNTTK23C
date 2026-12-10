# Bài 5: Giao tiếp giữa các dịch vụ với gRPC (CalcGrpc & EduSubmit gRPC)

Thư mục `Bai5` gồm hai solution hoàn chỉnh theo nội dung Bài 5 (.NET 10):

- `CalcGrpc/`: Ví dụ nền tảng `Calculator` với Unary RPC (`Add`, `Subtract`, `Multiply`, `Divide`, `Sqrt`), Server Streaming (`MultiplicationTable`, `Countdown`), xử lý lỗi `RpcException`, `Deadline` và `CancellationToken`.
- `GrpcSubmissionSystem/`: Hệ thống EduSubmit tách thành 2 dịch vụ:
  - `Grading.GrpcService` (cổng `5101`, HTTP/2 gRPC): chấm bài và lưu lịch sử trong bộ nhớ, hỗ trợ `GradeSubmission` (Unary), `GetSubmissionHistory` (BT1 - Unary) và `WatchSubmissions` (BT2 - Server Streaming).
  - `Submission.GrpcApi` (cổng `5000`, REST/JSON): nhận request từ ngoài qua REST, chuyển đổi sang Protobuf để gọi gRPC vào `Grading.GrpcService`, cung cấp thêm `GET /api/submissions/{studentId}/history` và `POST /api/grading` (BT3).
  - `Submission.GrpcClient`: console gọi gRPC trực tiếp, đo kích thước JSON vs Protobuf, kiểm thử BT1, BT2 và benchmark 100 lần REST vs gRPC (BT3).
  - `src/Grading.GrpcService/Protos/notification.proto`: thiết kế hợp đồng thông báo (BT4).

---

## 1. Hướng dẫn chạy & kiểm thử

### A. Chạy `CalcGrpc` (Phần 2)

Mở 2 terminal tại `Bai5/CalcGrpc`:

```powershell
# Terminal 1 - Máy chủ gRPC (cổng 5200)
dotnet run --project src/CalcGrpcService --urls http://localhost:5200

# Terminal 2 - Máy khách Console
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

### B. Chạy `GrpcSubmissionSystem` (Phần 3)

Mở 3 terminal tại `Bai5/GrpcSubmissionSystem`:

```powershell
# Terminal 1 - Dịch vụ chấm bài gRPC (cổng 5101)
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Terminal 2 - API nộp bài REST -> gRPC (cổng 5000)
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Terminal 3 - Gửi bài bằng PowerShell hoặc chạy Console Client
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'

dotnet run --project src/Submission.GrpcClient -- http://localhost:5101 http://localhost:5000
```

Có thể mở [requests.http](GrpcSubmissionSystem/requests.http) bằng tiện ích REST Client trong VS Code để gửi các ca kiểm thử REST ở cổng `5000`.

---

## 2. Thiết kế - 5 câu hỏi gRPC cho EduSubmit

1. **Ranh giới:** `Submission.GrpcApi` đóng vai trò cổng biên ngoài (nhận REST/JSON từ trình duyệt, ứng dụng hoặc REST Client ở cổng `5000`) và gọi nội bộ sang `Grading.GrpcService` (cổng `5101`) qua gRPC. Do API cần trả điểm ngay cho sinh viên sau khi nộp bài nên lời gọi này dùng mô hình RPC đồng bộ về logic (`await`).
2. **Thủ tục:** Các thủ tục đặt tên theo động từ trong `service GradingService`:
   - `GradeSubmission`: kiểu **Unary** (1 bài nộp -> 1 kết quả chấm).
   - `GetSubmissionHistory` (BT1): kiểu **Unary** (1 `student_id` -> 1 danh sách `GradeRecord`).
   - `WatchSubmissions` (BT2): kiểu **Server Streaming** (1 yêu cầu đăng ký -> nhiều sự kiện `GradeRecord` đẩy về theo thời gian thực).
3. **Thông điệp:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest` (`student_id = 1`), `HistoryReply` (`student_id = 1`, `repeated GradeRecord records = 2`), `GradeRecord` (`submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`).
4. **Lỗi và thời gian:** Đặt `deadline: DateTime.UtcNow.AddSeconds(3)` và truyền `httpContext.RequestAborted` xuống lời gọi gRPC. Khi dữ liệu không hợp lệ (`student_id` rỗng ở BT1), dịch vụ ném `RpcException` với `StatusCode.InvalidArgument`. Khi dịch vụ chấm bị tắt hoặc quá hạn (`Unavailable` / `DeadlineExceeded`), `Submission.GrpcApi` bắt `RpcException` và trả về HTTP `503 Service Unavailable` rõ ràng thay vì `500`.
5. **Kết nối:** Tệp hợp đồng `grading.proto` đặt duy nhất tại `src/Grading.GrpcService/Protos/grading.proto`. `Grading.GrpcService` sinh mã phía `Server`; `Submission.GrpcApi` và `Submission.GrpcClient` trỏ tới cùng tệp đó để sinh mã phía `Client`. `Submission.GrpcApi` đọc `"GradingUrl"` từ `appsettings.json` (`http://localhost:5101`) và đăng ký `GrpcChannel` cùng `GradingService.GradingServiceClient` dạng `Singleton` trong DI.

---

## 3. Giải thích kỹ thuật

### Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?

- `Grpc.Tools` biên dịch tệp `.proto` thành mã C# trong thư mục `obj/` khi `dotnet build`:
  - `GrpcServices="Server"` sinh các lớp message và lớp trừu tượng `GradingService.GradingServiceBase` để `Grading.GrpcService` kế thừa và `override` phần xử lý nghiệp vụ.
  - `GrpcServices="Client"` sinh các lớp message và lớp `GradingService.GradingServiceClient` (client stub) để `Submission.GrpcApi` và `Submission.GrpcClient` khởi tạo qua `GrpcChannel` và gọi hàm từ xa.
- `Submission.GrpcApi` dù là một Web API (`Microsoft.NET.Sdk.Web`) vẫn cài bộ gói máy khách gRPC (`Google.Protobuf`, `Grpc.Net.Client`, `Grpc.Tools`) và khai báo `GrpcServices="Client"` vì ở phía sau tường lửa nó là bên **gọi** dịch vụ chấm bài.

### Phân biệt API hướng máy khách (cửa trước) và API nội bộ (cửa sau)

| Tiêu chí | API hướng máy khách (`Submission.GrpcApi`) | API nội bộ (`Grading.GrpcService`) |
| --- | --- | --- |
| Đối tượng gọi | Trình duyệt, mobile app, REST Client, bên thứ ba | Các dịch vụ nội bộ trong hệ thống |
| Giao thức & định dạng | HTTP/1.1 hoặc HTTP/2 + JSON văn bản | HTTP/2 + Protobuf nhị phân |
| Hợp đồng | Endpoint REST + JSON DTO | Tệp `.proto`, sinh mã và kiểm tra kiểu lúc biên dịch |
| Lý do không để trình duyệt gọi thẳng gRPC | Trình duyệt dùng HTTP/1.1 hoặc thiếu gRPC native (mở `http://localhost:5101` bị `400 HTTP/2 only`), khó gỡ lỗi trực tiếp và làm lộ dịch vụ nội bộ | Tối ưu băng thông, hợp đồng chặt, hỗ trợ deadline, hủy và streaming giữa các service |

### So sánh kích thước & hiệu năng JSON (REST) so với Protobuf (gRPC)

Số liệu mẫu khi chạy với bài nộp `submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`, `answerText = "gRPC dung hop dong .proto de tao client stub va server stub."`:

| Phép đo | REST / JSON | gRPC / Protobuf | Giải thích |
| --- | --- | --- | --- |
| Nội dung 1 yêu cầu (`GradeSubmissionRequest`) | `134 B` | `79 B` (`59%`) | Protobuf không gửi tên trường (`submissionId`, `answerText`...), chỉ gửi số thứ tự trường + giá trị + 5 byte khung gRPC |
| 100 lần gọi cùng máy (đo byte trên socket, BT3) | `56 200 B` (`27 200` gửi + `29 000` nhận) | `43 841 B` (`32 190` gửi + `11 651` nhận, **`78%`**) | Khi tính cả header HTTP/2 và khung gRPC trên mạng thực, mức chênh lệch thu hẹp lại từ `59%` (payload) lên `78%` (cả kết nối) |
| Thời gian 100 lần gọi trên cùng máy | `23 ms` | `27 ms` | Với gói tin nhỏ trên `localhost`, chi phí mạng gần bằng 0 nên gRPC không tự động nhanh hơn; lợi thế của gRPC thể hiện rõ khi qua mạng thật, payload lớn, gọi song song (multiplexing) hoặc streaming |

*(Số đo thực tế của máy sẽ được in trực tiếp khi chạy `Submission.GrpcClient`.)*

### Sửa lỗi "thiếu answerText" (Slide 59)

Trong code gốc của giáo trình, khi client gửi JSON thiếu trường `answerText`, C# bind `request.AnswerText` thành `null`. Khi gán vào `GradeSubmissionRequest.AnswerText` của Protobuf (không chấp nhận `null`), thư viện ném `ArgumentNullException` làm API trả về `500 Internal Server Error`.

Trong bản hiện tại, `POST /api/submissions` kiểm tra `if (request.AnswerText is null)` và trả về **`400 Bad Request`** (`{"error": "Thieu truong answerText."}`) để báo rõ cho client thay vì sập với lỗi `500`.

### BT4: Thiết kế `notification.proto`

Tệp [notification.proto](GrpcSubmissionSystem/src/Grading.GrpcService/Protos/notification.proto) định nghĩa:

- `rpc SendNotification (SendNotificationRequest) returns (SendNotificationReply);` -> chọn **Unary** vì bên gọi chỉ gửi một thông báo và cần biết kết quả xác nhận đã tiếp nhận (`notification_id`, `accepted`).
- `rpc WatchNotifications (WatchNotificationsRequest) returns (stream Notification);` -> chọn **Server Streaming** vì client chỉ đăng ký một lần theo `student_id`, sau đó máy chủ đẩy liên tục các thông báo mới phát sinh.
- `enum NotificationKind` luôn bắt đầu bằng `NOTIFICATION_KIND_UNSPECIFIED = 0;` đúng quy chuẩn `proto3`.

---

## 4. Bảng Phá thử (dự đoán trước, chạy sau)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
| --- | --- | --- | --- |
| Mở `http://localhost:5101` (hoặc `:5200`) bằng trình duyệt | Trình duyệt không kết nối gRPC được và báo lỗi giao thức HTTP | Nhận lỗi `400`: `"An HTTP/1.x request was sent to an HTTP/2 only endpoint"` | Dịch vụ gRPC được cấu hình chỉ nghe HTTP/2, trong khi trình duyệt gửi yêu cầu HTTP/1.1 |
| Xóa khối `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }` trong `appsettings.json` khi chạy `http://` | Client gRPC không gọi được vì thiếu HTTP/2 không TLS | Client nhận `RpcException` với `StatusCode.Internal` (`HTTP_1_1_REQUIRED`) | Chạy `http://` không có TLS thì Kestrel mặc định dùng HTTP/1.1 nếu không ép `Http2` |
| Tắt `Grading.GrpcService` (cổng `5101`) rồi gửi `POST /api/submissions` | `Submission.GrpcApi` không kết nối được và trả về lỗi `503` | API trả HTTP `503 Service Unavailable` kèm `"gRPC Unavailable: Error connecting to subchannel."` | `Submission.GrpcApi` bắt `RpcException` và chuyển thành HTTP `503` cho client ngoài |
| Trong `.proto` phía client, đổi số thứ tự trường của `CalcRequest` (`a = 2; b = 1`) rồi gọi `Subtract(10, 3)` | Kết quả sẽ bị đảo ngược thành `-7` mà không báo lỗi | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` | Tên trường không đi trên dây, chỉ số thứ tự đi trên dây; đổi số làm sai dữ liệu im lặng |
| Trong `.proto` phía client, đổi tên `a` thành `so_thu_nhat` (giữ nguyên số `= 1`) | Kết quả vẫn đúng vì số thứ tự không đổi | `Subtract(10, 3) = 7` | Protobuf chỉ định danh trường qua số thứ tự; đổi tên không ảnh hưởng định dạng truyền |
| Đặt `GrpcServices="Server"` trong `Submission.GrpcApi.csproj` | Build lỗi vì không sinh ra `GradingServiceClient` | Lỗi biên dịch `CS0234` / không tìm thấy `GradingService.GradingServiceClient` | `GrpcServices="Server"` chỉ sinh lớp cơ sở `GradingServiceBase`, không sinh client stub |

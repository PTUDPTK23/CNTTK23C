# GrpcSubmissionSystem (EduSubmit gRPC · Phần 3 · Bài 5)

Hệ thống nộp và chấm bài **EduSubmit** được tách thành hai dịch vụ giao tiếp nội bộ qua gRPC:
- **Cửa trước (Client-facing)**: `Submission.GrpcApi` (cổng `5000`) nhận REST/JSON từ người dùng (`POST /api/submissions`), đổi sang Protobuf để gọi dịch vụ chấm, rồi trả JSON về cho máy khách.
- **Bên trong (Internal)**: `Grading.GrpcService` (cổng `5101`, HTTP/2) nhận lời gọi gRPC, chấm bài theo độ dài câu trả lời, lưu lịch sử theo `student_id` (BT1) và đẩy cập nhật thời gian thực qua `server streaming` (BT2).
- **Máy khách thử nghiệm & đo đạc**: `Submission.GrpcClient` gọi trực tiếp gRPC ở cổng `5101`, đo kích thước JSON vs Protobuf, kiểm thử BT1 (`GetSubmissionHistory`), BT2 (`WatchSubmissions`) và chạy benchmark 100 lần gọi REST vs gRPC (BT3).

## Cấu trúc thư mục

- `GrpcSubmissionSystem.slnx`: Solution gồm 3 project
- `src/Grading.GrpcService/Protos/grading.proto`: Hợp đồng gRPC dùng chung (`GradeSubmission`, `GetSubmissionHistory`, `WatchSubmissions`)
- `src/Grading.GrpcService/Services/GradingService.cs`: Hiện thực dịch vụ chấm bài, lịch sử (BT1) và luồng theo dõi (BT2)
- `src/Grading.GrpcService/Services/GradingStore.cs`: Kho lưu lịch sử theo `student_id` và `Channel<GradeRecord>` cho `WatchSubmissions`
- `src/Submission.GrpcApi/Program.cs`: API cổng REST (`GET /`, `POST /api/submissions`, và `POST /api/grading` cho BT3)
- `src/Submission.GrpcClient/Program.cs`: Máy khách console gọi trực tiếp gRPC, đo byte nội dung, kiểm thử BT1/BT2 và đo 100 lần gọi BT3
- `Protos/notification.proto`: Thiết kế hợp đồng gRPC cho dịch vụ thông báo (BT4)
- `requests.http`: 10 ca kiểm thử HTTP cho REST Client ở cổng `5000`

## Cách chạy

```powershell
# Cửa sổ 1 - Dịch vụ chấm gRPC (cổng 5101, HTTP/2)
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2 - API nộp bài REST -> gRPC (cổng 5000)
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3 - Gửi bài bằng PowerShell qua REST
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'

# Hoặc chạy máy khách console gọi trực tiếp gRPC + BT1/BT2/BT3
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101 http://localhost:5000
```

---

## 1. Năm câu hỏi thiết kế gRPC cho EduSubmit

1. **Ranh giới (Ai gọi ai? Nội bộ hay bên ngoài? Có cần chờ kết quả không?)**
   - Người dùng/trình duyệt/PowerShell đứng ở biên ngoài chỉ gọi **REST/JSON** tới `Submission.GrpcApi` (cổng `5000`).
   - Phía sau tường lửa, `Submission.GrpcApi` gọi nội bộ sang `Grading.GrpcService` (cổng `5101`) bằng **gRPC/Protobuf**. Vì API nộp bài cần nhận điểm ngay để trả về cho sinh viên trong phản hồi HTTP, đây là lời gọi **RPC đồng bộ về logic** (`await`).
2. **Thủ tục (Tên `rpc` và kiểu gọi)**
   - `GradeSubmission`: kiểu **unary** (1 yêu cầu nộp bài → 1 kết quả điểm).
   - `GetSubmissionHistory` (BT1): kiểu **unary** (1 `student_id` → 1 danh sách `repeated GradeRecord`).
   - `WatchSubmissions` (BT2): kiểu **server streaming** (1 lần đăng ký `student_id` → nhiều `GradeRecord` đẩy về khi có bài mới được chấm).
3. **Thông điệp (`message` và số thứ tự trường)**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest` (`student_id = 1`), `HistoryReply` (`student_id = 1`, `repeated GradeRecord records = 2`), `GradeRecord` (`submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`).
4. **Lỗi và thời gian**
   - Đặt `deadline` **3 giây** và truyền `HttpContext.RequestAborted` vào `GradeSubmissionAsync` để hủy sớm nếu máy khách ngắt kết nối.
   - Khi dịch vụ chấm tắt, quá hạn hoặc lỗi gRPC nội bộ (`RpcException`), `Submission.GrpcApi` bắt lỗi và trả về **HTTP 503 Service Unavailable** kèm chi tiết trạng thái, tránh để lộ lỗi `500`.
   - Thiếu `studentId` hoặc `answerText` ở đầu vào REST trả **HTTP 400 Bad Request**; thiếu `student_id` ở `GetSubmissionHistory`/`WatchSubmissions` ném `StatusCode.InvalidArgument`.
5. **Kết nối và chia sẻ hợp đồng**
   - Tệp hợp đồng gốc `grading.proto` đặt tại `Grading.GrpcService/Protos/grading.proto`.
   - `Submission.GrpcApi` và `Submission.GrpcClient` tham chiếu chung tới tệp đó qua đường dẫn tương đối `..\Grading.GrpcService\Protos\grading.proto`.
   - `Submission.GrpcApi` đọc địa chỉ dịch vụ chấm từ cấu hình `GradingUrl` (`http://localhost:5101`) trong `appsettings.json` và đăng ký `GrpcChannel` + `GradingServiceClient` dạng `Singleton` trong DI.

---

## 2. Giải thích kỹ thuật

### Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?
- Khi `dotnet build` chạy, `Grpc.Tools` đọc cùng một tệp `grading.proto` nhưng sinh ra vai trò khác nhau tùy thuộc tính `GrpcServices`:
  - **`GrpcServices="Server"`** (ở `Grading.GrpcService.csproj`): sinh ra lớp message và lớp trừu tượng **`GradingService.GradingServiceBase`** chứa các phương thức `virtual` để phía máy chủ kế thừa và `override` phần nghiệp vụ chấm bài.
  - **`GrpcServices="Client"`** (ở `Submission.GrpcApi.csproj` và `Submission.GrpcClient.csproj`): sinh ra lớp message và lớp stub **`GradingService.GradingServiceClient`** chứa các phương thức `GradeSubmissionAsync`, `GetSubmissionHistoryAsync`, `WatchSubmissions` để máy khách gọi như gọi hàm cục bộ mà không lộ `GradingServiceBase`.
- Nhờ dùng chung một `.proto`, mọi thay đổi chữ ký hàm hay kiểu trường đều được trình biên dịch kiểm tra ngay lúc build.

### Phân biệt API hướng máy khách (cửa trước) và API nội bộ (bên trong)
| Tiêu chí | API hướng máy khách (`Submission.GrpcApi` `:5000`) | API nội bộ (`Grading.GrpcService` `:5101`) |
|---|---|---|
| Đối tượng gọi | Trình duyệt, app di động, REST Client, PowerShell | Các dịch vụ nội bộ trong hệ thống (`Submission.GrpcApi`) |
| Giao thức & định dạng | HTTP/1.1 hoặc HTTP/2 · JSON văn bản | HTTP/2 bắt buộc · Protobuf nhị phân |
| Hợp đồng & kiểm tra | Tài liệu OpenAPI / JSON linh hoạt, kiểm tra lúc chạy | Tệp `.proto` chặt chẽ, sinh mã kiểm tra lúc biên dịch |
| Ưu tiên thiết kế | Dễ dùng, dễ thử bằng tay, tương thích ngược | Độ trễ thấp, gói tin gọn, hỗ trợ streaming và deadline |

### Sửa lỗi thật của code giáo trình: JSON thiếu `answerText`
- Trong code mẫu gốc của giáo trình, `SubmitAssignmentRequest` để `AnswerText` không kiểm tra `null`; khi người dùng gửi JSON thiếu trường `answerText`, `System.Text.Json` gán `AnswerText = null`, và Protobuf ném `ArgumentNullException` vì kiểu `string` trong Protobuf không chấp nhận `null` → API trả `500 Internal Server Error`.
- **Cách đã sửa trong `Submission.GrpcApi/Program.cs`**: khai báo `string? AnswerText`, kiểm tra `if (request.AnswerText is null)` để trả về **`400 Bad Request`** rõ ràng (`"Truong answerText khong duoc thieu."`), đồng thời dùng `submission.AnswerText ?? string.Empty` trước khi gán vào `GradeSubmissionRequest` để không bao giờ phát sinh `ArgumentNullException`.

---

## 3. Kết quả đo JSON vs Protobuf và bài tập cuối chương

### So sánh kích thước nội dung 1 gói tin (cùng dữ liệu `SV001`, câu trả lời 60 ký tự)
| Thành phần | JSON (REST) | Protobuf (gRPC, gồm 5 B khung) | Tỷ lệ Protobuf / JSON |
|---|---:|---:|---:|
| Yêu cầu (`GradeSubmissionRequest`) | 134 B | 79 B | 59.0% |
| Phản hồi (`GradeSubmissionReply`) | 127 B | 84 B | 66.1% |
| **Tổng (1 lượt gọi)** | **261 B** | **163 B** | **62.5%** |

- **Giải thích**: Protobuf chỉ truyền **số thứ tự trường** (`1`, `2`, `3`, `4`) và độ dài nhị phân thay vì lặp lại toàn bộ tên trường văn bản như `"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`. Phần tiết kiệm lớn nhất rơi vào các trường ngắn, còn chuỗi nội dung `answerText` 60 ký tự giữ nguyên độ dài ở cả hai định dạng.

### BT3 · Đo 100 lần gọi thực tế trên máy (đếm byte thật trên TCP socket qua `SocketsHttpHandler.ConnectCallback`)
Dùng `studentId = "BENCH"` để cả hai đường (`POST /api/grading` ở `:5000` và `GradeSubmissionAsync` ở `:5101`) đều không ghi log và không lưu lịch sử nhằm so sánh công bằng (sau 1 lần warmup mở kết nối):

| Phương thức | Byte gửi | Byte nhận | Tổng byte trên socket | Thời gian 100 lần (localhost) |
|---|---:|---:|---:|---:|
| REST `POST :5000/api/grading` | 27 200 B | 28 500 B | **55 700 B** | 198.85 ms |
| gRPC `GradeSubmissionAsync` `:5101` | 32 390 B | 11 668 B | **44 058 B** | 250.90 ms |
| **Tỷ lệ gRPC / REST** | — | — | **79.1%** | — |

- **Giải thích kết quả đo**:
  1. Tổng byte trên socket của gRPC chỉ bằng **79.1%** so với REST (thu hẹp từ mức 62.5% ở phần thân gói tin do phải tính thêm khung HTTP/2, header `:path`, `content-type: application/grpc` và trailer `grpc-status`).
  2. Chiều nhận của gRPC giảm mạnh (`11 668 B` so với `28 500 B`) nhờ nén header HPACK và phản hồi Protobuf gọn.
  3. Trên cùng một máy (`localhost`) với gói tin nhỏ và gọi tuần tự từng cái một, gRPC không nhanh hơn REST (`250.90 ms` so với `198.85 ms`) vì độ trễ mạng gần bằng 0 và HTTP/2 có chi phí xử lý khung/kênh. Lợi thế tốc độ của gRPC chỉ bộc lộ rõ khi chạy qua mạng thật băng thông hạn chế, gọi song song nhiều luồng trên cùng kết nối TCP (multiplexing), hoặc truyền thông điệp lớn / streaming.

### BT4 · Hợp đồng `Protos/notification.proto`
- `SendNotification` chọn **unary**: dịch vụ gửi thông báo cần nhận phản hồi xác nhận ngay (`notification_id`, `accepted`, `sent_at`) để biết hệ thống thông báo đã tiếp nhận.
- `WatchNotifications` chọn **server streaming**: một dịch vụ hoặc cổng thông báo chỉ cần mở kết nối đăng ký một lần theo `student_id` và nhận liên tục các thông báo mới đẩy xuống theo thời gian thực.
- `enum NotificationKind` luôn đặt `NOTIFICATION_KIND_UNSPECIFIED = 0` để giữ an toàn tương thích ngược nếu máy khách cũ không gửi trường `kind` (Protobuf mặc định giá trị `0`).

---

## 4. Bảng phá thử EduSubmit gRPC

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt `Grading.GrpcService` (`:5101`) rồi gửi `POST /api/submissions` (`:5000`) | API bắt `RpcException` và trả về HTTP `503` | `503 Service Unavailable` (`title: "Dich vu cham bai khong phan hoi"`, `detail: "gRPC DeadlineExceeded: "` hoặc `Unavailable`) | `Submission.GrpcApi` bắt `RpcException` và chuyển thành `503` thay vì để sập `500`. |
| Gửi JSON thiếu trường `answerText` tới `POST /api/submissions` | Trước khi sửa: `500 ArgumentNullException`; sau khi sửa: trả `400 Bad Request` | `400 Bad Request` (`detail: "Truong answerText khong duoc thieu."`) | Đã vá lỗi code giáo trình bằng kiểm tra `request.AnswerText is null` trước khi đóng gói sang chuỗi Protobuf. |
| Gửi JSON hỏng cú pháp `{bad json` tới `POST /api/submissions` | ASP.NET Core từ chối phân tích JSON và trả `400` | `400 Bad Request` | Tầng Minimal API kiểm tra JSON hợp lệ ngay ở cửa vào REST trước khi vào handler. |
| Mở `http://localhost:5101` trực tiếp bằng trình duyệt / HTTP/1.1 | Dịch vụ gRPC từ chối vì chỉ nghe HTTP/2 | `400 Bad Request` (`HTTP/1.x request ... HTTP/2 only endpoint`) | `Grading.GrpcService` là API nội bộ chỉ nói HTTP/2, không phục vụ trình duyệt trực tiếp. |
| Gọi `GetSubmissionHistory` với `student_id = ""` | Dịch vụ kiểm tra đầu vào và ném `InvalidArgument` | `RpcException` với `StatusCode.InvalidArgument` (`Thieu student_id.`) | `GradingService.GetSubmissionHistory` kiểm tra `string.IsNullOrWhiteSpace(request.StudentId)` trước khi truy vấn kho lưu trữ. |

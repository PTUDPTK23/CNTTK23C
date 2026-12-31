# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

Thư mục `Bai5` gồm hai solution:
- `CalcGrpc`: ví dụ cơ bản (4 phép tính unary + xử lý lỗi/deadline/hủy + server streaming `MultiplicationTable`).
- `GrpcSubmissionSystem`: áp dụng vào EduSubmit (`Submission.GrpcApi` cổng `5000` nhận REST/JSON, gọi `Grading.GrpcService` cổng `5101` qua gRPC/Protobuf, và `Submission.GrpcClient` gọi trực tiếp gRPC + kiểm tra BT1 `GetSubmissionHistory`).

---

## 1. Năm câu hỏi thiết kế gRPC (EduSubmit)

1. **Ranh giới:** Máy khách bên ngoài (trình duyệt, PowerShell, REST Client) chỉ gọi tới `Submission.GrpcApi` bằng REST/JSON ở cổng `5000`. Nội bộ phía sau, `Submission.GrpcApi` gọi sang `Grading.GrpcService` ở cổng `5101` qua gRPC. Vì cần có ngay điểm để trả cho sinh viên trong cùng yêu cầu nộp bài nên dùng RPC đồng bộ về logic (`await ...Async`).
2. **Thủ tục:** Dùng `rpc GradeSubmission` (unary: 1 yêu cầu chấm bài → 1 kết quả điểm) và bổ sung BT1 `rpc GetSubmissionHistory` (unary: 1 `student_id` → danh sách `repeated GradeRecord` lịch sử đã chấm).
3. **Thông điệp:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - BT1 `HistoryRequest`: `student_id = 1`; `HistoryReply`: `student_id = 1`, `records = 2` (`GradeRecord` gồm `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`).
4. **Lỗi và thời gian:** Đặt `deadline` 3 giây cho lời gọi gRPC từ `Submission.GrpcApi` sang `Grading.GrpcService`, đồng thời truyền `HttpContext.RequestAborted` để hủy theo yêu cầu HTTP. Khi `Grading.GrpcService` tắt hoặc quá hạn, bắt `RpcException` và trả `503 Service Unavailable` thay vì để sập `500`. Dữ liệu thiếu (`student_id` rỗng ở BT1) ném `StatusCode.InvalidArgument`; thiếu `answerText` ở REST được chặn ngay ở API biên và trả `400 Bad Request` (sửa lỗi thật `500 ArgumentNullException` của code giáo trình).
5. **Kết nối:** Tệp hợp đồng `grading.proto` đặt duy nhất ở `src/Grading.GrpcService/Protos/grading.proto`. `Grading.GrpcService` giữ vai trò **Server** (lắng nghe HTTP/2 không TLS tại `http://localhost:5101`). `Submission.GrpcApi` đọc `"GradingUrl"` từ `appsettings.json`, đăng ký `GrpcChannel` và `GradingServiceClient` dạng Singleton trong DI; `Submission.GrpcClient` gọi trực tiếp tới `http://localhost:5101`.

---

## 2. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?

- Cả hai phía đều tham chiếu tới **cùng một tệp `.proto`** duy nhất nên không bị lệch tên hàm, kiểu dữ liệu hay số thứ tự trường; sửa một nơi thì cả hai phía build lại theo.
- `GrpcServices="Server"` (ở `CalcGrpcService`, `Grading.GrpcService`) sinh ra lớp message và lớp cơ sở trừu tượng `*ServiceBase` (như `Calculator.CalculatorBase`, `GradingService.GradingServiceBase`) để dịch vụ kế thừa và `override` phần nghiệp vụ.
- `GrpcServices="Client"` (ở `CalcGrpcClient`, `Submission.GrpcApi`, `Submission.GrpcClient`) sinh ra lớp message và client stub `*Client` (như `Calculator.CalculatorClient`, `GradingService.GradingServiceClient`) để gọi thủ tục từ xa như gọi hàm cục bộ, đồng thời **không** sinh lớp `Base` ở phía gọi.

---

## 3. Phân biệt API hướng máy khách (bên ngoài) và API nội bộ (bên trong)

| Tiêu chí | API hướng máy khách (`Submission.GrpcApi` :5000) | API nội bộ (`Grading.GrpcService` :5101) |
|---|---|---|
| Đối tượng gọi | Trình duyệt, REST Client, PowerShell, ứng dụng di động | Dịch vụ nội bộ (`Submission.GrpcApi`, `Submission.GrpcClient`) |
| Giao thức & định dạng | HTTP/1.1 hoặc HTTP/2 + **JSON** văn bản | **HTTP/2** + **Protobuf** nhị phân |
| Hợp đồng & kiểm kiểu | Tài liệu REST / `requests.http`, kiểm tra khi chạy | Tệp `.proto` chung, kiểm tra kiểu ngay lúc biên dịch |
| Ưu tiên thiết kế | Dễ đọc, dễ thử bằng `Invoke-RestMethod`/REST Client | Gọn nhẹ, độ trễ thấp, kiểu dữ liệu chặt, hỗ trợ streaming |

---

## 4. Bảng số đo kích thước gói tin JSON so với Protobuf

Chạy `Submission.GrpcClient` với cùng bài nộp (`submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`, `answerText` 60 ký tự):

| Thành phần | REST / JSON | gRPC / Protobuf (gồm 5 byte khung gRPC) | Tỷ lệ Protobuf / JSON |
|---|---|---|---|
| Nội dung yêu cầu (`GradeSubmissionRequest`) | 134 byte | 79 byte | ~59.0% |
| Nội dung phản hồi (`GradeSubmissionReply`) | 127 byte | 84 byte | ~66.1% |
| **Tổng 1 cặp yêu cầu + phản hồi** | **261 byte** | **163 byte** | **~62.5%** |

**Giải thích:** JSON gửi lặp lại toàn bộ tên trường dạng văn bản (`"submissionId":`, `"assignmentId":`, `"studentId":`, `"answerText":`) mỗi lần gọi. Protobuf không gửi tên trường trên dây mà chỉ gửi số thứ tự trường (`1`, `2`, `3`, `4` — ví dụ hex `08E90710011A055356303031...`) và giá trị mã hóa nhị phân, giúp giảm khoảng ~41% kích thước phần yêu cầu.

---

## 5. Sửa lỗi thật của code giáo trình

- **Lỗi gặp phải:** Khi gửi JSON thiếu trường `answerText`, `request.AnswerText` là `null`. Nếu truyền thẳng vào `new GradeSubmissionRequest { AnswerText = request.AnswerText }`, Protobuf ném `ArgumentNullException` khiến API trả lỗi `500 Internal Server Error`.
- **Cách sửa trong `Submission.GrpcApi/Program.cs`:** Kiểm tra `request.AnswerText is null` trước khi đóng gói thành Protobuf và trả về `400 Bad Request` (`{"title":"Du lieu khong hop le","detail":"Thieu truong answerText."}`), đồng thời dùng `(request.AnswerText ?? "").Trim()` ở `GradingService` để an toàn tuyệt đối.

---

## 6. Bảng Phá thử (dự đoán trước, chạy kiểm chứng sau)

| Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|---|---|---|---|
| Tắt `Grading.GrpcService` (:5101) rồi `POST :5000/api/submissions` | API biên không nối được gRPC, bắt `RpcException` và trả `503` | HTTP `503 ServiceUnavailable`: `"Dich vu cham bai khong phan hoi"` (`gRPC DeadlineExceeded / Unavailable`) | `Submission.GrpcApi` có `try/catch (RpcException)` và `deadline` 3s nên chuyển lỗi nội bộ thành `503` thay vì `500` |
| Mở `http://localhost:5101/` bằng HTTP/1.1 (`Invoke-WebRequest` / trình duyệt) | Máy chủ gRPC chỉ bật `Protocols: Http2` nên từ chối HTTP/1.1 với mã `400` | HTTP `400` | Dịch vụ nội bộ gRPC chỉ nói HTTP/2, không phục vụ trình duyệt HTTP/1.1 |
| Gửi `POST :5000/api/submissions` thiếu trường `answerText` | Trước khi sửa sẽ lỗi `500 ArgumentNullException`; sau khi sửa trả `400 Bad Request` | HTTP `400 BadRequest`: `{"title":"Du lieu khong hop le","detail":"Thieu truong answerText."}` | Chuỗi Protobuf không nhận `null`; đã kiểm tra đầu vào ở API biên |
| Gọi `CalcGrpc` `Divide(10, 0)` | Máy chủ kiểm tra `b == 0` và ném `RpcException` mã `InvalidArgument` | `Divide(10, 0) -> Loi RPC: InvalidArgument - Khong the chia cho 0.` | `RpcException` truyền nguyên vẹn `StatusCode` và `Detail` qua gRPC |
| Gọi `CalcGrpc` `MultiplicationTable(9)` với `deadline` 700 ms, mỗi dòng 200 ms | Nhận khoảng 3–4 dòng đầu rồi bị cắt bởi `DeadlineExceeded` | Nhận 4 dòng (`9 x 1` đến `9 x 4`), sau đó `Loi RPC: DeadlineExceeded sau 4 dong`; Server log `Service method 'MultiplicationTable' canceled.` | Deadline được lan truyền qua `context.CancellationToken` sang Server để dừng luồng sớm |
| Gọi BT1 `GetSubmissionHistory` với `student_id` rỗng `""` | Máy chủ từ chối với mã `InvalidArgument` | `student_id rong -> InvalidArgument: Thieu student_id.` | Đầu vào rỗng được kiểm tra trước khi truy vấn kho lịch sử |

---

## 7. Hướng dẫn chạy kiểm tra

### Phần A — CalcGrpc (cổng 5200)
```powershell
# Terminal 1 (máy chủ)
dotnet run --project C:\Bai5\CalcGrpc\src\CalcGrpcService --urls http://localhost:5200

# Terminal 2 (máy khách)
dotnet run --project C:\Bai5\CalcGrpc\src\CalcGrpcClient -- http://localhost:5200
```

### Phần B — EduSubmit (`GrpcSubmissionSystem`: cổng 5101 & 5000)
```powershell
# Terminal 1 (dịch vụ chấm gRPC)
dotnet run --project C:\Bai5\GrpcSubmissionSystem\src\Grading.GrpcService --urls http://localhost:5101

# Terminal 2 (API cổng REST)
dotnet run --project C:\Bai5\GrpcSubmissionSystem\src\Submission.GrpcApi --urls http://localhost:5000

# Terminal 3 (gọi REST hoặc chạy client gRPC trực tiếp)
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
dotnet run --project C:\Bai5\GrpcSubmissionSystem\src\Submission.GrpcClient -- http://localhost:5101
```

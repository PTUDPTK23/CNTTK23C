# Bài 5: Giao tiếp giữa các dịch vụ với gRPC (`CalcGrpc` & `GrpcSubmissionSystem`)

Báo cáo tổng hợp đầy đủ **Bài 1 (`CalcGrpc`)** và **Bài 2 (`GrpcSubmissionSystem` — EduSubmit gRPC)** kèm minh chứng chụp màn hình thật trên Visual Studio 2026 và phần giải thích theo tiêu chí Bài 5.

---

## Phần 1 — Bài 1: `CalcGrpc` (Slide 32–40)

- **Thư mục mã nguồn**: `CalcGrpc/`
- **Ảnh minh chứng**: `minh_chung/Bai1_CalcGrpc/`

### Bước 1 (Slide 32): Tạo solution hai project và cài gói gRPC
- Tạo `CalcGrpc.slnx`, `CalcGrpcService` (`web`, `Grpc.AspNetCore 2.85.0`), `CalcGrpcClient` (`console`, `Google.Protobuf 3.37.0`, `Grpc.Net.Client 2.85.0`, `Grpc.Tools 2.86.0`), `.gitignore`.
- `dotnet build` → `0 Error(s)`, commit `939a265` (`Bai5 - B1: tao solution`).

![B1](minh_chung/Bai1_CalcGrpc/B1_tao_solution.png)

### Bước 2 (Slide 33): Viết hợp đồng `calculator.proto`
- Tệp `CalcGrpc/src/CalcGrpcService/Protos/calculator.proto`: 5 `rpc` (`Add`, `Subtract`, `Multiply`, `Divide`, `MultiplicationTable` server streaming) và 4 `message`.

![B2](minh_chung/Bai1_CalcGrpc/B2_calculator_proto.png)

### Bước 3 (Slide 34): Khai báo `<Protobuf>` trong `.csproj` và sinh mã
- `CalcGrpcService.csproj`: `GrpcServices="Server"`
- `CalcGrpcClient.csproj`: `GrpcServices="Client"`
- `dotnet build` sinh `Calculator.cs` và `CalculatorGrpc.cs` trong `obj/Debug/net11.0/`, commit `114c1ea` (`Bai5 - B3: sinh ma tu proto`).

![B3](minh_chung/Bai1_CalcGrpc/B3_sinh_ma_proto.png)

### Bước 4 (Slide 35): Hiện thực `CalculatorService`
- Kế thừa `Calculator.CalculatorBase`, cài đặt `Add`, `Subtract`, `Multiply`, `Divide` (ném `RpcException(InvalidArgument)` khi `b == 0`) và `MultiplicationTable`. Build `0 Error(s)`.

![B4](minh_chung/Bai1_CalcGrpc/B4_calculator_service.png)

### Bước 5 (Slide 36): Cấu hình `Program.cs` và HTTP/2 trong `appsettings.json`
- `Program.cs`: `builder.Services.AddGrpc();`, `app.MapGrpcService<CalculatorService>();`.
- `appsettings.json`: `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }`.

![B5](minh_chung/Bai1_CalcGrpc/B5_program_http2.png)

### Bước 6–8 (Slide 37–40): Chạy thật Server (`:5200`) & Client
- Unary: `Add(10, 20) = 30`, `Multiply(7, 8) = 56`, `Divide(100, 4) = 25`.
- Lỗi / Deadline / Hủy: `InvalidArgument`, `DeadlineExceeded`, `Cancelled`.
- Server streaming: bảng 7 đủ 10 dòng; bảng 9 dừng sau 4 dòng do deadline `700 ms`.
- Commit `50947a1` (`Bai5 - B6: may khach goi unary`) và `f659b75` (`Bai5 - B8: server streaming`).

![B6-B8 Client](minh_chung/Bai1_CalcGrpc/B6_B8_client_output.png)

![B6-B8 Server & Git](minh_chung/Bai1_CalcGrpc/B6_B8_chay_day_du.png)

---

## Phần 2 — Bài 2: EduSubmit gRPC — `GrpcSubmissionSystem` (Slide 52–59)

- **Thư mục mã nguồn**: `GrpcSubmissionSystem/`
- **Ảnh minh chứng**: `minh_chung/Bai2_EduSubmit/`

### E1 (Slide 52): Tạo solution 3 project và cài gói gRPC
- Tạo `GrpcSubmissionSystem.slnx`, `Grading.GrpcService` (`web`, cổng `5101`, `Grpc.AspNetCore 2.85.0`), `Submission.GrpcApi` (`web`, cổng `5000`, `Google.Protobuf`, `Grpc.Net.Client`, `Grpc.Tools`), `Submission.GrpcClient` (`console`, bộ 3 gói client), `.gitignore`.
- `dotnet build GrpcSubmissionSystem.slnx` → `0 Error(s)`, commit `4b7fb0e` (`Bai5 - E1: tao solution`).

![E1](minh_chung/Bai2_EduSubmit/E1_tao_solution.png)

### E2 (Slide 53): Hợp đồng `grading.proto` và `<Protobuf>`
- Tệp `GrpcSubmissionSystem/src/Grading.GrpcService/Protos/grading.proto` (`package edusubmit.grading;`, `option csharp_namespace = "EduSubmit.Grpc";`, `rpc GradeSubmission`).
- Khai báo `<Protobuf>` (`Server` cho `Grading.GrpcService`, `Client` cho `Submission.GrpcApi` và `Submission.GrpcClient`), sinh `Grading.cs` & `GradingGrpc.cs`, commit `b25fde1` (`Bai5 - E2: grading.proto`).

![E2](minh_chung/Bai2_EduSubmit/E2_grading_proto.png)

### E3 (Slide 54): Dịch vụ chấm bài `GradingService` + HTTP/2
- `GradingService` kế thừa `EduSubmit.Grpc.GradingService.GradingServiceBase`, chấm điểm theo độ dài `AnswerText.Trim()` (`>=80 -> 10`, `>=40 -> 8`, `>=12 -> 6`, còn lại `3`).
- `appsettings.json` cấu hình `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }`, chạy `:5101`, commit `20c3bd3` (`Bai5 - E3: GradingService`).

![E3](minh_chung/Bai2_EduSubmit/E3_grading_service.png)

### E4–E5 (Slide 55–56, 59): `Submission.GrpcApi` — DI & `POST /api/submissions`
- Đăng ký `GrpcChannel` và `GradingService.GradingServiceClient` (`AddSingleton`) từ `"GradingUrl": "http://localhost:5101"`.
- `POST /api/submissions` chuyển JSON sang `GradeSubmissionRequest` (xử lý `request.AnswerText ?? ""` tránh `ArgumentNullException`), đặt `deadline: DateTime.UtcNow.AddSeconds(3)`, bắt `RpcException` trả `503`.
- Commit `e2ff9dc` (`Bai5 - E4: GrpcChannel DI`) và `1d0f6b4` (`Bai5 - E5: POST api submissions`).

![E4-E5](minh_chung/Bai2_EduSubmit/E4_E5_submission_api.png)

### E6 (Slide 57): Chạy thật `Grading.GrpcService` (`:5101`) + `Submission.GrpcApi` (`:5000`) + REST
- `SV001` (60 ký tự) → `score = 8`, `grader = Grading.GrpcService`.
- `SV002` (`"ok"`) → `score = 3`.
- `SV003` (≥ 80 ký tự) → `score = 10`.
- Server in `[Grading] cham bai ...`.

![E6](minh_chung/Bai2_EduSubmit/E6_chay_rest_grpc.png)

### E7 (Slide 58): `Submission.GrpcClient` đo kích thước JSON vs Protobuf
- Yêu cầu: `JSON 134 B | Protobuf 79 B (59,0%)`
- Phản hồi: `JSON 127 B | Protobuf 84 B (66,1%)`
- Tổng: `JSON 261 B | Protobuf 163 B (62,5%)`
- Commit `db45adc` (`Bai5 - E7: do JSON va Protobuf`).

![E7](minh_chung/Bai2_EduSubmit/E7_do_json_protobuf.png)

### E8 (Slide 59, 63): Phá thử `503` & `requests.http`
- Tắt `Grading.GrpcService` (`:5101`) rồi gọi `POST /api/submissions` → `503 ServiceUnavailable`.
- JSON hỏng → `400 BadRequest`.
- Tạo `GrpcSubmissionSystem/requests.http` (7 ca kiểm thử), commit `383d420` (`Bai5 - E8: pha thu va requests.http`).

![E8](minh_chung/Bai2_EduSubmit/E8_pha_thu_503.png)

---

## Phần 3 — Giải thích thiết kế & Phá thử (Slide 50, 58, 59, 63)

### 1. Năm câu hỏi thiết kế gRPC của EduSubmit
1. **Ranh giới**: `Submission.GrpcApi` (biên ngoài, cổng `5000`) nhận REST/JSON từ máy khách bên ngoài, rồi gọi nội bộ sang `Grading.GrpcService` (cổng `5101`) qua gRPC. Vì API nộp bài cần chờ điểm ngay để trả cho sinh viên nên dùng RPC đồng bộ.
2. **Thủ tục**: `rpc GradeSubmission (GradeSubmissionRequest) returns (GradeSubmissionReply)` dạng unary (1 yêu cầu → 1 phản hồi).
3. **Thông điệp**:
   - Vào (`GradeSubmissionRequest`): `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - Ra (`GradeSubmissionReply`): `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
4. **Lỗi và thời gian**: Đặt `deadline` 3 giây cho lời gọi nội bộ. Khi dịch vụ chấm tắt hoặc quá hạn (`RpcException`), `Submission.GrpcApi` trả mã HTTP `503` rõ ràng thay vì để `500`.
5. **Kết nối**: `GrpcChannel` kết nối tới `http://localhost:5101` (đọc từ `appsettings.json` khóa `"GradingUrl"`). Tệp `grading.proto` đặt ở `Grading.GrpcService`; `Submission.GrpcApi` và `Submission.GrpcClient` trỏ tới cùng tệp đó với `GrpcServices="Client"`.

### 2. Vì sao một tệp `.proto` sinh hai phía `Server` và `Client`?
- `GrpcServices="Server"` sinh lớp cơ sở (`CalculatorBase`, `GradingServiceBase`) để dịch vụ máy chủ kế thừa và `override` phần xử lý.
- `GrpcServices="Client"` sinh lớp đại diện (`CalculatorClient`, `GradingServiceClient`) để bên gọi dùng như gọi hàm cục bộ.
- Cả hai phía dùng chung một tệp `.proto` duy nhất nên mọi thay đổi về tên thủ tục hoặc kiểu dữ liệu được kiểm tra ngay lúc biên dịch.

### 3. API hướng máy khách vs API nội bộ
- **API hướng máy khách (`Submission.GrpcApi`, REST/JSON, cổng `5000`)**: phục vụ trình duyệt, PowerShell, REST Client; dữ liệu JSON dễ đọc, dễ gỡ lỗi.
- **API nội bộ (`Grading.GrpcService`, gRPC/Protobuf, cổng `5101`)**: nằm sau biên API, dùng HTTP/2 + Protobuf nhị phân, gọn nhẹ và kiểm tra kiểu chặt chẽ.

### 4. Bảng số đo JSON vs Protobuf (cùng bài nộp `SV001`, 60 ký tự)

| Thành phần | REST / JSON | gRPC / Protobuf (gồm 5 byte khung) | Tỷ lệ Protobuf / JSON |
|---|---|---|---|
| Nội dung yêu cầu (`GradeSubmissionRequest`) | 134 B | 79 B | 59,0% |
| Nội dung phản hồi (`GradeSubmissionReply`) | 127 B | 84 B | 66,1% |
| **Tổng 1 lượt gọi** | **261 B** | **163 B** | **62,5%** |

**Giải thích**: Protobuf không gửi tên trường (`"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`) trên dây mà chỉ gửi số thứ tự trường (`1, 2, 3, 4`) kèm kiểu và giá trị nhị phân, nên kích thước nhỏ hơn rõ rệt so với JSON.

### 5. Bảng phá thử (Dự đoán → Kết quả thật → Giải thích)

| Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt `Grading.GrpcService` (`:5101`) rồi gửi `POST /api/submissions` | API trả `503` vì không kết nối được gRPC | `503 ServiceUnavailable` (`Dich vu cham bai khong phan hoi`) | `Submission.GrpcApi` bắt `RpcException` và chuyển thành HTTP `503` |
| Gửi JSON hỏng tới `POST /api/submissions` | ASP.NET từ chối với `400` | `400 BadRequest` | Lớp REST biên ngoài kiểm tra cú pháp JSON trước khi gọi gRPC |
| Gửi JSON thiếu `answerText` (đã sửa `?? ""`) | Không bị `500`, chấm với chuỗi rỗng (`3` điểm) | Không còn `ArgumentNullException` (code gốc giáo trình bị `500` vì Protobuf `string` không nhận `null`) | Xử lý `request.AnswerText ?? ""` ở API biên trước khi tạo `GradeSubmissionRequest` |
| `CalcGrpc`: `Divide(10, 0)` | Ném lỗi `InvalidArgument` | `Loi RPC: InvalidArgument - Khong the chia cho 0.` | Máy chủ ném `RpcException(StatusCode.InvalidArgument)` và máy khách nhận nguyên mã + thông điệp |
| `CalcGrpc`: `MultiplicationTable` bảng 9 với `deadline` 700 ms | Nhận khoảng 3–4 dòng rồi bị ngắt | Nhận 4 dòng (`9 x 1` đến `9 x 4`), sau đó `DeadlineExceeded`; Server ghi `Service method 'MultiplicationTable' canceled` | Deadline lan truyền qua `context.CancellationToken` giúp máy chủ dừng sớm |

---

## Phần 4 — Bốn bài tập cuối chương (Slide 60)

### BT1 — Lịch sử bài đã chấm (bắt buộc)
- Bổ sung đúng `GetSubmissionHistory(HistoryRequest) returns (HistoryReply)` vào `grading.proto`.
- `HistoryRequest.student_id = 1`; `HistoryReply.student_id = 1`, `records = 2`; các trường `GradeRecord` giữ nguyên số thứ tự 1–6 như đề.
- `GradingService` lưu các kết quả đã chấm trong bộ nhớ và lọc theo đúng `student_id`. Từ thư mục `Bai 5`, chạy `dotnet run --project GrpcSubmissionSystem/src/Grading.GrpcService --urls http://localhost:5101` và `dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcApi --urls http://localhost:5000` ở hai terminal; sau đó truy vấn bằng:
  `dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 --history SV001`.

### BT2 — Theo dõi kết quả chấm (server streaming)
- Bổ sung `WatchSubmissions(WatchRequest) returns (stream GradeRecord)`. Luồng chỉ gửi kết quả mới của đúng sinh viên; hủy bằng `Ctrl+C`.
- Chạy `dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 --watch SV001`.
- Khác unary: unary đợi một phản hồi rồi kết thúc; streaming giữ kết nối mở, máy chủ gửi nhiều kết quả khi chúng phát sinh. Khi gỡ lỗi cần kiểm tra thời điểm đăng ký luồng, bộ lọc sinh viên và hủy luồng.

### BT3 — So sánh REST và gRPC 100 lần
- Thêm `POST /api/grading` trên REST API, dùng cùng ngưỡng chấm điểm như dịch vụ gRPC.
- Chạy hai dịch vụ rồi chạy `dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 --benchmark http://localhost:5000` để gọi mỗi bên 100 lần, báo tổng byte payload và thời gian.
- Bộ đếm REST dùng byte UTF-8 của JSON gửi/nhận; gRPC dùng kích thước Protobuf cộng 5 byte khung cho mỗi chiều. Đây là so sánh payload, không phải toàn bộ byte mạng (không tính header HTTP/TLS). Thời gian là thời gian thực đã đo khi chạy, vì vậy ghi kết quả của máy nộp bài sau khi chạy.
- Kết quả một lần chạy 100 lượt trên máy hiện tại: REST `27.000 B`, `213,8 ms` tổng (`2,14 ms/lượt`); gRPC `16.600 B`, `215,2 ms` tổng (`2,15 ms/lượt`). gRPC dùng khoảng `61,5%` payload REST, nhưng thời gian gần như nhau khi chạy trên cùng máy.

### BT4 — Hợp đồng thông báo
- Thêm `notification.proto` với `SendNotification` (unary) và `WatchNotifications` (server streaming), cùng dịch vụ nhận/gửi thông báo trong `Grading.GrpcService`.
- Gửi: `dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 --notify SV001 "Bai da duoc cham"`.
- Theo dõi: `dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 --watch-notifications SV001`.
- Chọn unary cho thao tác gửi vì cần xác nhận đã nhận yêu cầu; chọn server streaming cho người nhận đang mở luồng để nhận nhiều thông báo liên tiếp.

> Lưu ý: mở luồng `--watch` hoặc `--watch-notifications` ở một terminal riêng trước khi tạo kết quả/gửi thông báo. Lịch sử và luồng thông báo hiện lưu trong bộ nhớ, nên dữ liệu lịch sử bị xóa khi khởi động lại dịch vụ.

### Ảnh chụp mã nguồn trong Visual Studio
- BT1 lưu lịch sử: `minh_chung/Bai5_BaiTapCuoi/BT1_LuuLichSu_VisualStudio.png`
- BT1–BT2 hợp đồng `.proto`: `minh_chung/Bai5_BaiTapCuoi/BT1_BT2_Proto_VisualStudio.png`
- BT2 server streaming: `minh_chung/Bai5_BaiTapCuoi/BT2_ServerStreaming_VisualStudio.png`
- BT3 REST endpoint: `minh_chung/Bai5_BaiTapCuoi/BT3_REST_API_VisualStudio.png`
- BT4 notification: `minh_chung/Bai5_BaiTapCuoi/BT4_Notification_VisualStudio.png`

---

## Tự đối chiếu mục “Nộp Bài 5” (Slide 63)

Chạy bộ kiểm tra 24 ca từ thư mục `KiemThu`:

```powershell
dotnet run --project KiemThu/KichBanTest.csproj -- --calc
```

Kịch bản tự khởi động và dừng các dịch vụ cần thiết, kiểm tra CalcGrpc, REST/gRPC EduSubmit, lịch sử, streaming, thông báo và lỗi HTTP 503. Đã build cả hai solution bằng .NET SDK 11.0.100 (0 cảnh báo, 0 lỗi) và chạy thành công **24/24 ca**. Khi chạy lại, cần đóng dịch vụ cũ nếu cổng 5000, 5001, 5101 hoặc 5200 đang được sử dụng.

| Tiêu chí | Điểm | Đối chiếu |
|---|---:|---|
| 1. Chạy được | 4 | `CalcGrpc.slnx` và `GrpcSubmissionSystem.slnx` build thành công, 0 cảnh báo và 0 lỗi; bộ `KiemThu/KichBanTest.cs` chạy đạt 24/24 ca, gồm unary, lỗi, deadline, streaming, REST, BT1–BT4 và HTTP 503. |
| 2. `requests.http` | 2 | Có 7 ca: GET `/`, nộp bài thường/ngắn/dài, thiếu `answerText`, JSON sai và hướng dẫn thử lỗi 503. |
| 3. Giải thích | 2 | README giải thích ranh giới REST/gRPC, unary/streaming, hợp đồng `.proto`, JSON/Protobuf và kích thước payload. |
| 4. Phá thử | 1 | Có 5 ca nêu thao tác, dự đoán, kết quả và giải thích, gồm lỗi 503, JSON sai, thiếu nội dung, chia 0 và hết deadline. |
| 5. Git & PR | 1 | Bài đã được đẩy lên fork và mở PR [#183](https://github.com/PTUDPTK23/CNTTK23C/pull/183), tiêu đề đúng mẫu, chỉ thay đổi thư mục của sinh viên. Nhánh PR hiện có 15 commit (đáp ứng mức tối thiểu 8 commit). Không có `bin/obj` trong danh sách tệp đã nộp. |

**Kết luận:** Nội dung bài đã được nộp qua PR; nhánh có 15 commit và đáp ứng yêu cầu tối thiểu 8 commit. Hai solution build thành công, bộ kiểm tra chạy đạt 24/24 ca, và BT3 có kết quả đo 100 lượt được ghi lại. README ghi rõ các phần REST, giải thích và phá thử.

# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

- **Sinh viên:** Nguyễn Tuấn Đạt
- **MSSV:** `dtc245200452`
- **Lớp:** CNTT K23C
- **Môn học:** Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai5/`

```text
Bai5/
├─ README.md                                  # Báo cáo thiết kế, giải thích kỹ thuật, kết quả đo & bảng phá thử
├─ anhbai5.docx                               # Ảnh chụp màn hình minh chứng chạy thật & phá thử
├─ requests.http                              # 11 ca kiểm thử REST cổng 5000 (gồm đủ 6 ca bắt buộc + ca 503 + probe 5101)
├─ CalcGrpc/                                  # Phần 2 + Luyện tập Bài A (Sqrt) & Bài B (Countdown), cổng 5200
│  ├─ CalcGrpc.slnx
│  ├─ .gitignore
│  └─ src/
│     ├─ CalcGrpcService/
│     │  ├─ CalcGrpcService.csproj            # Grpc.AspNetCore, Protobuf GrpcServices="Server"
│     │  ├─ Program.cs                        # AddGrpc(), MapGrpcService<CalculatorService>(), GET /
│     │  ├─ appsettings.json                  # Kestrel Protocols = Http2
│     │  ├─ Protos/calculator.proto           # Add, Subtract, Multiply, Divide, MultiplicationTable, Sqrt, Countdown
│     │  └─ Services/CalculatorService.cs
│     └─ CalcGrpcClient/
│        ├─ CalcGrpcClient.csproj             # Google.Protobuf, Grpc.Net.Client, Grpc.Tools, GrpcServices="Client"
│        └─ Program.cs
└─ GrpcSubmissionSystem/                      # Phần 3 + BT1 + BT2 + BT3 + BT4 (cổng 5000, 5101, 5102)
   ├─ GrpcSubmissionSystem.slnx
   ├─ .gitignore
   └─ src/
      ├─ Grading.GrpcService/                 # Máy chủ gRPC nội bộ (cổng 5101 HTTP/2) + REST BT3 (cổng 5102 HTTP/1.1)
      │  ├─ Grading.GrpcService.csproj
      │  ├─ Program.cs
      │  ├─ appsettings.json
      │  ├─ Protos/
      │  │  ├─ grading.proto                  # GradeSubmission, BT1 GetSubmissionHistory, BT2 WatchSubmissions
      │  │  └─ notification.proto             # BT4 NotificationService (SendNotification, WatchNotifications, enum)
      │  └─ Services/
      │     ├─ GradingLogic.cs                # Công thức chấm điểm dùng chung cho gRPC và REST BT3
      │     ├─ SubmissionStore.cs             # Kho lịch sử chấm (BT1) + Channel pub/sub cho streaming (BT2)
      │     └─ GradingService.cs
      ├─ Submission.GrpcApi/                  # API biên REST/JSON (cổng 5000) gọi gRPC nội bộ sang :5101
      │  ├─ Submission.GrpcApi.csproj
      │  ├─ Program.cs
      │  └─ appsettings.json                  # GradingUrl = http://localhost:5101
      └─ Submission.GrpcClient/               # Máy khách console gọi gRPC trực tiếp :5101, đo JSON/Protobuf, BT1/BT2/BT3
         ├─ Submission.GrpcClient.csproj
         └─ Program.cs
```

### Hướng dẫn build và chạy

**1. `CalcGrpc` (cổng `5200`):**
```powershell
cd CalcGrpc
dotnet build CalcGrpc.slnx

# Terminal 1 - Máy chủ gRPC (HTTP/2)
dotnet run --project src/CalcGrpcService --urls http://localhost:5200

# Terminal 2 - Máy khách console (chạy đủ 4 phép + chia 0 + deadline + cancel + MultiplicationTable + Sqrt + Countdown)
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

**2. `GrpcSubmissionSystem` (EduSubmit — cổng `5101`, `5000`, `5102`):**
```powershell
cd GrpcSubmissionSystem
dotnet build GrpcSubmissionSystem.slnx

# Terminal 1 - Dịch vụ chấm bài gRPC nội bộ (HTTP/2 cổng 5101 + REST BT3 cổng 5102)
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Terminal 2 - API nộp bài hướng máy khách (REST/JSON cổng 5000)
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Terminal 3 - Gửi bài qua REST (hoặc chạy các ca trong requests.http)
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'

# Terminal 3 (tùy chọn) - Gọi gRPC trực tiếp, đo JSON/Protobuf, chạy BT1, BT2 và BT3 (100 lần)
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101 http://localhost:5102
```

---

## 2. Năm câu hỏi thiết kế gRPC cho EduSubmit

1. **Ranh giới (Ai gọi ai? Nội bộ hay bên ngoài? Có cần chờ kết quả?):**
   - Người dùng bên ngoài (trình duyệt, PowerShell, REST Client, ứng dụng di động) chỉ giao tiếp với `Submission.GrpcApi` (cổng `5000`) bằng REST/JSON.
   - Bên trong hệ thống, `Submission.GrpcApi` gọi nội bộ sang `Grading.GrpcService` (cổng `5101`) qua gRPC. Vì sinh viên cần nhận ngay điểm số và nhận xét sau khi nộp bài nên lời gọi này theo kiểu RPC đồng bộ về logic (`await`).
2. **Thủ tục (Tên `rpc` là động từ gì? Unary hay streaming?):**
   - `GradeSubmission` (unary): nhận một bài nộp, trả về một kết quả chấm điểm.
   - `GetSubmissionHistory` (unary — BT1): nhận `student_id`, trả về danh sách các lần chấm trước (`repeated GradeRecord`).
   - `WatchSubmissions` (server streaming — BT2): nhận `student_id`, mở một luồng để máy chủ đẩy liên tục từng bản ghi `GradeRecord` mỗi khi có bài mới của sinh viên đó được chấm.
3. **Thông điệp (Message vào/ra gồm trường nào, kiểu gì, số thứ tự mấy?):**
   - `GradeSubmissionRequest`: `int32 submission_id = 1`, `int32 assignment_id = 2`, `string student_id = 3`, `string answer_text = 4`.
   - `GradeSubmissionReply`: `int32 submission_id = 1`, `int32 score = 2`, `string feedback = 3`, `string grader = 4`.
   - BT1 & BT2: `HistoryRequest { string student_id = 1; }`, `HistoryReply { string student_id = 1; repeated GradeRecord records = 2; }`, `GradeRecord` gồm `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`; `WatchRequest { string student_id = 1; }`.
4. **Lỗi và thời gian (`StatusCode`, deadline, hủy):**
   - Đặt `deadline` 3 giây (`DateTime.UtcNow.AddSeconds(3)`) và truyền `httpContext.RequestAborted` xuống lời gọi gRPC từ `Submission.GrpcApi` để khi người dùng đóng kết nối hoặc dịch vụ chấm treo thì lời gọi được hủy ngay.
   - Dữ liệu sai ở dịch vụ gRPC (ví dụ chia cho 0, `Number` ngoài 1..9, `Sqrt` số âm, `student_id` rỗng ở BT1) ném `RpcException` với `StatusCode.InvalidArgument`.
   - Khi `Grading.GrpcService` tắt hoặc quá hạn 3 giây, `Submission.GrpcApi` bắt `RpcException` và trả HTTP `503 Service Unavailable` kèm mô tả rõ ràng, không để văng `500`.
5. **Kết nối (Địa chỉ dịch vụ, ai giữ `.proto`, bên nào Server/Client?):**
   - `Submission.GrpcApi` đọc địa chỉ dịch vụ chấm từ khóa cấu hình `"GradingUrl": "http://localhost:5101"` trong `appsettings.json` (không ghi cứng trong mã nguồn), tạo một `GrpcChannel` duy nhất đăng ký `AddSingleton` trong DI để tái sử dụng kết nối HTTP/2.
   - Chỉ lưu **một** bản hợp đồng gốc `Protos/grading.proto` trong `Grading.GrpcService` (`GrpcServices="Server"`). Cả `Submission.GrpcApi` và `Submission.GrpcClient` đều trỏ tương đối `..\Grading.GrpcService\Protos\grading.proto` với `GrpcServices="Client"`.

---

## 3. Giải thích kỹ thuật

### 3.1. Vì sao dùng chung một tệp `.proto` với `GrpcServices="Server"` và `GrpcServices="Client"`?
- **Một nguồn chân lý duy nhất (Single Source of Truth):** Khi đặt `.proto` ở project máy chủ và các project máy khách trỏ đường dẫn tương đối tới cùng tệp đó, mọi thay đổi tên thủ tục hoặc trường dữ liệu đều được công cụ `Grpc.Tools` (`protoc` + plugin C#) kiểm tra ngay lúc biên dịch ở cả hai phía (tránh lệch tên trường im lặng như tự viết DTO JSON hai đầu).
- **`GrpcServices="Server"`** (dùng ở `CalcGrpcService`, `Grading.GrpcService`): sinh ra các lớp message (`GradeSubmissionRequest`, `GradeSubmissionReply`...) và lớp cơ sở trừu tượng phía máy chủ (`GradingService.GradingServiceBase`) để lập trình viên kế thừa và `override` phần nghiệp vụ; **không** sinh client stub thừa.
- **`GrpcServices="Client"`** (dùng ở `CalcGrpcClient`, `Submission.GrpcApi`, `Submission.GrpcClient`): sinh ra các lớp message và lớp đại diện phía máy khách (`GradingService.GradingServiceClient`) đóng gói/gửi/mở gói Protobuf qua HTTP/2; **không** sinh `GradingServiceBase`.
- Lưu ý: Toàn bộ mã sinh nằm trong `obj/` và được tạo lại mỗi lần build, không chỉnh sửa tay và không commit lên Git.
- Trong ASP.NET Core, `builder.Services.AddGrpc()` đăng ký hạ tầng lõi gRPC (HTTP/2, Protobuf, middleware), còn `app.MapGrpcService<T>()` gắn lớp dịch vụ cụ thể vào đường dẫn tuyến sinh từ `package` + `service` (ví dụ `/edusubmit.grading.GradingService/GradeSubmission`).

### 3.2. So sánh API hướng máy khách (bên ngoài) và API nội bộ (bên trong)

| Tiêu chí | API hướng máy khách (biên ngoài — `Submission.GrpcApi :5000`) | API nội bộ (bên trong — `Grading.GrpcService :5101`) |
| :--- | :--- | :--- |
| **Đối tượng gọi** | Trình duyệt, ứng dụng di động, PowerShell, REST Client, bên thứ ba | Dịch vụ gọi dịch vụ sau tường lửa (`Submission.GrpcApi` → `Grading.GrpcService`) |
| **Giao thức & định dạng** | HTTP/1.1 hoặc HTTP/2 + JSON văn bản (con người đọc được) | HTTP/2 đa kênh (multiplexing) + Protocol Buffers nhị phân |
| **Hợp đồng & kiểm tra kiểu** | URI + DTO / OpenAPI, chủ yếu kiểm tra lúc chạy | Tệp `.proto`, sinh mã tự động, kiểm tra kiểu lúc biên dịch |
| **Streaming & hiệu năng** | Hạn chế (cần SignalR/SSE riêng), phân tích JSON tốn byte hơn | Hỗ trợ sẵn unary/server/client/bidi streaming, payload gọn hơn |

**Vì sao trình duyệt không gọi thẳng `Grading.GrpcService`?**
1. Trình duyệt mặc định gửi HTTP/1.1 (hoặc không có quyền truy cập đầy đủ vào HTTP/2 trailers `grpc-status` để nói gRPC thuần) nên mở `http://localhost:5101` nhận ngay lỗi `400 Bad Request` (`HTTP/1.x request ... HTTP/2 only endpoint`).
2. Dịch vụ chấm bài là dịch vụ nội bộ nằm sau tường lửa; cần để `Submission.GrpcApi` làm cổng (gateway) kiểm soát xác thực, định dạng JSON thân thiện, chuyển đổi lỗi nội bộ thành mã HTTP chuẩn (`503`) và che giấu cấu trúc mạng bên trong.

### 3.3. Bảng số đo JSON vs Protobuf và giải thích (đo thực tế)

#### a) Kích thước một bài nộp (`SV001`, câu trả lời 60 ký tự)

| Thành phần | REST / JSON | gRPC / Protobuf (gồm 5 byte khung gRPC) | Tỉ lệ gRPC / JSON |
| :--- | :---: | :---: | :---: |
| Yêu cầu (`GradeSubmissionRequest`) | `134 B` | `74 B + 5 B = 79 B` | `59.0%` |
| Phản hồi (`GradeSubmissionReply`) | `127 B` | `79 B + 5 B = 84 B` | `66.1%` |
| **Tổng (1 lượt gọi)** | **`261 B`** | **`163 B`** | **`62.5%`** |

- Chuỗi byte Protobuf (hex) đo được của yêu cầu: `08E90710011A055356303031223C67525043...`
  - `08 E9 07`: trường số `1` (`submission_id`) = `1001` (varint).
  - `10 01`: trường số `2` (`assignment_id`) = `1`.
  - `1A 05 53 56 30 30 31`: trường số `3` (`student_id`) dài 5 byte = `"SV001"`.
  - `22 3C ...`: trường số `4` (`answer_text`) dài `0x3C = 60` byte.
- **Giải thích:** Protobuf không truyền tên trường (`"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`) hay dấu ngoặc kép/dấu hai chấm lên dây mạng mà chỉ gửi số thứ tự trường + kiểu dây + giá trị nhị phân. Phần còn lại chiếm dung lượng lớn nhất chính là 60 ký tự nội dung câu trả lời nên bản thân payload Protobuf gọn hơn khoảng **41%** ở yêu cầu và **37.5%** tính cả hai chiều.

#### b) BT3 — Đo 100 lần gọi thực tế trên TCP socket (`SocketsHttpHandler.ConnectCallback`)
Dùng mã sinh viên `"BENCH"` để cả hai đường (`REST http://localhost:5102/api/grading` HTTP/1.1 và `gRPC http://localhost:5101` HTTP/2) cùng chạy `GradingLogic.Grade`, không ghi log và không ghi vào lịch sử:

| Chỉ số (100 lần gọi liên tiếp, cùng máy) | REST / JSON (`:5102`, HTTP/1.1) | gRPC / Protobuf (`:5101`, HTTP/2) | Ghi chú |
| :--- | :---: | :---: | :--- |
| Byte gửi đi trên socket | `27 200 B` | `32 390 B` | gRPC có khung HTTP/2 (`HEADERS`, `DATA`, `WINDOW_UPDATE`, `SETTINGS`) |
| Byte nhận về trên socket | `28 600 B` | `11 668 B` | Nén header HPACK + phản hồi Protobuf giúp chiều về giảm mạnh |
| **Tổng byte trên socket** | **`55 800 B`** | **`44 058 B`** | **gRPC = `79.0%` tổng byte của REST** |
| Thời gian 100 lần gọi (localhost) | `105 ms` | `125 ms` | Chênh lệch nhỏ, dao động theo lịch CPU |

- **Giải thích nguyên nhân:**
  1. Khi đo toàn bộ lưu lượng trên TCP socket, khoảng cách thu hẹp từ `62.5%` (chỉ phần payload) lên `79.0%` vì khung điều khiển HTTP/2 (`HEADERS`, `DATA`, `WINDOW_UPDATE`) và trailer `grpc-status` tốn thêm overhead cố định trên mỗi lượt gọi nhỏ.
  2. Trên cùng máy (`localhost`) với 100 lời gọi tuần tự kích thước nhỏ (~100 byte), chi phí xử lý khung HTTP/2 khiến thời gian gRPC không tự động nhanh hơn REST. Lợi thế thực sự của gRPC thể hiện khi đi qua mạng thật có băng thông/độ trễ cao, gửi thông điệp lớn, gọi nhiều luồng song song (HTTP/2 multiplexing trên 1 kết nối TCP) hoặc dùng streaming.

### 3.4. Sửa lỗi của code giáo trình (thiếu `answerText`)
- Trong mã gốc giáo trình, `SubmitAssignmentRequest` dùng `string AnswerText` và gán trực tiếp `AnswerText = submission.AnswerText` vào `GradeSubmissionRequest`. Vì thuộc tính kiểu `string` sinh từ Protobuf gọi `ProtoPreconditions.CheckNotNull`, khi JSON gửi thiếu `"answerText"` sẽ gây ngoại lệ `ArgumentNullException` và trả về HTTP `500`.
- **Cách khắc phục trong `Submission.GrpcApi/Program.cs`:** Khai báo `string? StudentId`, `string? AnswerText` và chuẩn hóa `request.AnswerText ?? string.Empty` (tương tự cho `StudentId`) trước khi tạo `GradeSubmissionRequest`. Kết quả khi thiếu `answerText` không còn lỗi `500` mà được chấm bình thường với `score = 3` (độ dài 0 < 12).

### 3.5. Ghi chú các bài nâng cao (Bài C, BT2, BT4)
- **Luyện tập Bài C (Dự đoán mã trạng thái — `CalcGrpc`):**
  1. Gọi `Sqrt` nhưng máy chủ chưa `override`: `StatusCode.Unimplemented`.
  2. Đặt `CancellationToken` hủy sau 100 ms cho `Countdown(5)`: `StatusCode.Cancelled` (nhận được 1 phần tử đầu tiên `5` tại `t = 0s`).
  3. Máy chủ ném `Exception` thường (không phải `RpcException`): `StatusCode.Unknown` kèm `Detail` chung chung (không lộ chi tiết nghiệp vụ — nên luôn dùng `RpcException`).
  4. Máy chủ đang tắt: `StatusCode.Unavailable`.
- **BT2 — Khác biệt khi gỡ lỗi Server Streaming (`WatchSubmissions`) so với Unary:**
  - Với Unary, lỗi trả về ngay ở một câu lệnh `await` duy nhất (trước khi có dữ liệu).
  - Với Server Streaming, kết nối mở kéo dài theo thời gian: các phần tử đầu có thể đã đến và được xử lý bình thường trong `await foreach`, sau đó lỗi (`DeadlineExceeded`, `Cancelled`, `Unavailable`) mới xảy ra **giữa luồng**. Khi gỡ lỗi cần đặt breakpoint bên trong vòng `await foreach`, quan sát log hai phía (đăng ký/hủy `Channel` trong `finally`) và đảm bảo luôn truyền `context.CancellationToken` để máy chủ dừng kịp thời, không rò rỉ tài nguyên.
- **BT4 — Thiết kế `Protos/notification.proto`:**
  - `SendNotification` chọn **Unary** vì dịch vụ gọi (ví dụ `Grading.GrpcService`) cần gửi một thông báo và nhận ngay xác nhận đã tiếp nhận kèm `notification_id` để ghi vết.
  - `WatchNotifications` chọn **Server Streaming** vì dịch vụ đẩy thông báo (hoặc cổng Web/SignalR) chỉ cần đăng ký một lần theo `user_id` rồi liên tục nhận các thông báo phát sinh theo thời gian thực mà không phải polling lặp lại.
  - Enum `NotificationKind` luôn đặt `NOTIFICATION_KIND_UNSPECIFIED = 0` theo chuẩn `proto3` để máy khách phiên bản cũ không gửi trường này sẽ rơi an toàn về giá trị mặc định `0`.

---

## 4. Kết quả chạy thật

> Ảnh chụp màn hình minh chứng toàn bộ các bước build, chạy `CalcGrpc`, chạy `EduSubmit` 3 cửa sổ, đo JSON/Protobuf + BT1–BT3, `requests.http` và phá thử được lưu trong tệp [anhbai5.docx](./anhbai5.docx).

### 4.1. `CalcGrpc` (`http://localhost:5200`)
Chạy `dotnet run --project src/CalcGrpcClient -- http://localhost:5200`:
```text
Da ket noi den CalcGrpcService tai http://localhost:5200.

=== 1. Bon phep tinh Unary ===
Add(10, 20) = 30
Subtract(20, 8) = 12
Multiply(7, 8) = 56
Divide(100, 4) = 25

=== 2. Ma loi, Deadline va Huy yeu cau ===
Divide(10, 0) -> Loi RPC: InvalidArgument - Khong the chia cho 0.
Add voi deadline qua khu -> Loi RPC: DeadlineExceeded
Add bi huy -> Loi RPC: Cancelled

=== 3. Server streaming: bang cuu chuong 7 ===
  nhan dong  1: 7 x 1 = 7
  ...
  nhan dong 10: 7 x 10 = 70

=== 4. Server streaming: bang 9 voi deadline 700 ms (moi dong 200 ms) ===
  nhan dong  1: 9 x 1 = 9
  nhan dong  2: 9 x 2 = 18
  nhan dong  3: 9 x 3 = 27
  nhan dong  4: 9 x 4 = 36
  -> Loi RPC: DeadlineExceeded sau 4 dong

=== 5. Kiem tra du lieu sai tren streaming: Number = 10 ===
MultiplicationTable(10) -> Loi RPC: InvalidArgument - So phai tu 1 den 9.

=== 6. Luyen tap Bai A: Unary Sqrt ===
Sqrt(16) = 4
Sqrt(-4) -> Loi RPC: InvalidArgument - So am khong co can bac hai.

=== 7. Luyen tap Bai B: Server streaming Countdown(5) voi deadline 2.5 s ===
  tick: 5
  tick: 4
  tick: 3
  -> Loi RPC: DeadlineExceeded sau 3 phan tu (5, 4, 3)
```

### 4.2. `GrpcSubmissionSystem` (REST `:5000` → gRPC `:5101`)
```text
GET  http://localhost:5000/                 -> 200: Submission.GrpcApi dang chay. POST /api/submissions -> gRPC http://localhost:5101
POST /api/submissions (60 ky tu)            -> 200: {"submissionId":1001,"score":8,"feedback":"Bai nop co cau tra loi ro rang, du thong tin chinh.","grader":"Grading.GrpcService"}
POST /api/submissions ("ok")                -> 200: {"submissionId":1002,"score":3,"feedback":"Bai nop can bo sung lap luan va vi du cu the hon.","grader":"Grading.GrpcService"}
POST /api/submissions (>= 80 ky tu)         -> 200: {"submissionId":1003,"score":10,"feedback":"Bai nop co cau tra loi ro rang, du thong tin chinh.","grader":"Grading.GrpcService"}
POST /api/submissions (thieu answerText)    -> 200: {"submissionId":1004,"score":3,"feedback":"Bai nop can bo sung lap luan va vi du cu the hon.","grader":"Grading.GrpcService"}
POST /api/submissions (JSON hong)           -> 400 Bad Request
POST /api/submissions (text/plain)          -> 415 Unsupported Media Type
GET  /api/submissions                       -> 405 Method Not Allowed
GET  /api/submissions/history/SV001         -> 200: {"studentId":"SV001","count":4,"records":[...]}
```

Chạy `dotnet run --project src/Submission.GrpcClient -- http://localhost:5101 http://localhost:5102`:
```text
=== (1) Goi gRPC truc tiep: GradeSubmission ===
SubmissionId=1001, Score=8, Grader=Grading.GrpcService
Feedback: Bai nop co cau tra loi ro rang, du thong tin chinh.

=== (2) So kich thuoc noi dung goi tin (JSON vs Protobuf) ===
Yeu cau : JSON 134 B | Protobuf 74 B + 5 B khung =  79 B (59.0%)
Phan hoi: JSON 127 B | Protobuf 79 B + 5 B khung =  84 B (66.1%)
Tong    : JSON 261 B | Protobuf 163 B (62.5%)
Protobuf request (hex): 08E90710011A055356303031223C675250432064756E6720...

=== (3) BT2 - WatchSubmissions(SV001): server streaming ===
  (da cham bai 1003 cua SV002 -> 8 diem, KHONG day vao luong SV001)
  [luong] bai 1002 cua SV001: 6 diem luc 2026-12-10 14:42:12
  [luong] bai 1004 cua SV001: 10 diem luc 2026-12-10 14:42:12
=> Luong WatchSubmissions(SV001) nhan dung 2 su kien (bo qua SV002), da huy luong.

=== (4) BT1 - GetSubmissionHistory ===
Lich su cham bai cua SV001 (7 ban ghi): ...
student_id rong -> Loi RPC: InvalidArgument - Thieu student_id.

=== (5) BT3 - So sanh 100 lan goi cung chuc nang cham diem ===
Noi dung 1 yeu cau : JSON 134 B | Protobuf 74 B (+5 B khung = 79 B)
REST (http://localhost:5102) : gui  27200 B, nhan  28600 B, tong  55800 B | 105 ms
gRPC (http://localhost:5101) : gui  32390 B, nhan  11668 B, tong  44058 B | 125 ms
Ti le gRPC / REST (tong byte tren socket): 79.0%
```

---

## 5. Bảng Phá thử (dự đoán trước khi chạy)

| STT | Thao tác phá thử | Dự đoán (điền trước khi chạy) | Kết quả thật | Giải thích |
| :-: | :--- | :--- | :--- | :--- |
| 1 | Mở `http://localhost:5200` hoặc `http://localhost:5101` bằng HTTP/1.1 (trình duyệt / `Invoke-WebRequest`) | Máy chủ từ chối với lỗi `400 Bad Request` vì cấu hình chỉ nhận HTTP/2 | Trả `HTTP 400 Bad Request` (`HTTP/1.x request ... HTTP/2 only endpoint`) | Khối `Kestrel.EndpointDefaults.Protocols = "Http2"` ép cổng chỉ nhận HTTP/2; trình duyệt mặc định gửi HTTP/1.1 |
| 2 | Xóa khối `"Kestrel"` (`"Protocols": "Http2"`) trong `appsettings.json` của máy chủ gRPC rồi gọi từ client | Máy khách gRPC lỗi giao thức HTTP/2 (`Internal` / `HTTP_1_1_REQUIRED`) | `CalcGrpcClient` nhận `Internal ... HTTP_1_1_REQUIRED`; `Submission.GrpcApi` bắt `RpcException` trả `503` | Khi chạy `http://` không TLS (h2c), Kestrel mặc định chỉ mở HTTP/1.1 nên không thể đàm phán HTTP/2 |
| 3 | Tắt `CalcGrpcService` rồi chạy `CalcGrpcClient` | Máy khách báo lỗi không kết nối được (`StatusCode.Unavailable`) | `RpcException: StatusCode="Unavailable", Detail="Error connecting to subchannel."` | Lỗi hạ tầng/mạng không mở được kết nối TCP tới cổng `5200`, khác với lỗi nghiệp vụ `InvalidArgument` |
| 4 | Tắt `Grading.GrpcService` (cổng `5101`), giữ `Submission.GrpcApi` (cổng `5000`) rồi gửi `POST /api/submissions` | API biên bắt `RpcException` và trả `503 Service Unavailable`, không để lỗi `500` | Trả `HTTP 503` với `title: "Dich vu cham bai khong phan hoi"` (`gRPC DeadlineExceeded` khi kênh đang thử nối lại trong 3 giây hoặc `gRPC Unavailable: Error connecting to subchannel.`) | Nhờ đặt `deadline` 3s và khối `catch (RpcException)` trả `503`, dịch vụ biên báo rõ sự cố nội bộ thay vì sập `500` |
| 5 | Gửi `POST /api/submissions` thiếu trường `"answerText"` | Trước khi sửa: `500 ArgumentNullException`; sau khi sửa `request.AnswerText ?? ""`: `200 OK` với `score = 3` | Sau khi sửa: trả `HTTP 200`, `score = 3` (trước khi sửa văng `ArgumentNullException`) | Trường `string` của Protobuf cấm giá trị `null`; cần dùng toán tử `?? ""` (hoặc trả `400`) ở API biên |
| 6 | Gọi `MultiplicationTable` với `Number = 10` và `Sqrt(-4)` trong `CalcGrpc` | Máy chủ kiểm tra đầu vào và ném `InvalidArgument` kèm thông điệp cụ thể | `MultiplicationTable(10)` → `InvalidArgument - So phai tu 1 den 9.`; `Sqrt(-4)` → `InvalidArgument - So am khong co can bac hai.` | Lỗi nghiệp vụ được truyền nguyên vẹn mã trạng thái và mô tả qua `RpcException` |
| 7 | Gọi `GetSubmissionHistory` với `student_id = ""` (BT1) | Máy chủ ném `StatusCode.InvalidArgument` yêu cầu nhập `student_id` | `RpcException: InvalidArgument - Thieu student_id.` | `GradingService.GetSubmissionHistory` kiểm tra `string.IsNullOrWhiteSpace(request.StudentId)` trước khi truy vấn kho |
| 8 | Đổi số thứ tự trường ở `.proto` phía máy khách (`a = 2; b = 1`) so với máy chủ (`a = 1; b = 2`) | Không báo lỗi biên dịch hay ngoại lệ, nhưng kết quả phép trừ/chia bị đảo ngược (`Subtract(10,3) = -7`) | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` (sai im lặng); đổi tên trường (`so_thu_nhat = 1`) vẫn đúng | Trên dây mạng Protobuf chỉ truyền **số thứ tự trường**, không truyền tên trường; đã phát hành hợp đồng tuyệt đối không đổi số thứ tự |
| 9 | Đổi tên `rpc Add` thành `Cong` trong `calculator.proto` mà chưa sửa `CalculatorService.cs` | Trình biên dịch C# báo lỗi không tìm thấy phương thức để `override` | Lỗi build `CS0115: no suitable method found to override` | Lệch hợp đồng bị phát hiện ngay lúc biên dịch nhờ mã sinh từ tệp `.proto` chung |

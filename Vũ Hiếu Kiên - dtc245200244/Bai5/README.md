# Bài 5 – Giao tiếp giữa các dịch vụ với gRPC (CalcGrpc & EduSubmit gRPC)

Báo cáo thực hành môn **Phát triển ứng dụng phân tán – Bài 5: Giao tiếp giữa các dịch vụ với gRPC**.

---

## 1. Giới thiệu bài 5

Trong kiến trúc hệ thống phân tán hiện đại, một ứng dụng không còn nằm gọn trong một tiến trình duy nhất (monolith) mà được tách thành nhiều dịch vụ chuyên trách. Bài 5 minh họa mô hình **giao tiếp đồng bộ giữa các dịch vụ bằng gRPC** dựa trên HTTP/2 và Protocol Buffers (`.proto`), kết hợp với API hướng máy khách (REST/JSON) ở ranh giới ngoài:

- **Phần 1 (`CalcGrpc`)**: Thực hành các kỹ thuật gRPC cốt lõi thông qua dịch vụ máy tính hỗ trợ 4 phép tính Unary RPC, xử lý lỗi `RpcException`, `Deadline`, `CancellationToken` và `Server Streaming` (bảng cửu chương).
- **Phần 2 (`GrpcSubmissionSystem` – EduSubmit gRPC)**: Tách chức năng nộp bài và chấm bài thành hai dịch vụ độc lập giao tiếp nội bộ bằng gRPC, đồng thời hoàn thành bài tập bắt buộc **BT1 (`GetSubmissionHistory`)**.

---

## 2. Mục tiêu

- Hiểu bản chất RPC (client stub, server stub, marshalling/unmarshalling) và 3 trụ cột của gRPC (HTTP/2, Protocol Buffers, 4 kiểu gọi RPC).
- Phân biệt rạch ròi giữa **API hướng máy khách (cửa trước: REST/JSON)** và **API nội bộ giữa các dịch vụ (cửa sau: gRPC/Protobuf)**.
- Viết hợp đồng `.proto` trước khi viết mã nghiệp vụ và cấu hình `Grpc.Tools` sinh mã `Server` / `Client` tự động từ **cùng một tệp `.proto`**.
- Xử lý đầy đủ lỗi RPC (`RpcException`, `StatusCode`), đặt `deadline` (3 giây), truyền `CancellationToken` (`HttpContext.RequestAborted`) và ánh xạ lỗi dịch vụ nội bộ sang `503 Service Unavailable` ở API biên ngoài.
- Đo lường và phân tích sự khác biệt về kích thước gói tin giữa JSON và Protobuf.
- Hoàn thiện bài tập bắt buộc **BT1: `GetSubmissionHistory`**.

---

## 3. Công nghệ sử dụng

- **Ngôn ngữ & Nền tảng**: C#, .NET 10 SDK (`10.0.405`), ASP.NET Core Minimal API / gRPC.
- **Công cụ**: Visual Studio Code, PowerShell, .NET CLI, Git (`2.56.1.windows.2`), VS Code REST Client (`requests.http`).
- **Các gói NuGet đã cài đặt**:
  - Máy chủ gRPC (`CalcGrpcService`, `Grading.GrpcService`): `Grpc.AspNetCore` (`2.85.0`) — bao gồm luôn công cụ sinh mã và thư viện Protobuf.
  - Máy khách gRPC (`CalcGrpcClient`, `Submission.GrpcApi`, `Submission.GrpcClient`):
    - `Google.Protobuf` (`3.37.0`)
    - `Grpc.Net.Client` (`2.85.0`)
    - `Grpc.Tools` (`2.86.0`)

---

## 4. Cấu trúc thư mục

```text
Bai5/
├── .gitignore
├── README.md
├── requests.http
├── CalcGrpc/
│   ├── CalcGrpc.slnx
│   └── src/
│       ├── CalcGrpcService/
│       │   ├── Protos/
│       │   │   └── calculator.proto
│       │   ├── Services/
│       │   │   └── CalculatorService.cs
│       │   ├── Properties/launchSettings.json
│       │   ├── appsettings.json
│       │   ├── CalcGrpcService.csproj
│       │   └── Program.cs
│       └── CalcGrpcClient/
│           ├── CalcGrpcClient.csproj
│           └── Program.cs
├── GrpcSubmissionSystem/
│   ├── GrpcSubmissionSystem.slnx
│   └── src/
│       ├── Grading.GrpcService/
│       │   ├── Protos/
│       │   │   └── grading.proto
│       │   ├── Services/
│       │   │   ├── GradingService.cs
│       │   │   └── SubmissionHistoryStore.cs
│       │   ├── Properties/launchSettings.json
│       │   ├── appsettings.json
│       │   ├── Grading.GrpcService.csproj
│       │   └── Program.cs
│       ├── Submission.GrpcApi/
│       │   ├── Properties/launchSettings.json
│       │   ├── appsettings.json
│       │   ├── Submission.GrpcApi.csproj
│       │   └── Program.cs
│       └── Submission.GrpcClient/
│           ├── Submission.GrpcClient.csproj
│           └── Program.cs
├── KiemThu/
│   ├── README.md          (giữ chỗ cho KichBanTest.cs nếu giảng viên cung cấp)
│   └── TuKiemThu.ps1      (bộ kiểm thử thay thế tự động 16 ca)
└── screenshots/
    └── README.md
```

---

## 5. Kiến trúc `CalcGrpc`

- **`CalcGrpcService` (cổng `5200`, HTTP/2 không TLS)**:
  - Kế thừa `Calculator.CalculatorBase` được sinh trong `obj/` từ `Protos/calculator.proto`.
  - Cài đặt 4 thủ tục Unary (`Add`, `Subtract`, `Multiply`, `Divide` có kiểm tra chia cho `0` -> `StatusCode.InvalidArgument`) và 1 thủ tục Server Streaming (`MultiplicationTable` kiểm tra `number` trong `[1..9]`, ghi `10` dòng vào `responseStream`, chờ `delay_ms` với `context.CancellationToken`).
  - Ép Kestrel chạy giao thức `Http2` trong `appsettings.json` để hỗ trợ gRPC trên `http://` không TLS.
- **`CalcGrpcClient` (Console)**:
  - Tạo `GrpcChannel.ForAddress("http://localhost:5200")` và `new Calculator.CalculatorClient(channel)`.
  - Gọi đủ 4 phép tính, kiểm thử lỗi chia 0 (`InvalidArgument`), deadline quá khứ (`DeadlineExceeded`), hủy yêu cầu (`Cancelled`), bảng cửu chương 7 đủ 10 dòng, stream deadline 700 ms bị cắt sau 4 dòng (`DeadlineExceeded`), và stream bị hủy sau 3 dòng (`Cancelled`).

---

## 6. Kiến trúc `EduSubmit gRPC` (API ngoài vs API nội bộ)

Hệ thống tách làm hai tầng ranh giới rõ ràng:

| Thành phần | Vai trò | Ranh giới | Giao thức & Định dạng | Cổng |
|---|---|---|---|---:|
| Máy khách ngoài (REST Client / PowerShell / Web) | Người dùng / hệ thống ngoài gửi bài nộp | Ngoài hệ thống | HTTP/1.1 + REST/JSON | — |
| **`Submission.GrpcApi`** | **Cổng biên ngoài (API Gateway) + gRPC Client nội bộ** | Biên ngoài → Nội bộ | Nhận REST/JSON, gọi gRPC/Protobuf | `5000` |
| **`Grading.GrpcService`** | **Dịch vụ chấm bài nội bộ (gRPC Server)** | Nội bộ (sau tường lửa) | HTTP/2 + gRPC/Protobuf | `5101` |
| **`Submission.GrpcClient`** | Console Client kiểm thử trực tiếp gRPC + đo byte + BT1 | Nội bộ / Kiểm thử | HTTP/2 + gRPC/Protobuf | — |

**Phân biệt API ngoài và API nội bộ:**
- **API ngoài (`Submission.GrpcApi`)**: Giao tiếp bằng REST + JSON để trình duyệt, ứng dụng di động, REST Client dễ dàng gọi và gỡ lỗi; xử lý kiểm tra dữ liệu đầu vào (`400 Bad Request`) và che giấu lỗi nội bộ thành `503 Service Unavailable` khi dịch vụ chấm gặp sự cố.
- **API nội bộ (`Grading.GrpcService`)**: Chỉ mở HTTP/2 + Protobuf phục vụ giao tiếp giữa các dịch vụ trong hệ thống; trình duyệt gọi trực tiếp bằng HTTP/1.1 sẽ nhận `400 Bad Request` (`HTTP/2 only endpoint`).

---

## 7. Sơ đồ luồng `REST → gRPC → REST`

```mermaid
flowchart LR
    C["Máy khách ngoài<br/>(REST Client / PowerShell)"] -->|"1. POST /api/submissions<br/>HTTP/1.1 + JSON"| API["Submission.GrpcApi (:5000)<br/>MapPost + Validation + DI"]
    API -->|"2. GradeSubmissionAsync<br/>HTTP/2 + Protobuf (deadline 3s)"| GS["Grading.GrpcService (:5101)<br/>GradingService.GradeSubmission"]
    GS -->|"3. GradeSubmissionReply<br/>Protobuf"| API
    API -->|"4. 200 OK (hoặc 503 nếu RpcException)<br/>JSON"| C
```

**4 bước chuyển đổi định dạng dữ liệu trên một lượt nộp bài:**
1. ASP.NET Core đọc HTTP JSON thành C# record `SubmitAssignmentRequest` và kiểm tra tính hợp lệ (`assignmentId > 0`, `studentId` không rỗng, `answerText != null`).
2. `Submission.GrpcApi` cấp `submissionId` tự tăng từ `1001`, đóng gói thành `GradeSubmissionRequest` (Protobuf) và gọi `GradeSubmissionAsync` kèm `deadline: DateTime.UtcNow.AddSeconds(3)` và `cancellationToken: httpContext.RequestAborted`.
3. `Grading.GrpcService` mở gói thành `GradeSubmissionRequest`, chấm điểm theo độ dài `AnswerText.Trim()`, lưu vào `SubmissionHistoryStore` (phục vụ BT1), và trả `GradeSubmissionReply` qua HTTP/2.
4. `Submission.GrpcApi` chuyển `GradeSubmissionReply` thành `SubmissionResult` (JSON) trả `200 OK`; nếu có `RpcException` (dịch vụ chấm tắt hoặc quá deadline 3 giây), API bắt ngoại lệ và trả `503 Service Unavailable`.

---

## 8. Giải thích các file `.proto`

### `CalcGrpc/src/CalcGrpcService/Protos/calculator.proto`
- `syntax = "proto3";`, `option csharp_namespace = "CalcGrpc";`, `package calc;` (tạo đường dẫn gRPC `/calc.Calculator/<Method>`).
- Gồm 5 thủ tục: 4 Unary (`Add`, `Subtract`, `Multiply`, `Divide`) dùng chung `CalcRequest(double a = 1, double b = 2)` và `CalcReply(double result = 1)`, cùng 1 Server Streaming (`MultiplicationTable(TableRequest) returns (stream TableRow)`).

### `GrpcSubmissionSystem/src/Grading.GrpcService/Protos/grading.proto`
- `syntax = "proto3";`, `option csharp_namespace = "EduSubmit.Grpc";`, `package edusubmit.grading;` (tạo đường dẫn `/edusubmit.grading.GradingService/<Method>`).
- Gồm 2 thủ tục trong `service GradingService`:
  - `GradeSubmission (GradeSubmissionRequest) returns (GradeSubmissionReply)` — chấm bài Unary.
  - `GetSubmissionHistory (HistoryRequest) returns (HistoryReply)` — **BT1 bắt buộc**, trả danh sách `repeated GradeRecord` theo `student_id`.
- Cả máy chủ (`GrpcServices="Server"`) và hai máy khách (`GrpcServices="Client"`) đều trỏ về **duy nhất một tệp `grading.proto`** này để đảm bảo không bao giờ lệch hợp đồng.

---

## 9. Hướng dẫn cài đặt

1. Cài **.NET 10 SDK** (đã cài trên máy: `10.0.405`, kiểm tra bằng `dotnet --info`).
2. Cài **Git** (đã cài trên máy: `2.56.1.windows.2`, kiểm tra bằng `git --version`).
3. Mở thư mục `C:\Bai5` trong **Visual Studio Code**.
4. (Khuyến nghị) Cài extension **REST Client** (`humao.rest-client`) trong VS Code để bấm *Send Request* trực tiếp trong `requests.http`.

---

## 10. Hướng dẫn build

```powershell
# Build Phần 1: CalcGrpc
cd C:\Bai5\CalcGrpc
dotnet build CalcGrpc.slnx

# Build Phần 2: GrpcSubmissionSystem
cd C:\Bai5\GrpcSubmissionSystem
dotnet build GrpcSubmissionSystem.slnx
```

Sau khi build, kiểm tra mã sinh tự động trong `obj\Debug\net10.0\Protos\`:
- Máy chủ `CalcGrpcService`: có `Calculator.CalculatorBase`.
- Máy khách `CalcGrpcClient`: có `Calculator.CalculatorClient` (không có `CalculatorBase`).
- Máy chủ `Grading.GrpcService`: có `GradingService.GradingServiceBase`.
- Máy khách `Submission.GrpcApi` và `Submission.GrpcClient`: có `GradingService.GradingServiceClient`.

---

## 11. Hướng dẫn chạy từng project (dành cho sinh viên mới học)

### Phần 1: Chạy `CalcGrpc` (2 terminal)

**Terminal 1 (Máy chủ gRPC cổng 5200):**
```powershell
cd C:\Bai5\CalcGrpc
dotnet run --project src/CalcGrpcService --urls http://localhost:5200
```

**Terminal 2 (Máy khách Console):**
```powershell
cd C:\Bai5\CalcGrpc
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

### Phần 2: Chạy `EduSubmit gRPC` (3 terminal)

**Terminal 1 (Dịch vụ chấm bài gRPC cổng 5101):**
```powershell
cd C:\Bai5\GrpcSubmissionSystem
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
```

**Terminal 2 (Web API REST cổng 5000):**
```powershell
cd C:\Bai5\GrpcSubmissionSystem
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
```

**Terminal 3 (Gửi request REST hoặc chạy Console gRPC Client):**
- Cách A — Mở file `C:\Bai5\requests.http` trong VS Code và bấm `Send Request` ở từng ca.
- Cách B — Gửi bằng PowerShell:
```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
```
- Cách C — Chạy `Submission.GrpcClient` gọi trực tiếp cổng `5101` (đo byte JSON/Protobuf và kiểm thử BT1):
```powershell
cd C:\Bai5\GrpcSubmissionSystem
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101
```

---

## 12. Kết quả kiểm thử

> **Lưu ý về công cụ kiểm thử `KichBanTest.cs`**: File kiểm thử 24 ca của giảng viên (`KiemThu/KichBanTest.cs`) không có sẵn trong workspace. Thay vào đó, thư mục `KiemThu/` được giữ chỗ sẵn cho `KichBanTest.cs` và bổ sung script kiểm thử thay thế tự động `KiemThu/TuKiemThu.ps1` để chạy kiểm chứng toàn bộ chức năng.

Kết quả chạy thực tế `powershell -ExecutionPolicy Bypass -File .\KiemThu\TuKiemThu.ps1`: **16/16 ca PASS (`Passed: 16 | Failed: 0`)**:

| Nhóm | Ca kiểm thử | Kết quả thực tế |
|---|---|---|
| Build | Build `CalcGrpc.slnx` | Pass (`0 Warning, 0 Error`) |
| Build | Build `GrpcSubmissionSystem.slnx` | Pass (`0 Warning, 0 Error`) |
| CalcGrpc | 4 phép tính Unary (`Add(10,20)`, `Subtract(10,3)`, `Multiply(7,8)`, `Divide(100,4)`) | Pass (`30`, `7`, `56`, `25`) |
| CalcGrpc | `Divide(10, 0)` | Pass (`InvalidArgument - Khong the chia cho 0.`) |
| CalcGrpc | Deadline quá khứ & `CancellationToken` | Pass (`DeadlineExceeded`, `Cancelled`) |
| CalcGrpc | Server Streaming bảng cửu chương 7 (`delay_ms = 200`) | Pass (nhận đủ 10 dòng `7 x 1 = 7` .. `7 x 10 = 70`) |
| CalcGrpc | Streaming bảng 9 với deadline 700 ms (200 ms/dòng) | Pass (nhận 4 dòng đầu rồi dừng với `DeadlineExceeded`; server log `Service method 'MultiplicationTable' canceled.`) |
| REST (`:5000`) | Ca 1: `GET /` | Pass (`200 OK`: `Submission.GrpcApi dang chay...`) |
| REST (`:5000`) | Ca 2: `POST /api/submissions` (60 ký tự) | Pass (`200 OK`, `submissionId: 1001`, `score: 8`, `grader: Grading.GrpcService`) |
| REST (`:5000`) | Ca 3: `POST /api/submissions` (`answerText = "ok"`) | Pass (`200 OK`, `submissionId: 1002`, `score: 3`) |
| REST (`:5000`) | Ca 4: `POST /api/submissions` thiếu `answerText` | Pass (`400 Bad Request`: `{"error":"Thieu truong answerText trong JSON."}`, không lỗi 500) |
| REST (`:5000`) | Ca 5: `POST /api/submissions` JSON sai định dạng | Pass (`400 Bad Request`) |
| REST (`:5000`) | Ca 7: `POST /api/submissions` >= 80 ký tự | Pass (`200 OK`, `score: 10`) |
| REST (`:5000`) | Ca 8: `POST /api/submissions` `studentId` rỗng | Pass (`400 Bad Request`: `{"error":"studentId khong duoc de trong."}`) |
| REST (`:5000`) | Ca 6: Tắt `Grading.GrpcService` rồi gửi `POST /api/submissions` | Pass (`503 Service Unavailable`) |
| gRPC (`:5101`) | `Submission.GrpcClient` (gọi trực tiếp, đo byte, BT1) | Pass (`134 B` vs `79 B`, `SV001` 2 bài, `SV002` 1 bài, `SV999` 0 bài, rỗng -> `InvalidArgument`) |

---

## 13. BT1 `GetSubmissionHistory`

- **Hợp đồng trong `grading.proto`** (thuộc `service GradingService`, package `edusubmit.grading`):
  - `rpc GetSubmissionHistory (HistoryRequest) returns (HistoryReply);`
  - `HistoryRequest { string student_id = 1; }`
  - `HistoryReply { string student_id = 1; repeated GradeRecord records = 2; }`
  - `GradeRecord { int32 submission_id = 1; int32 assignment_id = 2; string student_id = 3; int32 score = 4; string feedback = 5; string graded_at = 6; }`
- **Triển khai**:
  - `SubmissionHistoryStore` được đăng ký `Singleton` trong DI, sử dụng `Dictionary<string, List<GradeRecord>>` kèm `Lock` đồng bộ an toàn đa luồng.
  - Mỗi lần `GradeSubmission` chạy thành công sẽ tự động lưu bản ghi vào kho theo `student_id`.
  - `GetSubmissionHistory` kiểm tra `string.IsNullOrWhiteSpace(request.StudentId)`: nếu rỗng thì ném `RpcException(StatusCode.InvalidArgument, "Thieu student_id.")`; ngược lại trả đúng danh sách bản ghi theo thứ tự thời gian của riêng sinh viên đó (hoặc danh sách rỗng nếu chưa có bài nộp).
- **Kết quả chạy thực tế trong `Submission.GrpcClient`**:
  - Nộp bài `1001` (`SV001`, 8 điểm), `1002` (`SV002`, 3 điểm), `1003` (`SV001`, 10 điểm).
  - `GetSubmissionHistory("SV001")`: trả đúng 2 bản ghi (`1001` và `1003`), không lẫn `1002` của `SV002`.
  - `GetSubmissionHistory("SV002")`: trả đúng 1 bản ghi (`1002`).
  - `GetSubmissionHistory("SV999")`: trả 0 bản ghi (danh sách rỗng).
  - `GetSubmissionHistory("")`: nhận `RpcException` với `StatusCode.InvalidArgument - Thieu student_id.`.

---

## 14. So sánh REST vs gRPC và JSON vs Protobuf

### Bảng so sánh REST và gRPC

| Tiêu chí | REST | gRPC |
|---|---|---|
| Giao thức | HTTP (HTTP/1.1 hoặc HTTP/2) | HTTP/2 |
| Định dạng | JSON (văn bản) | Protobuf (nhị phân) |
| Hợp đồng | URI và DTO | `.proto` |
| Sinh mã | Không bắt buộc | Có (`Grpc.Tools`) |
| Giao tiếp | Máy khách – API | Dịch vụ – dịch vụ |
| Kiểu dữ liệu | Văn bản | Nhị phân |

### Số liệu thực tế đo kích thước gói tin từ `Submission.GrpcClient`

Với cùng một bài nộp (`submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`, `answerText = "gRPC dung hop dong .proto de tao client stub va server stub."`):

| Nội dung | JSON (UTF-8) | Protobuf (`CalculateSize() + 5 byte khung gRPC`) | Tỷ lệ Protobuf / JSON |
|---|---:|---:|---:|
| 1 yêu cầu (`GradeSubmissionRequest`) | 134 byte | 79 byte (`74` payload + `5` khung) | 59,0% |
| 1 phản hồi (`GradeSubmissionReply`) | 127 byte | 84 byte (`79` payload + `5` khung) | 66,1% |
| **Tổng (1 lượt gọi + trả)** | **261 byte** | **163 byte** | **62,5%** |

Chuỗi byte Protobuf thực tế của yêu cầu (hex):
`08E90710011A055356303031223C675250432064756E6720686F7020646F6E67202E70726F746F2064652074616F20636C69656E7420737475622076612073657276657220737475622E`

**Giải thích:**
- **Vì sao Protobuf nhỏ hơn JSON**: Protobuf mã hóa nhị phân (varint cho số nguyên, độ dài trực tiếp cho chuỗi) và loại bỏ hoàn toàn dấu ngoặc nhọn, dấu ngoặc kép, dấu hai chấm và tên trường lặp đi lặp lại.
- **Vì sao Protobuf không gửi tên trường**: Cả hai phía cùng biên dịch từ một tệp `.proto` nên đã biết trước số thứ tự trường (`1`, `2`, `3`, `4`) ứng với thuộc tính nào. Trên dây chỉ truyền tag (số thứ tự + kiểu dây) và giá trị (ví dụ `08 E9 07` là trường `1 = 1001`, `1A 05 53 56 30 30 31` là trường `3 = "SV001"`).
- **Vì sao không được tùy ý đổi số thứ tự trường**: Vì tên trường không đi trên dây; nếu một bên đổi `a = 1; b = 2` thành `a = 2; b = 1` thì không có lỗi biên dịch nhưng dữ liệu sẽ bị hoán đổi im lặng (`Subtract(10, 3) = -7`).
- **Vì sao gRPC không nhất thiết nhanh hơn REST trong mọi tình huống**: Với các gói tin nhỏ gửi tuần tự trên cùng máy (`localhost`), chi phí đóng khung HTTP/2, nén header HPACK và phân tích đường ống gRPC khiến thời gian 1 lượt gọi có thể ngang bằng hoặc nhỉnh hơn REST đôi chút. Lợi thế tốc độ của gRPC thể hiện rõ khi truyền payload lớn, gọi song song (multiplexing nhiều luồng trên 1 kết nối TCP), qua mạng thật có băng thông hạn chế hoặc dùng streaming.

---

## 15. Bảng phá thử (5 thí nghiệm thực tế có kiểm soát)

Tất cả các thí nghiệm dưới đây đều được ghi dự đoán trước, chạy thực tế trên hệ thống, ghi nhận kết quả thật và khôi phục nguyên trạng cấu hình ngay sau khi kiểm tra:

| Thao tác | Dự đoán trước khi chạy | Kết quả thực tế | Giải thích |
|---|---|---|---|
| **1. Đổi `GradingUrl` thành `http://127.0.0.1:5999` (cổng không chạy dịch vụ)** rồi gửi `POST /api/submissions` | `Submission.GrpcApi` không kết nối được dịch vụ chấm, bắt `RpcException` (`Unavailable`) và trả về HTTP `503`, không sập lỗi `500`. | API trả HTTP `503 Service Unavailable`: `{"title":"Dich vu cham bai khong phan hoi","status":503,"detail":"gRPC Unavailable: Error connecting to subchannel."}` | Lỗi mạng/dịch vụ nội bộ tắt được bắt qua `RpcException` tại tầng gateway và chuyển sang `503` thay vì để sập API biên. |
| **2. Xóa khối `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }`** trong `Grading.GrpcService/appsettings.json` | Kestrel khi chạy `http://` không TLS mặc định chỉ bật HTTP/1.1 nên client gRPC gọi HTTP/2 sẽ lỗi giao thức `HTTP_1_1_REQUIRED`. | API trả HTTP `503` với detail: `gRPC Internal: Error starting gRPC call. HttpRequestException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP_1_1_REQUIRED' (0xd).` | gRPC bắt buộc HTTP/2; khi chạy `http://` (không có ALPN từ TLS), phải ép `Protocols: Http2` trong Kestrel. |
| **3. Đổi số thứ tự trường ở 1 phía `CalcGrpcClient` (`a = 2; b = 1`)** rồi chạy `Subtract(10, 3)` và `Divide(100, 4)` | Build thành công và không báo lỗi runtime, nhưng kết quả phép trừ và phép chia bị đảo ngược im lặng (`-7` và `0.04`). | `Add(10, 20) = 30`, `Subtract(10, 3) = -7`, `Divide(100, 4) = 0,04` (sai im lặng, không có ngoại lệ). | Trên dây Protobuf chỉ truyền số thứ tự trường (`1`, `2`), không truyền tên trường `a`, `b`; đổi số ở một phía làm gán nhầm giá trị giữa hai tham số. |
| **4. Đổi `GrpcServices="Client"` thành `"Server"`** trong `Submission.GrpcApi.csproj` | Build thất bại vì `Grpc.Tools` chỉ sinh `GradingServiceBase`, không sinh `GradingServiceClient`. | `Build FAILED. 2 Error(s)`: `error CS0426: The type name 'GradingServiceClient' does not exist in the type 'GradingService'`. | Thuộc tính `GrpcServices` điều khiển loại stub được sinh ra trong `obj/`: `"Server"` sinh lớp cơ sở `*Base`, `"Client"` sinh lớp gọi `*Client`. |
| **5. Gửi yêu cầu HTTP/1.1 tới `http://localhost:5101/`** (như trình duyệt web mở cổng gRPC) | Máy chủ gRPC chỉ nhận HTTP/2 nên từ chối kết nối HTTP/1.1 với mã `400 Bad Request`. | `HTTP/1.1 400 Bad Request` kèm nội dung `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | Kestrel cấu hình `Protocols: Http2` không phục vụ trình duyệt dùng HTTP/1.1; điều này cũng chứng minh vì sao trình duyệt cần đi qua API biên `Submission.GrpcApi`. |

---

## 16. Câu hỏi thiết kế và khái niệm gRPC cốt lõi

### Năm câu hỏi thiết kế bắt buộc

1. **Vì sao `Submission.GrpcApi` gọi `Grading.GrpcService` bằng gRPC, nhưng máy khách bên ngoài vẫn sử dụng REST?**
   - Ranh giới **bên ngoài (client-facing)** cần giao thức phổ biến, trình duyệt/mobile/REST Client gọi trực tiếp được, dễ đọc JSON và gỡ lỗi nên dùng REST. Ranh giới **bên trong (internal)** là giao tiếp dịch vụ – dịch vụ sau tường lửa, cần hợp đồng chặt chẽ, payload nhị phân nhỏ gọn và hiệu năng cao trên HTTP/2 nên dùng gRPC. Hai thế giới gặp nhau ở `Submission.GrpcApi`.

2. **Vì sao `GradeSubmission` sử dụng Unary RPC?**
   - Nghiệp vụ chấm một bài nộp theo mô hình **1 yêu cầu → 1 phản hồi** và API nộp bài cần chờ ngay kết quả điểm để trả về JSON cho sinh viên. Do đó Unary RPC là phù hợp và đơn giản nhất (trong khi `WatchSubmissions` ở BT2 dùng Server Streaming vì nhận luồng nhiều cập nhật).

3. **Ý nghĩa của `submission_id`, `assignment_id`, `student_id`, `answer_text` và số thứ tự trường trong Protobuf?**
   - Đây là các trường dữ liệu của `GradeSubmissionRequest`: mã bài nộp (`= 1`), mã bài tập (`= 2`), mã sinh viên (`= 3`), nội dung câu trả lời (`= 4`). Trong Protobuf, các con số `1, 2, 3, 4` là **định danh nhị phân trên dây** (field number), không phải giá trị mặc định. Tên trường có thể đổi nhưng số thứ tự trường đã phát hành tuyệt đối không được đổi để tránh lệch dữ liệu giữa hai dịch vụ.

4. **Vì sao phải đặt deadline 3 giây và khi dịch vụ chấm bị tắt phải trả `503`?**
   - Trong hệ thống phân tán, lời gọi mạng không bao giờ được phép chờ vô hạn làm treo thread của API cổng; `deadline: DateTime.UtcNow.AddSeconds(3)` giúp tự động cắt khi quá hạn và lan truyền tín hiệu hủy sang máy chủ. Khi dịch vụ chấm bị tắt (`Unavailable`) hoặc quá hạn (`DeadlineExceeded`), `Submission.GrpcApi` bắt `RpcException` và trả `503 Service Unavailable` để báo đúng cho máy khách là dịch vụ phụ thuộc tạm thời không sẵn sàng, tránh trả nhầm lỗi `500 Internal Server Error`.

5. **Vì sao `Grading.GrpcService` khai báo `GrpcServices="Server"`, còn `Submission.GrpcApi` và `Submission.GrpcClient` khai báo `GrpcServices="Client"`?**
   - `GrpcServices="Server"` bảo `Grpc.Tools` sinh lớp trừu tượng `GradingService.GradingServiceBase` để máy chủ kế thừa và hiện thực logic chấm bài. Ngược lại, cả `Submission.GrpcApi` (dù là Web API ở ngoài nhưng đóng vai trò **máy khách gRPC** ở bên trong) và `Submission.GrpcClient` đều là bên gọi thủ tục nên khai báo `GrpcServices="Client"` để sinh `GradingService.GradingServiceClient`.

### Giải thích các thành phần & khái niệm gRPC trong bài

- **`AddGrpc()`**: Đăng ký các dịch vụ lõi gRPC của ASP.NET Core vào DI container (xử lý HTTP/2, đóng gói/mở gói Protobuf, pipeline gọi RPC).
- **`MapGrpcService<T>()`**: Ánh xạ lớp dịch vụ gRPC cụ thể vào tuyến định tuyến chuẩn `/<package>.<Service>/*` (ví dụ `/calc.Calculator/Add`, `/edusubmit.grading.GradingService/GradeSubmission`).
- **`GrpcChannel`**: Đại diện cho kết nối HTTP/2 tới một địa chỉ máy chủ gRPC; cần đăng ký `Singleton` trong Web API để tái sử dụng kết nối TCP/HTTP/2 cho mọi request thay vì tạo mới liên tục.
- **`GradingServiceClient`**: Lớp client stub được sinh tự động từ `.proto` nhận vào `GrpcChannel`, giúp gọi RPC từ xa bằng cú pháp giống như gọi hàm C# bất đồng bộ (`GradeSubmissionAsync`).
- **`HTTP/2`**: Giao thức truyền tải nền tảng của gRPC, hỗ trợ ghép kênh (multiplexing nhiều stream trên 1 kết nối TCP), khung nhị phân và nén header HPACK.
- **`RpcException` & `StatusCode`**: Cơ chế báo lỗi chuẩn của gRPC qua trailer `grpc-status` (ví dụ `InvalidArgument` ~ 400, `Unavailable` ~ 503, `DeadlineExceeded` ~ 504, `Cancelled` ~ 499).
- **`Server Streaming`**: Kiểu gọi 1 yêu cầu từ client nhận về luồng nhiều phần tử tuần tự từ server qua `IServerStreamWriter<T>` và đọc bằng `await foreach (var x in call.ResponseStream.ReadAllAsync())`.
- **`CancellationToken`**: Cơ chế truyền tín hiệu hủy (khi client hủy chủ động, đóng request HTTP `HttpContext.RequestAborted`, hoặc hết `deadline`) để máy chủ (`context.CancellationToken`) dừng xử lý sớm, tránh lãng phí tài nguyên.

---

## 17. Kết luận & Chuẩn bị Pull Request

Bài thực hành đã hoàn thành đầy đủ cả hai solution `CalcGrpc` và `GrpcSubmissionSystem`, cài đặt bắt buộc **BT1 `GetSubmissionHistory`**, kiểm thử đầy đủ qua `TuKiemThu.ps1` (16/16 ca đạt), tạo `requests.http` (8 ca REST), thực hiện 5 thí nghiệm phá thử thực tế và lịch sử Git sạch (không chứa `bin/`, `obj/`).

### Thông tin chuẩn bị Pull Request (sinh viên điền thông tin cá nhân trước khi đẩy/tạo PR)

- **Tiêu đề PR**: `Bai5 - <MSSV> - <Họ tên>` *(Ví dụ: `Bai5 - DTC23... - Nguyen Van A` — giữ placeholder để sinh viên tự điền chính xác)*
- **Cập nhật tác giả Git (nếu cần trước khi push)**:
  ```powershell
  git config user.name "<Họ tên>"
  git config user.email "<email-sinh-vien>"
  ```
- **Mẫu mô tả PR đề xuất**:
  ```markdown
  ## Nội dung thực hiện – Bài 5 (gRPC)
  - Hoàn thiện Phần 1 (`CalcGrpc`): `calculator.proto`, `CalculatorService` (4 phép tính + chia 0 + Server Streaming `MultiplicationTable`), cấu hình Kestrel `Http2` (:5200) và `CalcGrpcClient`.
  - Hoàn thiện Phần 2 (`GrpcSubmissionSystem` – EduSubmit gRPC): `grading.proto`, `Grading.GrpcService` (:5101), `Submission.GrpcApi` (:5000, DI `GrpcChannel`, validation 400, deadline 3s, lỗi gRPC -> 503), `Submission.GrpcClient` (đo JSON 261 B vs Protobuf 163 B).
  - Hoàn thành BT1 bắt buộc: `GetSubmissionHistory` lưu và truy vấn lịch sử theo từng `student_id`.
  - Bổ sung `Bai5/requests.http` (8 ca REST), `Bai5/KiemThu/TuKiemThu.ps1` (16/16 ca PASS; ghi chú `KichBanTest.cs` của giảng viên chưa có sẵn trong workspace) và báo cáo `Bai5/README.md` (5 câu hỏi thiết kế, bảng phá thử 5 thí nghiệm, số liệu đo thực tế).
  ```

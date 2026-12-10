# BÁO CÁO THỰC HÀNH BÀI 5: GIAO TIẾP GIỮA CÁC DỊCH VỤ VỚI gRPC

Thư mục `Bai5` gồm hai bài thực hành theo lộ trình bài giảng:
1. **`CalcGrpc`** *(Phần 2 · Slide 30–47)*: Thực hành kỹ thuật gRPC cơ bản với dịch vụ máy tính `Calculator` (4 thủ tục unary `Add`, `Subtract`, `Multiply`, `Divide`, server streaming `MultiplicationTable`, xử lý lỗi `RpcException`, `deadline`, `CancellationToken`) ở cổng `5200`.
2. **`GrpcSubmissionSystem`** *(Phần 3 · Slide 48–60)*: Áp dụng gRPC vào hệ thống **EduSubmit** (`Grading.GrpcService` cổng `5101`, `Submission.GrpcApi` cổng `5000`, `Submission.GrpcClient`, Bước 8 phá thử và hợp đồng **BT1 · `GetSubmissionHistory`** trong `grading.proto`).

---

## TRẢ LỜI 3 CÂU HỎI ĐẦU GIỜ (SLIDE 3 & SLIDE 65)

1. **Hàm chấm bài `Grade(bai)` chuyển sang một máy khác. Có cách nào để chỗ gọi vẫn chỉ viết một dòng "gọi hàm" như cũ không?**
   * **Có.** Với gRPC, phía gọi chỉ cần viết một dòng như `var reply = await gradingClient.GradeSubmissionAsync(req, deadline: ...);`. Lớp `GradingService.GradingServiceClient` (client stub) do `Grpc.Tools` sinh tự động từ tệp `.proto` sẽ lo việc đóng gói tham số sang byte Protobuf (marshalling), gửi qua HTTP/2 và mở gói kết quả trả về. Tuy nhiên, vì là lời gọi qua mạng nên phải luôn bắt `RpcException`, đặt `deadline` và truyền `CancellationToken` khi cần hủy.
2. **Vì sao trình duyệt của sinh viên KHÔNG gọi thẳng dịch vụ chấm bài, mà phải đi qua API nộp bài?**
   * Dịch vụ chấm nội bộ `Grading.GrpcService` (cổng `5101`) chỉ nói **HTTP/2 + Protobuf nhị phân** (trình duyệt hoặc HTTP/1.1 gọi thẳng vào sẽ nhận `400 Bad Request`: *"An HTTP/1.x request was sent to an HTTP/2 only endpoint."*) và là **API nội bộ** đứng sau tường lửa. `Submission.GrpcApi` (cổng `5000`) đóng vai trò **cổng biên (gateway)** nhận REST/JSON từ bên ngoài, gọi gRPC vào dịch vụ chấm ở bên trong rồi trả JSON về cho máy khách.
3. **Cùng một bài nộp, gửi bằng JSON (REST) và bằng Protobuf (gRPC): bên nào nhỏ hơn, nhỏ hơn khoảng bao nhiêu phần trăm?**
   * **Protobuf nhỏ hơn**, vì trên đường truyền chỉ gửi **số thứ tự trường (field number)** kèm dữ liệu nhị phân, không gửi lặp lại tên trường.
   * **Số đo thực tế chạy từ `Submission.GrpcClient`:**
     * Yêu cầu (`GradeSubmissionRequest`): **JSON 134 byte** | **Protobuf 79 byte** (nhỏ hơn **~41%**, bằng **59%** so với JSON).
     * Phản hồi (`GradeSubmissionReply`): **JSON 127 byte** | **Protobuf 84 byte** (nhỏ hơn **~34%**, bằng **66%** so với JSON).
     * Tổng 1 lượt: **JSON 261 byte** | **Protobuf 163 byte** (nhỏ hơn **~37.5%**).

---

## CẤU TRÚC THƯ MỤC `Bai5`

```text
Bai5/
├─ README.md
├─ anh/                                    (36 ảnh minh chứng các bước & phá thử)
├─ CalcGrpc/
│  ├─ CalcGrpc.slnx
│  ├─ .gitignore
│  └─ src/
│     ├─ CalcGrpcService/                  (máy chủ gRPC, cổng 5200)
│     │  ├─ Protos/calculator.proto
│     │  ├─ Services/CalculatorService.cs
│     │  ├─ Program.cs
│     │  ├─ appsettings.json
│     │  └─ CalcGrpcService.csproj
│     └─ CalcGrpcClient/                   (máy khách console)
│        ├─ Program.cs
│        └─ CalcGrpcClient.csproj
└─ GrpcSubmissionSystem/
   ├─ GrpcSubmissionSystem.slnx
   ├─ .gitignore
   ├─ requests.http                        (9 ca kiểm thử REST ở cổng 5000)
   └─ src/
      ├─ Grading.GrpcService/              (dịch vụ chấm gRPC, cổng 5101)
      │  ├─ Protos/grading.proto           (có BT1 GetSubmissionHistory)
      │  ├─ Services/GradingHistoryStore.cs
      │  ├─ Services/GradingService.cs
      │  ├─ Program.cs
      │  ├─ appsettings.json
      │  └─ Grading.GrpcService.csproj
      ├─ Submission.GrpcApi/               (REST gateway cổng 5000 → gọi gRPC 5101)
      │  ├─ Program.cs
      │  ├─ appsettings.json
      │  └─ Submission.GrpcApi.csproj
      └─ Submission.GrpcClient/            (client console đo JSON vs Protobuf + BT1)
         ├─ Program.cs
         └─ Submission.GrpcClient.csproj
```

---

## PHẦN I: BÀI 1 — `CalcGrpc` (KỸ THUẬT gRPC CƠ BẢN)

### 1. Minh chứng các bước thực hiện (`Bước 1` → `Bước 8`)

#### Bước 1: Tạo solution hai project và cài gói gRPC cho từng phía (Slide 32)
* **Lệnh PowerShell thực hiện trong `D:\Code_demo\Bai5`:**
  ```powershell
  mkdir CalcGrpc; cd CalcGrpc
  dotnet new sln -n CalcGrpc
  dotnet new web -n CalcGrpcService -o src/CalcGrpcService
  dotnet new console -n CalcGrpcClient -o src/CalcGrpcClient
  dotnet sln add src/CalcGrpcService/CalcGrpcService.csproj
  dotnet sln add src/CalcGrpcClient/CalcGrpcClient.csproj
  dotnet add src/CalcGrpcService package Grpc.AspNetCore
  dotnet add src/CalcGrpcClient package Google.Protobuf
  dotnet add src/CalcGrpcClient package Grpc.Net.Client
  dotnet add src/CalcGrpcClient package Grpc.Tools
  dotnet new gitignore
  ```
* **Minh chứng:**
  ![Bước 1 - Tạo solution và cấu trúc dự án](anh/bai1-buoc1-tao-solution.jpg)
* **Ghi chú:** Ở lần chạy `dotnet add package` đầu tiên trong ảnh trên gặp lỗi tạm thời khi tải phiên bản từ NuGet và đã tạo thành công `.gitignore`; sau đó cả 4 gói đã được thêm đầy đủ vào `.csproj` (xem Bước 3) và solution biên dịch `0 Warning(s), 0 Error(s)`.

#### Bước 2: Viết hợp đồng `calculator.proto` trước khi viết dòng C# nào (Slide 33)
* **Thao tác:** Tạo `src/CalcGrpcService/Protos/calculator.proto` khai báo `syntax = "proto3"`, `option csharp_namespace = "CalcGrpc"`, `package calc`, `service Calculator` và 4 thông điệp (`CalcRequest`, `CalcReply`, `TableRequest`, `TableRow`).
* **Minh chứng:**
  ![Bước 2 - Hợp đồng calculator.proto](anh/bai1-buoc2-calculator-proto.jpg)
* **Trả lời câu kiểm tra Bước 2 (Câu ② và ③):**
  * **Có mấy thủ tục?** Có **5 thủ tục** trong `service Calculator`: `Add`, `Subtract`, `Multiply`, `Divide`, `MultiplicationTable`.
  * **Thủ tục nào là streaming?** `MultiplicationTable` là **server streaming** (`returns (stream TableRow)`).
  * **`CalcRequest` có mấy trường?** Có **2 trường**: `double a = 1;` và `double b = 2;`.

#### Bước 3: Khai báo `<Protobuf>` trong `.csproj`, build và sinh mã (Slide 34)
* **Thao tác:**
  * Trong `CalcGrpcService.csproj`: cài `Grpc.AspNetCore` (`2.85.0`) và khai báo `<Protobuf Include="Protos\calculator.proto" GrpcServices="Server" />` để sinh lớp cơ sở `Calculator.CalculatorBase`.
  * Trong `CalcGrpcClient.csproj`: cài `Google.Protobuf` (`3.36.2`), `Grpc.Net.Client` (`2.85.0`), `Grpc.Tools` (`2.86.0`) và trỏ tới cùng một tệp hợp đồng `<Protobuf Include="..\CalcGrpcService\Protos\calculator.proto" GrpcServices="Client" />` để sinh lớp gọi `Calculator.CalculatorClient`.
* **Minh chứng (`CalcGrpcService.csproj` - Server):**
  ![Bước 3 - Khai báo Protobuf Server trong CalcGrpcService.csproj](anh/bai1-buoc3-csproj-server.png)
* **Minh chứng (`CalcGrpcClient.csproj` - Client):**
  ![Bước 3 - Khai báo Protobuf Client trong CalcGrpcClient.csproj](anh/bai1-buoc3-csproj-client.jpg)
* **Kết quả kiểm tra:** Sau `dotnet build`, thư mục `obj/Debug/net10.0/` của hai project sinh đầy đủ `Calculator.cs` và `CalculatorGrpc.cs`; toàn bộ solution biên dịch thành công `0 Warning(s), 0 Error(s)`.

#### Bước 4: Hiện thực `CalculatorService` kế thừa `Calculator.CalculatorBase` (Slide 35)
* **Lệnh tạo thư mục và tệp dịch vụ:**
  ```powershell
  New-Item -ItemType Directory -Force -Path src/CalcGrpcService/Services
  New-Item -ItemType File -Force -Path src/CalcGrpcService/Services/CalculatorService.cs
  ```
* **Thao tác:** Cho lớp `CalculatorService` kế thừa `Calculator.CalculatorBase` và `override` 4 phép toán unary (`Add`, `Subtract`, `Multiply`, `Divide`). Trong `Divide`, nếu `request.B == 0` thì ném `RpcException` với `StatusCode.InvalidArgument` và thông điệp `"Khong the chia cho 0."`.
* **Minh chứng:**
  ![Bước 4 - Hiện thực CalculatorService](anh/bai1-buoc4-calculator-service.jpg)

#### Bước 5: Cấu hình `Program.cs` (`AddGrpc`, `MapGrpcService`) và HTTP/2 trong `appsettings.json` (Slide 36)
* **Thao tác:**
  * Trong `src/CalcGrpcService/Program.cs`: đăng ký `builder.Services.AddGrpc()`, ánh xạ `app.MapGrpcService<CalculatorService>()` và thêm `app.MapGet("/", () => "CalcGrpcService dang chay.")`.
  * Trong `src/CalcGrpcService/appsettings.json`: thêm khối `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }` để Kestrel chấp nhận HTTP/2 khi chạy `http://` không TLS.
* **Minh chứng (`Program.cs`):**
  ![Bước 5 - Cấu hình Program.cs phía Server](anh/bai1-buoc5-program-cs.png)
* **Minh chứng (`appsettings.json`):**
  ![Bước 5 - Cấu hình Kestrel Http2 trong appsettings.json](anh/bai1-buoc5-appsettings-json.png)

#### Bước 6 & Bước 7: Máy khách tạo kênh, tạo client, gọi unary & xử lý lỗi, deadline, hủy (Slide 37–38)
* **Thao tác (`src/CalcGrpcClient/Program.cs`):**
  * **Bước 6:** Tạo kênh `GrpcChannel.ForAddress(serverUrl)` (mặc định `http://localhost:5200`), tạo `new Calculator.CalculatorClient(channel)`, gọi `AddAsync(10, 20)` và `MultiplyAsync(7, 8)`.
  * **Bước 7:** Kiểm tra 3 cơ chế chống treo và bắt lỗi:
    1. Gọi `DivideAsync(10, 0)` → bắt `RpcException` (`StatusCode.InvalidArgument`).
    2. Gọi `AddAsync(1, 2)` với `deadline: DateTime.UtcNow.AddMilliseconds(-1)` → bắt `RpcException` (`StatusCode.DeadlineExceeded`).
    3. Tạo `CancellationTokenSource`, gọi `cts.Cancel()`, truyền `cancellationToken: cts.Token` vào `AddAsync(3, 4)` → bắt `RpcException` (`StatusCode.Cancelled`).
* **Minh chứng (`Program.cs` Client — Bước 6 & đầu Bước 7):**
  ![Bước 6 và 7 - Mã nguồn Client gọi unary, bắt lỗi và deadline](anh/bai1-buoc6-7-client-unary-loi.jpg)
* **Minh chứng (`Program.cs` Client — cuối Bước 7 & Bước 8):**
  ![Bước 7 và 8 - Mã nguồn Client hủy yêu cầu và đọc server streaming](anh/bai1-buoc7-8-client-huy-streaming.jpg)

#### Bước 8: Server streaming — bảng cửu chương `MultiplicationTable` (Slide 39)
* **Thao tác:**
  * Phía **Server** (`CalculatorService.cs`, dòng 25–45): kiểm tra `request.Number < 1 || request.Number > 9` thì ném `RpcException(StatusCode.InvalidArgument, "So phai tu 1 den 9.")`; lặp `i = 1..10`, ghi từng `TableRow` vào `responseStream.WriteAsync(...)`, in log `[Server] da gui dong {i}` và chờ `Task.Delay(request.DelayMs, context.CancellationToken)`.
  * Phía **Client** (`Program.cs`, dòng 51–54): gọi `client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 200 })` và đọc từng dòng qua `await foreach (var row in call.ResponseStream.ReadAllAsync())`.
* **Minh chứng (phía Server `CalculatorService.cs`):**
  ![Bước 8 - Server streaming MultiplicationTable](anh/bai1-buoc8-server-streaming.jpg)

#### Kết quả chạy thật hai tiến trình `CalcGrpcService` và `CalcGrpcClient` (Slide 40 — Tiêu chí "Chạy được")
* **Lệnh chạy trên 2 cửa sổ terminal:**
  * Terminal 1 (Server): `dotnet run --project src/CalcGrpcService --urls http://localhost:5200`
  * Terminal 2 (Client): `dotnet run --project src/CalcGrpcClient -- http://localhost:5200`
* **Minh chứng 2 cửa sổ chạy song song:**
  ![Chạy thật hai tiến trình CalcGrpcService và CalcGrpcClient](anh/bai1-chay-hai-tien-trinh.jpg)
* **Kết quả đầy đủ quan sát được:**
  * **Client:** `Add(10, 20) = 30`, `Multiply(7, 8) = 56`, `Loi RPC: InvalidArgument - Khong the chia cho 0.`, `Loi RPC: DeadlineExceeded - `, `Loi RPC: Cancelled - Call canceled by the client.`, và 10 dòng bảng cửu chương `7 x 1 = 7` → `7 x 10 = 70` *(2 dòng đầu trên ảnh đã cuộn lên trên khung hiển thị)*.
  * **Server:** Log `Error status code 'InvalidArgument' with detail 'Khong the chia cho 0.' raised.` và `[Server] da gui dong 1` → `[Server] da gui dong 10`.

---

### 2. Bảng phá thử `CalcGrpc` (Slide 41)

| STT | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (đã chạy) | Giải thích |
|:---:|:---|:---|:---|:---|
| **1** | Gửi HTTP/1.1 tới `http://localhost:5200/` (`curl.exe --http1.1 -i http://localhost:5200/`) | Server từ chối với mã `400` vì chỉ nhận HTTP/2 | `HTTP/1.1 400 Bad Request` — `"An HTTP/1.x request was sent to an HTTP/2 only endpoint."` | `appsettings.json` ép Kestrel chạy `"Protocols": "Http2"`, nên kết nối HTTP/1.1 bị từ chối. |
| **2** | Xóa khối `"Kestrel"` (`"Protocols": "Http2"`) trong `appsettings.json` | Kestrel mặc định không bật HTTP/2 trên `http://`, client báo lỗi giao thức | `RpcException: StatusCode="Internal"`, `HTTP/2 error code 'HTTP_1_1_REQUIRED' (0xd)` | Chạy gRPC không TLS (`http://`) bắt buộc phải khai báo `"Protocols": "Http2"`. |
| **3** | Tắt máy chủ rồi chạy `CalcGrpcClient` (cổng `5299`) | Client không kết nối được, ném `Unavailable` | `RpcException: StatusCode="Unavailable", Detail="Error connecting to subchannel."` | Máy chủ không lắng nghe trên cổng đích (`SocketException 10061`). |
| **4** | `.proto` client đổi số thứ tự: `double a = 2; double b = 1;` | Hai tham số đảo ngược nhau, kết quả sai im lặng | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` | Protobuf chỉ gửi **số thứ tự trường** trên dây (`1`, `2`), nên server nhận `a = 3, b = 10`. |
| **5** | `.proto` client đổi tên: `double so_thu_nhat = 1; double so_thu_hai = 2;` | Kết quả vẫn đúng vì giữ nguyên số thứ tự `1`, `2` | `Subtract(10, 3) = 7`, `Divide(100, 4) = 25` | Tên trường chỉ dùng để sinh mã C#, **không đi trên dây**. |
| **6** | Gọi `MultiplicationTable` với `Number = 10` | Server từ chối dữ liệu với `InvalidArgument` | `Loi RPC: InvalidArgument - So phai tu 1 den 9.` | Server kiểm tra `request.Number < 1 || request.Number > 9`. |
| **7** | Đổi `rpc Add` thành `rpc Cong` trong `calculator.proto` rồi `dotnet build` | Lỗi biên dịch do lệch chữ ký phương thức kế thừa | `error CS0115: 'CalculatorService.Add(...)': no suitable method found to override` | Lệch hợp đồng `.proto` và code C# lộ ra ngay lúc biên dịch. |

* **Minh chứng 7 ca phá thử `CalcGrpc` (giao diện Terminal VS Code):**
  ![CalcGrpc Phá thử 1](anh/bai1-phathu-1-http1-400.png)
  ![CalcGrpc Phá thử 2](anh/bai1-phathu-2-thieu-http2.png)
  ![CalcGrpc Phá thử 3](anh/bai1-phathu-3-tat-server-unavailable.png)
  ![CalcGrpc Phá thử 4](anh/bai1-phathu-4-doi-so-thu-tu.png)
  ![CalcGrpc Phá thử 5](anh/bai1-phathu-5-doi-ten-truong.png)
  ![CalcGrpc Phá thử 6](anh/bai1-phathu-6-number-10.png)
  ![CalcGrpc Phá thử 7](anh/bai1-phathu-7-doi-ten-rpc-cs0115.png)

---

## PHẦN II: BÀI 2 — `GrpcSubmissionSystem` (EDUSUBMIT gRPC + BT1 `GetSubmissionHistory`)

### 1. Minh chứng các bước thực hiện (`Bước 1` → `Bước 7`)

#### Bước 1: Tạo solution 3 project và cài bộ gói cho từng phía (Slide 52)
* **Thao tác:** Tạo solution `GrpcSubmissionSystem.slnx` với 3 project (`Grading.GrpcService` web cổng `5101`, `Submission.GrpcApi` web cổng `5000`, `Submission.GrpcClient` console); cài `Grpc.AspNetCore` cho `Grading.GrpcService`; cài bộ 3 gói client (`Google.Protobuf` `3.37.0`, `Grpc.Net.Client` `2.85.0`, `Grpc.Tools` `2.86.0`) cho cả `Submission.GrpcApi` và `Submission.GrpcClient`; tạo `.gitignore`.
* **Minh chứng:**
  ![EduSubmit Bước 1 - Cài gói Grpc.Tools và tạo .gitignore](anh/bai2-buoc1-tao-solution.jpg)

#### Bước 2: Hợp đồng `grading.proto` và khai báo `<Protobuf>` trong `.csproj` (Slide 53)
* **Thao tác:**
  * `Grading.GrpcService.csproj`: cài `Grpc.AspNetCore` (`2.85.0`) và khai báo `<Protobuf Include="Protos\grading.proto" GrpcServices="Server" />`.
  * `Submission.GrpcApi.csproj` và `Submission.GrpcClient.csproj`: cùng trỏ về `<Protobuf Include="..\Grading.GrpcService\Protos\grading.proto" GrpcServices="Client" />` để dùng chung một bản hợp đồng.
* **Minh chứng (`Grading.GrpcService.csproj`):**
  ![EduSubmit Bước 2 - Grading.GrpcService.csproj](anh/bai2-buoc2-grading-csproj.png)

#### Bước 3: Dịch vụ chấm bài `GradingService` + `Program.cs` + HTTP/2 (Slide 54)
* **Thao tác:** Trong `src/Grading.GrpcService/Services/GradingService.cs`, kế thừa `EduSubmit.Grpc.GradingService.GradingServiceBase`, ghi đè `GradeSubmission` chấm điểm theo độ dài `request.AnswerText.Trim()` (`>= 80 => 10`, `>= 40 => 8`, `>= 12 => 6`, còn lại `3`), in log `[Grading] cham bai {request.SubmissionId}: diem {score}` và trả `Grader = "Grading.GrpcService"`. Trong `Program.cs` gọi `AddGrpc()` và `MapGrpcService<GradingService>()`; `appsettings.json` ép Kestrel `"Protocols": "Http2"`.
* **Minh chứng:**
  ![EduSubmit Bước 3 - GradingService.cs](anh/bai2-buoc3-grading-service.jpg)

#### Bước 4: `Submission.GrpcApi` tạo kênh và đăng ký `GradingServiceClient` vào DI (Slide 55)
* **Thao tác:** Trong `src/Submission.GrpcApi/Program.cs`, đọc `GradingUrl` từ `appsettings.json` (`"http://localhost:5101"`), đăng ký `GrpcChannel.ForAddress(gradingUrl)` và `GradingService.GradingServiceClient` bằng `AddSingleton`, đồng thời mở `GET /` trả `"Submission.GrpcApi dang chay."`.
* **Minh chứng:**
  ![EduSubmit Bước 4 - Đăng ký GrpcChannel và Client vào DI](anh/bai2-buoc4-submission-api-di.jpg)

#### Bước 5: `POST /api/submissions` chuyển JSON → Protobuf → gRPC → JSON (Slide 56)
* **Thao tác:** `app.MapPost("/api/submissions", ...)` nhận `SubmitAssignmentRequest` (JSON), tạo `StoredSubmission` (`1001`), gửi `GradeSubmissionRequest` qua `gradingClient.GradeSubmissionAsync(..., deadline: DateTime.UtcNow.AddSeconds(3))` rồi trả `Results.Ok(SubmissionResult)`. Nếu bắt `RpcException` thì trả HTTP `503` với tiêu đề `"Dich vu cham bai khong phan hoi"`.
* **Minh chứng:**
  ![EduSubmit Bước 5 - MapPost gọi gRPC và bắt RpcException trả 503](anh/bai2-buoc5-submission-api-post.jpg)

#### Bước 6: Chạy thật 3 cửa sổ và gửi bài bằng PowerShell `Invoke-RestMethod` (Slide 57)
* **Lệnh chạy trên 3 cửa sổ:**
  * Cửa sổ 1: `dotnet run --project src/Grading.GrpcService --urls http://localhost:5101`
  * Cửa sổ 2: `dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000`
  * Cửa sổ 3: `Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'`
* **Minh chứng:**
  ![EduSubmit Bước 6 - Chạy thật 3 cửa sổ](anh/bai2-buoc6-chay-3-cua-so.jpg)
* **Kết quả:** Cửa sổ 3 nhận `submissionId = 1001`, `score = 8`, `feedback = Bai nop co cau tra loi ro...`; Cửa sổ 1 (`Grading.GrpcService`) in `[Grading] cham bai 1001: diem 8`.

#### Bước 7: `Submission.GrpcClient` gọi gRPC trực tiếp và đo JSON vs Protobuf (Slide 58)
* **Thao tác:** Trong `src/Submission.GrpcClient/Program.cs`, tạo `GrpcChannel` tới `http://localhost:5101`, gọi trực tiếp `GradeSubmissionAsync`, tính kích thước Protobuf (`CalculateSize() + 5` byte khung gRPC) so với chuỗi JSON UTF-8, và đo thời gian 100 lần gọi liên tiếp.
* **Minh chứng mã nguồn:**
  ![EduSubmit Bước 7 - Mã nguồn Submission.GrpcClient](anh/bai2-buoc7-grpc-client-code.jpg)
* **Minh chứng chạy thật (`Submission.GrpcClient`):**
  ![EduSubmit Bước 7 - Kết quả chạy Submission.GrpcClient](anh/bai2-buoc7-chay-grpc-client.png)
* **Bảng so sánh số đo JSON vs Protobuf (chạy thật trên máy):**

| Đại lượng đo | REST/JSON | gRPC/Protobuf | Tỷ lệ / Ghi chú |
|:---|---:|---:|:---|
| Kích thước yêu cầu (`GradeSubmissionRequest`) | 134 B | 79 B | **59.0%** (74 B payload + 5 B khung gRPC) |
| Kích thước phản hồi (`GradeSubmissionReply`) | 127 B | 84 B | **66.1%** (79 B payload + 5 B khung gRPC) |
| Tổng 1 lượt (Yêu cầu + Phản hồi) | 261 B | 163 B | **62.5%** (Protobuf gọn hơn ~37.5% phần nội dung) |
| 100 lần gọi gRPC tuần tự (localhost) | — | 88 ms | Tái sử dụng 1 kết nối HTTP/2 qua `GrpcChannel` |

---

### 2. Bước 8: Bảng phá thử `EduSubmit gRPC` (Slide 59 — 7 ca đã chạy thật)

> Các ca thay đổi cấu hình / `.csproj` (Ca 1, 2, 6, 7) được chạy trên bản sao tách riêng để không làm gián đoạn 2 tiến trình đang chạy ở cổng `5000` / `5101` và giữ nguyên mã nguồn gốc.

| STT | Thao tác | Dự đoán (trước khi chạy) | Kết quả thật (đã chạy) | Giải thích |
|:---:|:---|:---|:---|:---|
| **1** | Tắt dịch vụ chấm (`Grading.GrpcService`) rồi gửi lại bài `POST /api/submissions` | API biên bắt lỗi gRPC và trả `503 Service Unavailable` | `HTTP/1.1 503 Service Unavailable` — `{"title":"Dich vu cham bai khong phan hoi","status":503,"detail":"gRPC DeadlineExceeded: "}` | Dịch vụ nội bộ không phản hồi trong hạn 3s; `catch (RpcException)` trong `Submission.GrpcApi` bắt và trả `503` rõ ràng cho máy khách (nếu không đặt hoặc hết kết nối nhanh hơn deadline sẽ trả `gRPC Unavailable`). |
| **2** | Đổi `"GradingUrl"` thành cổng `5999` (sai địa chỉ nội bộ) | Không kết nối được tới dịch vụ chấm, API trả `503` | `HTTP/1.1 503 Service Unavailable` — `{"title":"Dich vu cham bai khong phan hoi","status":503,"detail":"gRPC DeadlineExceeded: "}` | Sai cổng nội bộ nên kênh gRPC không gọi được `Grading.GrpcService`, rơi vào khối `catch (RpcException)` trả `503`. |
| **3** | Gửi JSON thiếu `answerText` (`{"assignmentId":1,"studentId":"SV001"}`) | Lỗi `500` do gán `null` vào trường `string` của Protobuf (trước khi sửa); sau khi sửa kiểm tra đầu vào trả `400 Bad Request` | Trước khi sửa: `500 Internal Server Error` (`ArgumentNullException` tại `set_AnswerText`). Sau khi sửa: `HTTP/1.1 400 Bad Request` — `{"error":"Thieu studentId hoac answerText."}` | **Lỗi của code mẫu giáo trình:** Chuỗi `string` sinh từ Protobuf không nhận `null`. Đã khắc phục trong `Submission.GrpcApi/Program.cs` bằng kiểm tra `request.AnswerText is null` (trả `400 Bad Request`) kết hợp `?? string.Empty`. |
| **4** | Gửi JSON hỏng (`{bad json`) / thiếu `Content-Type` / gọi `GET /api/submissions` | Lần lượt trả mã HTTP `400` / `415` / `405` | `400 Bad Request` (`BadHttpRequestException`), `415 Unsupported Media Type`, `405 Method Not Allowed` (`Allow: POST`) | Tầng REST ngoài của ASP.NET Core tự từ chối request sai định dạng JSON, thiếu header hoặc sai phương thức HTTP. |
| **5** | Mở `http://localhost:5101/` bằng trình duyệt / HTTP/1.1 (`curl.exe --http1.1 -i http://localhost:5101/`) | Từ chối với mã `400` vì dịch vụ chỉ nói HTTP/2 | `HTTP/1.1 400 Bad Request` — `"An HTTP/1.x request was sent to an HTTP/2 only endpoint."` | Dịch vụ nội bộ `Grading.GrpcService` ép giao thức `"Protocols": "Http2"`, không phục vụ HTTP/1.1 từ trình duyệt. |
| **6** | Xóa khối `"Kestrel"` (`"Protocols": "Http2"`) của `Grading.GrpcService` | Kestrel từ chối HTTP/2 không TLS, API biên trả `503` | `HTTP/1.1 503 Service Unavailable` — `"detail":"gRPC Internal: ... HTTP/2 error code 'HTTP_1_1_REQUIRED' (0xd)."` | Chạy `http://` không TLS bắt buộc phải cấu hình `"Protocols": "Http2"` ở Kestrel phía máy chủ gRPC. |
| **7** | Đổi `<Protobuf ... GrpcServices="Server" />` trong `Submission.GrpcApi.csproj` rồi build | Lỗi biên dịch do không sinh lớp `GradingServiceClient` | `error CS0426: The type name 'GradingServiceClient' does not exist in the type 'GradingService'` (`2 Error(s)`) | `GrpcServices="Server"` chỉ sinh `GradingServiceBase`, không sinh `GradingServiceClient` nên API biên không thể gọi dịch vụ chấm. |

* **Minh chứng 7 ca phá thử `EduSubmit gRPC` (giao diện Terminal VS Code):**
  ![EduSubmit Phá thử 1](anh/bai2-phathu-1-tat-grading-503.png)
  ![EduSubmit Phá thử 2](anh/bai2-phathu-2-sai-grading-url-503.png)
  ![EduSubmit Phá thử 3](anh/bai2-phathu-3-thieu-answertext-500.png)
  ![EduSubmit Phá thử 4](anh/bai2-phathu-4-json-hong-415-405.png)
  ![EduSubmit Phá thử 5](anh/bai2-phathu-5-trinh-duyet-5101-400.png)
  ![EduSubmit Phá thử 6](anh/bai2-phathu-6-thieu-http2-503.png)
  ![EduSubmit Phá thử 7](anh/bai2-phathu-7-sai-grpcservices-build.png)

---

### 3. Phần mở rộng đã hoàn thiện: BT1 · `GetSubmissionHistory` (Slide 60–61) & `requests.http`

* **Hợp đồng đã khai báo trong `src/Grading.GrpcService/Protos/grading.proto`:**
  * Thêm thủ tục unary vào `service GradingService`:
    ```protobuf
    rpc GetSubmissionHistory (HistoryRequest)
        returns (HistoryReply);
    ```
  * Thêm 3 thông điệp đúng tên và **đúng số thứ tự trường** theo Slide 60:
    * `HistoryRequest`: `string student_id = 1;`
    * `HistoryReply`: `string student_id = 1; repeated GradeRecord records = 2;`
    * `GradeRecord`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`.
* **Cài đặt đầy đủ phía Server & Client:**
  * Tạo `Services/GradingHistoryStore.cs` (đăng ký `AddSingleton` trong `Grading.GrpcService/Program.cs`) lưu các lượt chấm theo `student_id` (an toàn đa luồng với `lock`).
  * Trong `GradingService.cs`: `GradeSubmission` tự động lưu `GradeRecord` vào kho; cài đặt `override GetSubmissionHistory` trả về danh sách `Records` theo `student_id` và ném `RpcException(StatusCode.InvalidArgument, "Thieu student_id.")` nếu `student_id` rỗng.
  * Trong `Submission.GrpcApi/Program.cs`: tăng dần `SubmissionId` (`1001, 1002, 1003, ...`) và sửa lỗi thiếu `answerText` (trả `400 Bad Request` kèm `?? string.Empty`).
  * Trong `Submission.GrpcClient/Program.cs`: gọi kiểm tra `GetSubmissionHistoryAsync` cho `SV001` và ca `student_id` rỗng (`InvalidArgument`).
* **Minh chứng hợp đồng (`grading.proto`):**
  ![BT1 - Hợp đồng GetSubmissionHistory trong grading.proto](anh/bai2-bt1-grading-proto.jpg)
* **Minh chứng chạy thật BT1 (`GetSubmissionHistory` & xử lý `student_id` rỗng):**
  ![BT1 - Kết quả chạy thật GetSubmissionHistory](anh/bai2-bt1-chay-get-history.png)
* **Kiểm thử REST qua `GrpcSubmissionSystem/requests.http` (9 ca cổng `5000`, kèm sửa lỗi `answerText` → `400`):**
  * Bao gồm: `GET /` (`200`), nộp bài `40..79` ký tự (`200`, `score = 8`), câu trả lời ngắn `"ok"` (`200`, `score = 3`), câu trả lời dài ≥ 80 ký tự (`200`, `score = 10`), thiếu `answerText` (`400`), JSON hỏng (`400`), thiếu `Content-Type` (`415`), `GET /api/submissions` (`405`), và ghi chú ca tắt dịch vụ chấm (`503`).
  ![Kiểm thử requests.http và ca sửa lỗi thiếu answerText](anh/bai2-requests-fix-answertext.png)

---

## PHẦN III: GIẢI THÍCH THIẾT KẾ & KỸ THUẬT gRPC (SLIDE 18, 20–21, 28, 34, 49–50, 63)

### 1. Trả lời 5 câu hỏi thiết kế gRPC (Slide 28 & Slide 50)

| Câu hỏi | `CalcGrpc` (Bài 1) | `GrpcSubmissionSystem` — EduSubmit (Bài 2) |
|:---|:---|:---|
| **① Ranh giới** | `CalcGrpcClient` (console) gọi trực tiếp `CalcGrpcService` (nội bộ, cổng `5200`). Phép tính cần kết quả ngay nên dùng RPC đồng bộ (`await ...Async`); bảng cửu chương dùng server streaming. | Máy khách ngoài chỉ gọi REST tới `Submission.GrpcApi` (cổng `5000`); bên trong `Submission.GrpcApi` gọi gRPC tới `Grading.GrpcService` (cổng `5101`) và chờ điểm trả về cho SV → RPC đồng bộ. |
| **② Thủ tục** | `Add`, `Subtract`, `Multiply`, `Divide` (unary); `MultiplicationTable` (server streaming). | `GradeSubmission` (unary) và BT1 `GetSubmissionHistory` (unary). |
| **③ Thông điệp** | `CalcRequest` (`a = 1`, `b = 2`), `CalcReply` (`result = 1`), `TableRequest` (`number = 1`, `delay_ms = 2`), `TableRow` (`step = 1`, `line = 2`). | `GradeSubmissionRequest` (`submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`); `GradeSubmissionReply` (`submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`); BT1 `HistoryRequest`, `HistoryReply`, `GradeRecord` (`1..6`). |
| **④ Lỗi và thời gian** | `InvalidArgument` khi chia `0` hoặc `Number` ngoài `1..9`; kiểm soát thời gian bằng `deadline` (`DeadlineExceeded`) và hủy bằng `CancellationToken` (`Cancelled`). | Đặt `deadline` **3 giây** cho lời gọi từ `Submission.GrpcApi` sang `Grading.GrpcService`; khi dịch vụ chấm tắt hoặc quá hạn (`RpcException`), API biên trả **503 Service Unavailable**, không để văng **500**. Nếu thiếu `answerText`/`studentId`, API trả `400 Bad Request`; `GetSubmissionHistory` thiếu `student_id` trả `InvalidArgument`. |
| **⑤ Kết nối** | `GrpcChannel.ForAddress("http://localhost:5200")`; `.proto` đặt tại `CalcGrpcService/Protos/calculator.proto`, Client trỏ chung qua `..\CalcGrpcService\Protos\calculator.proto`. | `GrpcChannel` tới `http://localhost:5101` (đọc từ `"GradingUrl"` trong `appsettings.json`), đăng ký `AddSingleton` trong DI; `.proto` đặt tại `Grading.GrpcService/Protos/grading.proto`, cả `Submission.GrpcApi` và `Submission.GrpcClient` dùng chung ở chế độ Client. |

### 2. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?
* Toàn hệ thống chỉ giữ **một tệp `.proto` duy nhất** cho mỗi dịch vụ để đảm bảo hai đầu luôn đồng nhất về tên thủ tục, kiểu dữ liệu và số thứ tự trường.
* Khi `dotnet build`, `Grpc.Tools` sinh mã C# vào thư mục `obj/` (không chỉnh sửa tay, không commit):
  * **`GrpcServices="Server"`** (ở `CalcGrpcService` và `Grading.GrpcService`): sinh lớp message + lớp cơ sở trừu tượng (`...Base`) để lớp dịch vụ **kế thừa và `override`**.
  * **`GrpcServices="Client"`** (ở `CalcGrpcClient`, `Submission.GrpcApi`, `Submission.GrpcClient`): sinh lớp message + lớp đại diện (`...Client`) để khởi tạo qua `GrpcChannel` và gọi thủ tục từ xa, không thấy lớp `...Base` của phía server.

### 3. Phân biệt API hướng máy khách (bên ngoài) và API nội bộ (bên trong)
* **API hướng máy khách (cửa trước — REST/JSON, GraphQL, SignalR):** Phục vụ trình duyệt, điện thoại, REST Client qua HTTP/1.1 hoặc HTTP/2; dùng JSON văn bản dễ đọc, dễ gỡ lỗi và ưu tiên tương thích ngược. Trong `GrpcSubmissionSystem`, đó là điểm cuối `POST /api/submissions` ở cổng `5000`.
* **API nội bộ (cửa sau — gRPC/Protobuf):** Dùng cho giao tiếp dịch vụ gọi dịch vụ đứng sau tường lửa (`Submission.GrpcApi` → `Grading.GrpcService` cổng `5101`); dùng **HTTP/2** (ghép nhiều luồng song song trên một kết nối TCP, nén header HPACK) và **Protobuf nhị phân** nên payload nhỏ gọn, kiểm tra kiểu lúc biên dịch và hỗ trợ streaming.
* **Nguyên tắc:** gRPC không thay thế REST ở cửa trước mà kết hợp **REST ở biên ngoài + gRPC bên trong**.

---

## PHẦN IV: DANH SÁCH KIỂM TRA NỘP BÀI 5 (SLIDE 63)

* [x] **1. Chạy được**: `CalcGrpc.slnx` và `GrpcSubmissionSystem.slnx` đều `dotnet build` đạt `0 Warning(s), 0 Error(s)`; `CalcGrpc` đủ 4 phép + streaming; `POST :5000` trả điểm do gRPC chấm; gọi gRPC `:5101` trực tiếp được; hoàn thiện **BT1 `GetSubmissionHistory`** và sửa lỗi thiếu `answerText` → `400`.
* [x] **2. `requests.http`**: Đầy đủ 9 ca REST ở cổng `5000` trong `GrpcSubmissionSystem/requests.http` (`GET /`, nộp bài đúng, câu trả lời ngắn, câu trả lời dài, thiếu `answerText`, JSON hỏng, thiếu `Content-Type`, `GET /api/submissions`, ghi chú tắt dịch vụ `503`).
* [x] **3. Giải thích (`README.md`)**: Đầy đủ 3 câu hỏi đầu giờ, 5 câu hỏi thiết kế gRPC, `GrpcServices="Server"`/`"Client"`, bảng đo JSON vs Protobuf và phân biệt API ngoài/trong.
* [x] **4. Phá thử (`README.md`)**: Đầy đủ 7 ca phá thử `CalcGrpc` + 7 ca phá thử `EduSubmit gRPC` kèm ảnh giao diện VS Code xanh.
* [ ] **5. Git & PR**: Copy thư mục `Bai5` vào `D:\Code_demo\PTUDPT-K23C\Phạm Vũ Quang Hưng - dtc245200483\Bai5` (không kèm `bin/`, `obj/`), tạo nhánh `bai5`, commit ≥ 8 commit theo bước và mở PR `"Bai5 - dtc245200483 - Phạm Vũ Quang Hưng"`.

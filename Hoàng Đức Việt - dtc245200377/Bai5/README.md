# BÀI THỰC HÀNH 5: GIAO TIẾP GIỮA CÁC DỊCH VỤ VỚI gRPC TRONG .NET 10

Báo cáo thực hành xây dựng và kiểm chứng giao tiếp dịch vụ nội bộ bằng **gRPC (HTTP/2 + Protocol Buffers + hợp đồng `.proto`)** kết hợp biên ngoài **REST/JSON** trên nền tảng **.NET 10 SDK (`10.0.403`)**.

---

## Cấu trúc thư mục & Cách chạy nhanh

```text
Bai5/
├── .gitignore
├── README.md
├── requests.http                                   # >= 6 ca kiểm thử REST ở cổng 5000
├── Protos/
│   └── notification.proto                          # BT4: Hợp đồng NotificationService + enum
├── screenshots/                                    # Ảnh màn hình minh chứng từng bước/bài
│   ├── 01-calc-build-proto.png
│   ├── 02-calc-run-two-terminals.png
│   ├── 03-calc-pha-thu.png
│   ├── 04-edusubmit-build-proto.png
│   ├── 05-edusubmit-three-windows.png
│   ├── 06-edusubmit-json-vs-protobuf.png
│   ├── 07-edusubmit-bt2-stream.png
│   ├── 08-edusubmit-bt3-bench.png
│   ├── 09-edusubmit-pha-thu-503.png
│   └── 10-bt4-notification-proto.png
├── bai_so_1/
│   └── CalcGrpc/                                   # Phần 1: CalcGrpc (cổng 5200)
│       ├── CalcGrpc.slnx
│       └── src/
│           ├── CalcGrpcService/
│           │   ├── Protos/calculator.proto
│           │   ├── Services/CalculatorService.cs
│           │   ├── Program.cs
│           │   └── appsettings.json
│           └── CalcGrpcClient/Program.cs
└── GrpcSubmissionSystem/                           # Phần 2 & BT1–BT3: EduSubmit gRPC
    ├── GrpcSubmissionSystem.slnx
    └── src/
        ├── Grading.GrpcService/                    # gRPC cổng 5101 (HTTP/2) + REST BT3 cổng 5102 (HTTP/1.1)
        │   ├── Protos/grading.proto
        │   ├── Services/
        │   │   ├── GradingLogic.cs
        │   │   ├── GradingService.cs
        │   │   └── SubmissionStore.cs
        │   ├── Program.cs
        │   └── appsettings.json
        ├── Submission.GrpcApi/                     # REST biên ngoài cổng 5000 -> gọi gRPC 5101
        │   ├── Program.cs
        │   └── appsettings.json
        └── Submission.GrpcClient/                  # Đo JSON/Protobuf, BT1, BT2, BT3
            └── Program.cs
```

### Lệnh build và chạy thực tế

```powershell
# Phần 1: CalcGrpc (cổng 5200)
dotnet build bai_so_1/CalcGrpc/CalcGrpc.slnx
dotnet run --project bai_so_1/CalcGrpc/src/CalcGrpcService --urls http://localhost:5200
dotnet run --project bai_so_1/CalcGrpc/src/CalcGrpcClient -- http://localhost:5200

# Phần 2 & BT1–BT3: GrpcSubmissionSystem (cổng 5101, 5102 và 5000)
dotnet build GrpcSubmissionSystem/GrpcSubmissionSystem.slnx
dotnet run --project GrpcSubmissionSystem/src/Grading.GrpcService --urls http://localhost:5101
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcApi --urls http://localhost:5000
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- --mode all
```

---

## Mục 1: Trả lời 3 câu hỏi mở đầu & 5 câu hỏi thiết kế gRPC

### 1.1. Ba câu hỏi đặt vấn đề đầu giờ (Slide 3 & 65)

1. **Hàm chấm bài `Grade(bai)` chuyển sang máy khác — có thể giữ chỗ gọi một dòng như cũ không?**
   - **Có.** Nhờ mô hình RPC và lớp client stub (`GradingServiceClient`) được sinh tự động từ tệp `.proto`, mã gọi ở `Submission.GrpcApi` chỉ cần viết `await gradingClient.GradeSubmissionAsync(req)` trông tương tự lời gọi hàm cục bộ. Phần đóng gói (marshalling), gửi qua HTTP/2 và mở gói (unmarshalling) do stub đảm nhiệm. Tuy nhiên, khác với hàm cục bộ, lời gọi qua mạng luôn phải đi kèm **deadline** (3 giây), **CancellationToken** và khối `try/catch (RpcException)` để xử lý khi dịch vụ bên kia tắt hoặc quá hạn.
2. **Vì sao trình duyệt của sinh viên KHÔNG gọi thẳng dịch vụ chấm bài (`Grading.GrpcService`), mà phải đi qua `Submission.GrpcApi`?**
   - Thứ nhất, `Grading.GrpcService` chỉ giao tiếp bằng **HTTP/2 + Protocol Buffers** không TLS ở cổng nội bộ `5101` — trình duyệt web thông thường gửi HTTP/1.1 sẽ nhận ngay `400 Bad Request` (`An HTTP/1.x request was sent to an HTTP/2 only endpoint`).
   - Thứ hai, `Grading.GrpcService` là **API nội bộ sau tường lửa**; không nên phơi trực tiếp ra Internet. `Submission.GrpcApi` đứng ở biên ngoài (cổng `5000`) làm cổng chuyển đổi từ REST/JSON sang gRPC/Protobuf, đồng thời chịu trách nhiệm kiểm tra dữ liệu đầu vào và chuyển lỗi nội bộ thành mã HTTP phù hợp (`400`, `503`).
3. **Cùng một bài nộp, JSON (REST) và Protobuf (gRPC) bên nào nhỏ hơn và nhỏ hơn bao nhiêu?**
   - **Protobuf nhỏ hơn rõ rệt** vì chỉ truyền **số thứ tự trường (`field number`) + giá trị nhị phân**, không lặp lại tên trường dạng văn bản như JSON. Với cùng bài nộp 60 ký tự trong bài thực hành, phần thân yêu cầu của **Protobuf là 79 byte** (74 byte payload + 5 byte khung gRPC) so với **134 byte của JSON** (nhỏ hơn ~41%, bằng **59.0%** kích thước JSON). Khi đo 100 lần gọi qua socket TCP (tính cả HTTP header), tổng lưu lượng gRPC bằng **78.9%–79.0%** so với REST.

### 1.2. Năm câu hỏi thiết kế gRPC cho hệ thống EduSubmit (Slide 28 & 50)

1. **Ranh giới (Boundary):**
   - Máy khách bên ngoài (trình duyệt, REST Client, PowerShell) chỉ giao tiếp với `Submission.GrpcApi` (cổng `5000`) qua **REST/JSON**. Giao tiếp **nội bộ** diễn ra giữa `Submission.GrpcApi` (vai trò gọi) và `Grading.GrpcService` (cổng `5101`, vai trò chấm). Vì API nộp bài cần trả ngay điểm số và nhận xét cho sinh viên trong phản hồi `POST /api/submissions`, lời gọi nội bộ dùng **RPC đồng bộ về logic** (`await GradeSubmissionAsync` — nhả luồng trong lúc chờ mạng).
2. **Thủ tục (Procedures):**
   - Hợp đồng `GradingService` định nghĩa 3 thủ tục dạng động từ rõ nghĩa:
     - `GradeSubmission` (Unary: 1 yêu cầu chấm -> 1 kết quả điểm).
     - `GetSubmissionHistory` (BT1 — Unary: 1 `student_id` -> danh sách `repeated GradeRecord`).
     - `WatchSubmissions` (BT2 — Server streaming: 1 lần đăng ký theo `student_id` -> luồng `stream GradeRecord` mỗi khi có bài mới chấm xong).
3. **Thông điệp (Messages & Field Numbers):**
   - `GradeSubmissionRequest`: `submission_id = 1` (`int32`), `assignment_id = 2` (`int32`), `student_id = 3` (`string`), `answer_text = 4` (`string`).
   - `GradeSubmissionReply`: `submission_id = 1` (`int32`), `score = 2` (`int32`), `feedback = 3` (`string`), `grader = 4` (`string`).
   - `HistoryRequest` (`student_id = 1`), `HistoryReply` (`student_id = 1`, `records = 2`), `GradeRecord` (`submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`), `WatchRequest` (`student_id = 1`).
   - Số thứ tự trường được giữ cố định sau khi phát hành vì đây là định danh nhị phân đi trên đường truyền.
4. **Lỗi và thời gian (Errors, Deadline & Cancellation):**
   - Dữ liệu thiếu hoặc sai định dạng (ví dụ thiếu `student_id` ở `GetSubmissionHistory`, chia cho `0`, căn bậc hai số âm) -> ném `RpcException` với `StatusCode.InvalidArgument`.
   - Mọi lời gọi từ `Submission.GrpcApi` sang `Grading.GrpcService` đều đặt **deadline 3 giây** (`DateTime.UtcNow.AddSeconds(3)`) và truyền kèm `httpContext.RequestAborted` (`CancellationToken`) để tự động hủy cuộc gọi nội bộ nếu người dùng ngắt kết nối.
   - Khi dịch vụ chấm tắt, sai cổng hoặc quá hạn (`RpcException`), `Submission.GrpcApi` bắt lỗi và trả về **HTTP `503 Service Unavailable`** thay vì để văng `500`.
5. **Kết nối (Connection & Ownership):**
   - Tệp hợp đồng chuẩn duy nhất đặt tại `Grading.GrpcService/Protos/grading.proto`. `Grading.GrpcService` sinh mã phía `Server`; `Submission.GrpcApi` và `Submission.GrpcClient` trỏ đường dẫn tương đối `..\Grading.GrpcService\Protos\grading.proto` để sinh mã phía `Client`.
   - `Submission.GrpcApi` đọc cấu hình `"GradingUrl"` từ `appsettings.json` (mặc định `"http://localhost:5101"`), đăng ký `GrpcChannel` và `GradingService.GradingServiceClient` dạng `Singleton` trong DI để tái sử dụng kết nối HTTP/2.

---

## Mục 2: Giải thích kỹ thuật (Tiêu chí 3)

### 2.1. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?

Khi biên dịch (`dotnet build`), gói `Grpc.Tools` (trình biên dịch `protoc` + plugin C#) đọc tệp `.proto` và sinh mã tự động vào thư mục `obj/Debug/net10.0/`:
- Với **`GrpcServices="Server"`** (dùng ở `CalcGrpcService` và `Grading.GrpcService`): công cụ sinh các lớp message + lớp trừu tượng **`Calculator.CalculatorBase` / `GradingService.GradingServiceBase`** để dịch vụ kế thừa (`override`) phần xử lý nghiệp vụ. Không sinh lớp Client nên server không vô tình gọi ngược như client.
- Với **`GrpcServices="Client"`** (dùng ở `CalcGrpcClient`, `Submission.GrpcApi` và `Submission.GrpcClient`): công cụ sinh các lớp message + lớp **`Calculator.CalculatorClient` / `GradingService.GradingServiceClient`** đóng vai trò **client stub** để gọi hàm bất đồng bộ qua `GrpcChannel`. Đặc biệt, `Submission.GrpcApi` tuy là project Web API nhưng đóng vai trò **máy khách gRPC** đối với `Grading.GrpcService`, nên bắt buộc khai báo `GrpcServices="Client"`.
- Mã sinh nằm trong `obj/`, được tái tạo mỗi lần build và đã được `.gitignore` loại trừ khỏi Git — không sửa tay các tệp này.

### 2.2. Vì sao đăng ký `GrpcChannel` dạng `AddSingleton`?

Một `GrpcChannel` quản lý kết nối TCP dài hạn với **HTTP/2 multiplexing** (nhiều luồng gọi song song cùng chạy trên một kết nối TCP, kèm bảng nén header động **HPACK**). Nếu tạo mới `GrpcChannel` theo mỗi HTTP request (`AddTransient`/`AddScoped`), mỗi lần gọi sẽ phải bắt tay TCP lại, mất lợi thế đa luồng của HTTP/2 và dễ gây cạn kiệt socket (`SocketException`). Do đó, đăng ký `AddSingleton(GrpcChannel)` và `AddSingleton(GradingServiceClient)` dùng chung cho toàn ứng dụng là chuẩn mực.

### 2.3. Phân biệt API hướng máy khách (bên ngoài) và API nội bộ (bên trong)

| Tiêu chí | API hướng máy khách (`Submission.GrpcApi` - cổng `5000`) | API nội bộ (`Grading.GrpcService` - cổng `5101`) |
| :--- | :--- | :--- |
| **Đối tượng gọi** | Trình duyệt, ứng dụng di động, PowerShell, `requests.http` | Các dịch vụ backend nội bộ (`Submission.GrpcApi`, worker) |
| **Công nghệ / Giao thức** | REST / GraphQL trên **HTTP/1.1** hoặc HTTP/2 | **gRPC** bắt buộc trên **HTTP/2** (`Protocols = Http2` khi không TLS) |
| **Định dạng dữ liệu** | **JSON** (văn bản UTF-8, con người đọc/gỡ lỗi dễ) | **Protocol Buffers** (nhị phân gọn, cần `.proto` để giải mã) |
| **Hợp đồng & Kiểm kiểu** | OpenAPI/DTO; kiểm kiểu chủ yếu khi chạy (runtime) | Tệp `.proto` dùng chung; kiểm kiểu chặt ngay lúc biên dịch |
| **Mục tiêu ưu tiên** | Dễ tích hợp, dễ thử bằng `curl`/REST Client, tương thích ngược | Hiệu năng cao, ít tốn byte, streaming sẵn có, deadline rõ ràng |
| **Xử lý khi gọi sai** | HTTP `400`, `405`, `415`, `503` | Mở bằng HTTP/1.1 trả `400 HTTP/2 only`; gọi sai tham số trả `InvalidArgument` |

---

## Mục 3: Phần 1 — Thực hành `CalcGrpc` (`bai_so_1/CalcGrpc/`, cổng `5200`)

### 3.1. Kết quả build, chạy 2 tiến trình và Luyện tập A, B, C

1. **Hoàn thiện hợp đồng & dịch vụ (`Bước 1–8`):**
   - Hoàn thiện `CalculatorService.cs`: `Add`, `Subtract`, `Multiply`, `Divide` (kiểm tra `b == 0` -> `StatusCode.InvalidArgument`), `MultiplicationTable` (kiểm tra `1 <= Number <= 9` và `DelayMs >= 0`, truyền `context.CancellationToken` khi ghi stream và `Task.Delay`, ghi log `[Server] da gui dong ...` và `[Server] Service method MultiplicationTable canceled.`).
   - Cấu hình `Program.cs` (`AddGrpc()`, `MapGrpcService<CalculatorService>()`) và `appsettings.json` (`"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }`) lắng nghe tại `http://localhost:5200`.
   - Hoàn thiện `CalcGrpcClient`: gọi 4 phép tính Unary, bắt lỗi `InvalidArgument` (`Divide(10, 0)`), `DeadlineExceeded` (deadline quá khứ `-1ms`), `Cancelled` (`cts.Cancel()`), nhận 10 dòng `MultiplicationTable(7)`, cắt giữa chừng ở dòng 4 với `MultiplicationTable(9, DelayMs = 200)` khi đặt deadline `700ms`, và kiểm tra `Number = 10` -> `InvalidArgument`.

![CalcGrpc build và sinh mã từ proto](screenshots/01-calc-build-proto.png)

2. **Luyện tập A (`Sqrt`) & B (`Countdown`) — Đã cài đặt trong `calculator.proto`, `CalculatorService.cs` và chạy kiểm chứng trong `CalcGrpcClient`:**
   - **Bài A (`Sqrt`):** `Sqrt(16) = 4`; `Sqrt(-4)` ném `RpcException(StatusCode.InvalidArgument, "So am khong co can bac hai.")`.
   - **Bài B (`Countdown(5)` với deadline `2.5s`):** Máy chủ phát phần tử mỗi 1 giây từ `5` về `0`: nhận được **3 phần tử (`5`, `4`, `3`)** ở các mốc `0s`, `1s`, `2s`, sau đó đến mốc `2.5s` (trước khi phát `2` ở mốc `3s`) thì gRPC kích hoạt `DeadlineExceeded` và hủy `context.CancellationToken` phía máy chủ (`[Server] Service method Countdown canceled.`).

![CalcGrpc chạy hai tiến trình song song](screenshots/02-calc-run-two-terminals.png)

3. **Luyện tập C — Dự đoán & kiểm chứng mã trạng thái gRPC (Slide 45–46):**

| Tình huống | Mã trạng thái gRPC | Giải thích & Kiểm chứng |
| :--- | :--- | :--- |
| **(1) Gọi `Sqrt` nhưng server chưa `override`** | `Unimplemented` | Lớp cơ sở `CalculatorBase` mặc định ném `StatusCode.Unimplemented` cho mọi RPC chưa ghi đè. |
| **(2) Đặt `cancellationToken` hủy sau `100 ms` cho `Countdown(5)`** | `Cancelled` *(nhận 1 phần tử)* | Phần tử đầu (`5`) gửi ngay tại `0 ms`; đến `100 ms` trong lúc `Task.Delay(1000)` thì token hủy -> nhận `5` rồi kết thúc với `Cancelled` (đã chạy thực tế bằng cờ `--extra`). |
| **(3) Máy chủ ném `Exception` thường (không phải `RpcException`)** | `Unknown` | gRPC mặc định che chi tiết ngoại lệ nội bộ để bảo mật, máy khách chỉ nhận `Unknown` với thông điệp chung chung (`Exception was thrown by handler.`). |
| **(4) Máy chủ đang tắt** | `Unavailable` | Kết nối TCP tới `localhost:5200` bị từ chối (`Error connecting to subchannel.`). |

### 3.2. Bảng Phá thử `CalcGrpc` (Slide 41)

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật quan sát được | Giải thích |
| :--- | :--- | :--- | :--- |
| **1. Gửi HTTP/1.1 tới `http://localhost:5200/`** (`curl.exe --http1.1 -i`) | Máy chủ từ chối vì cổng `5200` cấu hình chỉ nhận HTTP/2. | `HTTP/1.1 400 Bad Request`: `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | Kestrel ép `Protocols: Http2` nên chặn mọi kết nối HTTP/1.x ngay tầng giao vận. |
| **2. Xóa khối `"Kestrel"` trong `appsettings.json`** | Khi không TLS (`http://`), gRPC client yêu cầu HTTP/2 còn Kestrel hạ về HTTP/1.1 nên lỗi giao thức. | `Loi RPC: Internal - Error starting gRPC call. HttpRequestException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP_1_1_REQUIRED' (0xd).` | Chạy `http://` không có TLS bắt buộc phải khai báo `"Protocols": "Http2"` cho Kestrel. |
| **3. Tắt máy chủ rồi chạy `CalcGrpcClient`** | Client không mở được kênh TCP và văng `Unavailable`. | `Loi RPC: Unavailable - Error connecting to subchannel.` | Máy chủ chưa chạy tại cổng `5200` nên subchannel bị từ chối kết nối. |
| **4. `.proto` máy khách đổi số thứ tự (`a = 2; b = 1`)** *(kiểm chứng bằng `ProtoProbe`)* | Không báo lỗi biên dịch hay runtime, nhưng kết quả bị đảo ngược do trên dây chỉ có số thứ tự. | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0,04` (thay vì `7` và `25`). | Trường số `1` của client mang giá trị `3`/`4` lại được server đọc thành `a`, gây sai lệch im lặng. |
| **5. `.proto` máy khách đổi tên (`so_thu_nhat = 1; so_thu_hai = 2`)** | Kết quả vẫn đúng hoàn toàn vì tên trường không gửi qua mạng. | `Subtract(10, 3) = 7`, `Divide(100, 4) = 25` (đúng). | Protobuf chỉ mã hóa số thứ tự `1`, `2` trên dây; tên chỉ dùng để sinh tên thuộc tính C#. |
| **6. Gọi `MultiplicationTable` với `Number = 10`** | Server kiểm tra phạm vi 1..9 và từ chối bằng `InvalidArgument`. | `Loi RPC: InvalidArgument - So phai tu 1 den 9.` | Validation nghiệp vụ ở server ném `RpcException(StatusCode.InvalidArgument, ...)`. |
| **7. Đổi `rpc Add` thành `Cong` trong `.proto` ở server (không sửa C#)** | Build thất bại ngay vì `CalculatorService` vẫn `override Add`. | `error CS0115: 'CalculatorService.Add(CalcRequest, ServerCallContext)': no suitable method found to override` | Lệch hợp đồng `.proto` bị phát hiện ngay lúc biên dịch nhờ mã sinh từ `Grpc.Tools`. |

![Minh chứng Phá thử CalcGrpc](screenshots/03-calc-pha-thu.png)

---

## Mục 4: Phần 2 — Thực hành `EduSubmit gRPC` (`GrpcSubmissionSystem/`)

### 4.1. Kiến trúc 3 project và kiểm chứng đa tiến trình

- `Grading.GrpcService` (cổng gRPC `5101` HTTP/2; cổng HTTP/1.1 `5102` phục vụ thêm REST BT3 `/api/grading`): kế thừa `GradingServiceBase`, chấm điểm theo độ dài `AnswerText.Trim()` ($\ge 80 \rightarrow 10$, $\ge 40 \rightarrow 8$, $\ge 12 \rightarrow 6$, còn lại $\rightarrow 3$).
- `Submission.GrpcApi` (cổng `5000`): đứng ở biên ngoài nhận `POST /api/submissions` (JSON), ánh xạ sang `GradeSubmissionRequest`, gọi `GradeSubmissionAsync` với **deadline 3 giây** và `HttpContext.RequestAborted`, bắt `RpcException` trả HTTP `503`. `submissionId` tự tăng từ `1001` để phục vụ tra cứu lịch sử BT1.
- **Sửa lỗi thiếu `answerText` trong code giáo trình (Slide 59):** Trong code mẫu ban đầu, nếu JSON gửi lên thiếu khóa `answerText` (nên `request.AnswerText` bị `null`), khi gán vào `GradeSubmissionRequest.AnswerText` của Protobuf sẽ ném `500 ArgumentNullException` (vì kiểu `string` trong Protobuf không nhận `null`). Đã khắc phục bằng kiểm tra `if (request.AnswerText is null)` trả về **`400 Bad Request`** (`{"title":"Du lieu khong hop le","status":400,"detail":"Thieu truong answerText."}`), đồng thời dùng `?? string.Empty` ở lớp gán Protobuf để bảo đảm không bao giờ phát sinh `500`.

![Build 3 project EduSubmit và sinh mã](screenshots/04-edusubmit-build-proto.png)

![Chạy 3 cửa sổ song song EduSubmit gRPC](screenshots/05-edusubmit-three-windows.png)

### 4.2. Bảng số đo JSON (REST) so với Protobuf (gRPC) và giải thích

Đo thực tế bằng `Submission.GrpcClient` cho cùng một bài nộp mẫu (`submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`, `answerText = "gRPC dung hop dong .proto de tao client stub va server stub."` — 60 ký tự):

| Hạng mục đo | REST / JSON | gRPC / Protobuf | Tỷ lệ (gRPC / REST) | Ghi chú thực nghiệm |
| :--- | :---: | :---: | :---: | :--- |
| **Nội dung 1 yêu cầu** (`GradeSubmissionRequest`) | **134 B** | **79 B** *(74 B + 5 B khung)* | **59.0%** | Protobuf bỏ tên trường; chuỗi 60 ký tự chiếm phần lớn payload |
| **Nội dung 1 phản hồi** (`GradeSubmissionReply`) | **127 B** | **84 B** *(79 B + 5 B khung)* | **66.1%** | Bỏ các khóa `"submissionId"`, `"score"`, `"feedback"`, `"grader"` |
| **Tổng nội dung 1 lượt gọi** | **261 B** | **163 B** | **62.5%** | Tiết kiệm **98 byte (-37.5%)** chỉ riêng phần thân gói tin |
| **100 lần gọi — byte TCP thật (BT3, Lần 1)** | **55,800 B** *(27,200 gửi / 28,600 nhận)* | **44,041 B** *(32,390 gửi / 11,651 nhận)* | **78.9%** | Đếm trên `NetworkStream` qua `SocketsHttpHandler.ConnectCallback` |
| **100 lần gọi — byte TCP thật (BT3, Lần 2–3)** | **55,800 B** *(27,200 gửi / 28,600 nhận)* | **44,058 B** *(32,390 gửi / 11,668 nhận)* | **79.0%** | Kết quả byte lặp lại gần như tuyệt đối giữa các lần đo |
| **100 lần gọi — thời gian (cùng máy localhost)** | **20.6 – 29.6 ms** | **23.4 – 28.9 ms** | ~tương đương / nhỉnh nhẹ | Với gói nhỏ qua loopback, CPU đóng khung HTTP/2 + HPACK khiến gRPC không nhanh hơn REST |

- **Giải thích kết quả:**
  - Về **kích thước**: ở mức 1 gói tin, Protobuf nhỏ hơn nhiều (59.0%) vì không truyền tên thuộc tính và dùng mã hóa varint cho số nguyên (`08 E9 07` cho `submission_id = 1001`). Khi đo cả tầng truyền tải TCP cho 100 lần gọi (bao gồm HTTP headers, HTTP/2 frames, HPACK và frame ACK), khoảng cách thu hẹp lại còn **78.9%–79.0%** (gRPC vẫn tiết kiệm hơn ~21% tổng lưu lượng mạng).
  - Về **tốc độ**: trên cùng một máy (`localhost` loopback không có độ trễ mạng thật) với payload rất nhỏ (~134 B) gọi tuần tự từng lần một, chi phí xử lý khung nhị phân HTTP/2 và HPACK của gRPC tương đương hoặc chậm hơn vài mili giây so với HTTP/1.1 + JSON. Lợi thế tốc độ của gRPC chỉ thể hiện rõ khi truyền qua mạng thật có độ trễ, tải thông điệp lớn, gọi **song song (multiplexing)** trên một kết nối, hoặc truyền luồng **streaming**.

![Đo kích thước JSON vs Protobuf và BT1](screenshots/06-edusubmit-json-vs-protobuf.png)

### 4.3. Bảng Phá thử `EduSubmit gRPC` (Bước 8 — Slide 59)

| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật quan sát được | Giải thích |
| :--- | :--- | :--- | :--- |
| **1. Tắt `Grading.GrpcService` (`:5101`) rồi gửi `POST /api/submissions`** | `Submission.GrpcApi` bắt `RpcException` và trả về HTTP `503`. | `HTTP 503 Service Unavailable`: `{"title":"Dich vu cham bai khong phan hoi","status":503,"detail":"gRPC DeadlineExceeded: "}` *(hoặc `Unavailable` nếu hết nối trực tiếp ngay)* | API biên bắt mọi `RpcException` và trả `503` rõ ràng thay vì sập `500`. *(Trên Windows `localhost`, `SocketsHttpHandler` thử nối IPv6 `::1` và IPv4 `127.0.0.1` + retry chạm deadline 3s nên báo `DeadlineExceeded` trong detail, vẫn trả đúng `503`).* |
| **2. Đổi `GradingUrl` trong `appsettings.json` thành cổng `5999`** | Địa chỉ dịch vụ nội bộ sai -> gọi gRPC thất bại, API biên trả `503`. | `HTTP 503 Service Unavailable`: `{"title":"Dich vu cham bai khong phan hoi","status":503,"detail":"gRPC DeadlineExceeded: "}` | Sai cổng nội bộ không có máy chủ lắng nghe -> API biên báo `503`. |
| **3. Gửi JSON thiếu `answerText`** *(đã sửa lỗi gốc giáo trình)* | Code gốc văng `500 ArgumentNullException`; bản đã sửa trả `400 Bad Request`. | `HTTP 400 Bad Request`: `{"title":"Du lieu khong hop le","status":400,"detail":"Thieu truong answerText."}` | Kiểm tra `request.AnswerText is null` tại biên REST giúp chặn trước khi gán vào thuộc tính `string` không nhận `null` của Protobuf. |
| **4. Gửi JSON hỏng cú pháp / thiếu `Content-Type` / gọi `GET /api/submissions`** | Tầng Minimal API từ chối với mã `400` / `415` / `405`. | JSON hỏng -> `400 Bad Request`; thiếu `Content-Type` -> `415 Unsupported Media Type`; `GET /api/submissions` -> `405 Method Not Allowed`. | Hành vi REST ở biên ngoài hoạt động chuẩn xác như Bài 2. |
| **5. Gửi HTTP/1.1 tới `http://localhost:5101/`** | `5101` chỉ nhận HTTP/2 -> trả `400 HTTP/2 only`. | `HTTP 400 Bad Request`: `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | Dịch vụ nội bộ chỉ nói HTTP/2, không phục vụ trình duyệt hay HTTP/1.1. |
| **6. Xóa khối `"Kestrel"` của `Grading.GrpcService`** | Thiếu cấu hình `Http2` không TLS -> API biên bắt `RpcException(Internal)` và trả `503`. | `HTTP 503 Service Unavailable`: `"detail":"gRPC Internal: Error starting gRPC call... HTTP/2 error code 'HTTP_1_1_REQUIRED' (0xd)."` | Không có TLS thì Kestrel bắt buộc phải khai báo `"Protocols": "Http2"`. |
| **7. Đổi `GrpcServices="Server"` trong `Submission.GrpcApi.csproj`** | Build thất bại vì thiếu lớp `GradingServiceClient`. | `error CS0426: The type name 'GradingServiceClient' does not exist in the type 'GradingService'` | `Server` chỉ sinh `GradingServiceBase`, không sinh stub `Client` để gọi. |

![Phá thử Bước 8 và ca 503](screenshots/09-edusubmit-pha-thu-503.png)

---

## Mục 5: Bài tập cuối chương (BT1–BT4)

### 5.1. BT1 (Bắt buộc) — `GetSubmissionHistory`
- **Hợp đồng `grading.proto`:** giữ chính xác tên, kiểu và số thứ tự theo yêu cầu:
  - `rpc GetSubmissionHistory (HistoryRequest) returns (HistoryReply);`
  - `HistoryRequest { string student_id = 1; }`
  - `HistoryReply { string student_id = 1; repeated GradeRecord records = 2; }`
  - `GradeRecord { int32 submission_id = 1; int32 assignment_id = 2; string student_id = 3; int32 score = 4; string feedback = 5; string graded_at = 6; }`
- **Xử lý & kết quả thật:** Lưu trữ mỗi lượt chấm vào `SubmissionStore` (bộ nhớ thread-safe, loại trừ mã `"BENCH"`). Khi `student_id` rỗng/trắng -> ném `InvalidArgument: Thieu student_id.`. Chạy kiểm thử trả đầy đủ lịch sử các bài của `SV001` (`1001`, `1002`, ...) và kiểm chứng `student_id = ""` -> `InvalidArgument` (xem ảnh `06-edusubmit-json-vs-protobuf.png`). Ngoài ra còn ánh xạ thêm `GET /api/submissions/history/{studentId}` ở `Submission.GrpcApi` để kiểm tra qua REST.

### 5.2. BT2 (Khó) — `WatchSubmissions` (Server Streaming)
- **Cài đặt:** Dùng `System.Threading.Channels.Channel<GradeRecord>` trong `SubmissionStore` để quản lý từng phiên đăng ký (`Subscribe(studentId)` / `Unsubscribe(id)`). Khi `GradingService.GradeSubmission` chấm xong một bài, `SubmissionStore.Record` chỉ đẩy bản sao `GradeRecord` vào các channel có `StudentId` khớp. Phía `WatchSubmissions` đọc `reader.ReadAllAsync(context.CancellationToken)` và ghi ra `responseStream.WriteAsync(...)`, bảo đảm dọn dẹp trong khối `finally { store.Unsubscribe(id); }`.
- **Kiểm chứng thực tế:** Mở luồng `WatchSubmissions("SV001")`, lần lượt gửi 3 bài qua REST `:5000` (`SV001` -> 6 điểm, `SV002` -> 8 điểm, `SV001` -> 10 điểm). Luồng chỉ nhận đúng **2 sự kiện của `SV001`** (`1007` và `1009`), lọc bỏ hoàn toàn bài của `SV002`, sau đó hủy luồng an toàn bằng `CancellationTokenSource`.
- **Khác biệt khi gỡ lỗi server streaming so với unary:**
  1. Ở lời gọi **unary**, lỗi xảy ra gọn trong một chu kỳ `await` duy nhất (trước khi nhận phản hồi). Ngược lại, ở **server streaming**, kết nối đã mở thành công (HTTP 200 OK đã trả về), nhưng lỗi (mạng đứt, `DeadlineExceeded`, `Cancelled`, ngoại lệ trong `WriteAsync`) có thể xảy ra **giữa chừng** sau khi đã nhận được một số phần tử.
  2. Khi gỡ lỗi phải theo dõi **log hai phía song song** (thời điểm `[Watch] bat dau...`, `[Grading] cham bai...`, `[Watch] da huy luong...`), đặt breakpoint ngay trong vòng `await foreach (var rec in call.ResponseStream.ReadAllAsync(...))`, và luôn kiểm tra khối `finally` giải phóng tài nguyên/thuê bao (`Unsubscribe`) để tránh rò rỉ bộ nhớ khi client ngắt kết nối đột ngột.

![BT2 WatchSubmissions lọc theo SV001](screenshots/07-edusubmit-bt2-stream.png)

### 5.3. BT3 (Vừa) — So sánh 100 lần gọi REST và gRPC
- **Thiết kế công bằng:** Thêm endpoint REST `POST /api/grading` trên cổng `5102` (`HttpProtocols.Http1`) trong `Grading.GrpcService` dùng chung hàm `GradingLogic.Evaluate`. Cả hai đường REST (`:5102`) và gRPC (`:5101`) cùng dùng `studentId = "BENCH"` để bỏ qua ghi console và lưu lịch sử.
- **Kỹ thuật đo byte thật:** Sử dụng `SocketsHttpHandler.ConnectCallback` bọc `NetworkStream` bằng lớp `CountingStream` (ghi nhận chính xác mọi lệnh `Read`/`ReadAsync` và `Write`/`WriteAsync` kể cả `Memory<byte>`/`ReadOnlyMemory<byte>`). Chạy 1 lần warm-up để thiết lập TCP + HTTP/2 preface/HPACK, reset bộ đếm, rồi đo **100 lần gọi liên tiếp**, lặp lại **3 lần độc lập**:
  - **Lần 1:** REST `55,800 B` (`27,200` gửi + `28,600` nhận, `29.6 ms`) vs gRPC `44,041 B` (`32,390` gửi + `11,651` nhận, `28.9 ms`) -> **78.9%**
  - **Lần 2:** REST `55,800 B` (`21.8 ms`) vs gRPC `44,058 B` (`23.6 ms`) -> **79.0%**
  - **Lần 3:** REST `55,800 B` (`20.6 ms`) vs gRPC `44,058 B` (`23.4 ms`) -> **79.0%**
- **Giải thích:** Byte gửi đi ở gRPC (`32,390 B`) hơi lớn hơn REST (`27,200 B`) do khung HTTP/2 HEADERS + DATA + WINDOW_UPDATE/ACK phía client, nhưng byte nhận về từ server nhỏ hơn rất nhiều (`11,668 B` so với `28,600 B`) nhờ nén HPACK và Protobuf nhị phân không gửi tên trường, giúp tổng lưu lượng giảm còn **~79%**. Thời gian 100 lần trên loopback dao động `20–30 ms` tương đương nhau vì không có độ trễ mạng thật.

![BT3 Benchmark 100 lần gọi REST vs gRPC](screenshots/08-edusubmit-bt3-bench.png)

### 5.4. BT4 (Thiết kế) — `Protos/notification.proto`
- Tệp `Protos/notification.proto` đã được thiết kế và kiểm chứng biên dịch thành công bằng `protoc.exe` (`exit code 0`, sinh `Notification.cs` và `NotificationGrpc.cs`).
- **Lựa chọn kiểu gọi:**
  - `rpc SendNotification (SendNotificationRequest) returns (SendNotificationReply);` -> chọn **Unary** vì dịch vụ gọi (`Grading`/`Submission`) gửi một thông báo cụ thể và cần nhận ngay xác nhận `accepted` + `notification_id` để bảo đảm đã tiếp nhận (không bị mất im lặng).
  - `rpc WatchNotifications (WatchNotificationsRequest) returns (stream Notification);` -> chọn **Server streaming** vì dịch vụ nhận (ví dụ cổng API/hub theo dõi) chỉ gửi 1 yêu cầu đăng ký theo `recipient_id`, sau đó máy chủ đẩy liên tục luồng thông báo mới theo thời gian mà không cần hỏi lại định kỳ (polling).
- **Thiết kế `enum NotificationKind`:** Giá trị `0` bắt buộc là `NOTIFICATION_KIND_UNSPECIFIED = 0;` theo chuẩn `proto3` vì giá trị mặc định của mọi trường `enum` là `0`: nếu một máy khách phiên bản cũ không gửi trường `kind`, máy chủ đọc ra `0` để phân biệt rõ giữa "chưa đặt" với giá trị nghiệp vụ thực tế (`GRADED = 1`, `DEADLINE = 2`, `ANNOUNCEMENT = 3`).

![BT4 notification.proto và biên dịch protoc](screenshots/10-bt4-notification-proto.png)

---

## Mục 6: Tổng hợp kiểm thử `requests.http` & Checklist nộp bài

### 6.1. Kết quả các ca trong `requests.http` (cổng `5000`)

| STT | Kịch bản kiểm thử | Kết quả thật | Ghi chú |
| :---: | :--- | :---: | :--- |
| 1 | `GET /` | `200 OK` | `"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC http://localhost:5101"` |
| 2 | `POST /api/submissions` (60 ký tự) | `200 OK` | `score = 8`, `grader = "Grading.GrpcService"` |
| 3 | `POST /api/submissions` (ngắn `"ok"`) | `200 OK` | `score = 3` (dưới 12 ký tự) |
| 4 | `POST /api/submissions` (dài $\ge 80$ ký tự) | `200 OK` | `score = 10` |
| 5 | `POST /api/submissions` (thiếu `answerText`) | `400 Bad Request` | Đã sửa lỗi gốc `500 ArgumentNullException` -> trả `Thieu truong answerText.` |
| 6 | `POST /api/submissions` (JSON hỏng) | `400 Bad Request` | Từ chối lỗi cú pháp JSON ở tầng Minimal API |
| 7 | `POST /api/submissions` (thiếu `Content-Type`) | `415 Unsupported Media Type` | Thiếu `application/json` |
| 8 | `GET /api/submissions/history/SV001` | `200 OK` | Lấy lịch sử chấm qua gRPC BT1 `GetSubmissionHistory` |
| 9 | `[Ghi chú] POST /api/submissions` khi tắt `Grading.GrpcService` (`:5101`) | `503 Service Unavailable` | `{"title":"Dich vu cham bai khong phan hoi","status":503,...}` |

### 6.2. Đối chiếu tiêu chí chấm (Slide 63)

- **Tiêu chí 1 (Chạy được):** `CalcGrpc.slnx` và `GrpcSubmissionSystem.slnx` build `0 Warning(s), 0 Error(s)`; `CalcGrpc` đủ 4 phép + streaming + Luyện tập A/B; `EduSubmit` cổng `5000` gọi gRPC `5101`, gọi trực tiếp `5101` được, có đầy đủ BT1 (`GetSubmissionHistory`), BT2, BT3, BT4.
- **Tiêu chí 2 (`requests.http`):** Đủ 9 ca REST cổng `5000` (gồm cả ghi chú ca tắt dịch vụ chấm `503`).
- **Tiêu chí 3 (Giải thích trong `README.md`):** Đầy đủ 5 câu hỏi thiết kế gRPC, lý do `Server`/`Client`, `AddSingleton`, bảng số đo JSON/Protobuf và giải thích, phân biệt API ngoài/trong.
- **Tiêu chí 4 (Phá thử):** Đủ 7 ca `CalcGrpc` và 7 ca `EduSubmit` đều có cột **Dự đoán** trước khi chạy, kết quả thật và giải thích.
- **Tiêu chí 5 (Git cục bộ):** Chuỗi commit tuần tự theo từng bước (`>= 8` commit), `.gitignore` loại trừ `bin/`, `obj/`, `.vs/`, chưa tự ý push/PR.

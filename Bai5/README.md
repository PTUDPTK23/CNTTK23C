# Báo cáo Thực hành Bài 5 — Giao tiếp giữa các dịch vụ với gRPC

- **Sinh viên:** Thân Tuấn Linh
- **MSSV:** DTC245200390
- **Lớp:** CNTTK23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây
- **Nội dung:** Lý thuyết RPC → CalcGrpc → EduSubmit gRPC (kèm BT1–BT4)

---

## Cấu trúc thư mục

```text
Bai5/
├─ README.md                          # Báo cáo tổng hợp (file này)
├─ requests.http                      # 12 ca kiểm thử REST ở cổng 5000 + phá thử
├─ img/                               # Ảnh minh chứng chạy thật
│  ├─ 1-calcgrpc-ket-qua.png
│  ├─ 2-edusubmit-rest-va-grpc.png
│  ├─ 3-requests-http-va-pha-thu.png
│  ├─ 4-bt1-bt2-bt3-bt4.png
│  └─ 5-so-sanh-byte.png
├─ .vscode/
│  ├─ launch.json                     # 8 cấu hình F5 cho VS Code
│  └─ tasks.json                      # Build 2 solution
├─ CalcGrpc/                          # Phần 2: luyện gRPC cơ bản (cổng 5200)
│  ├─ CalcGrpc.slnx
│  ├─ Directory.Build.props
│  └─ src/
│     ├─ CalcGrpcService/             # Server: 7 rpc (5 bắt buộc + bài A, B)
│     │  ├─ Protos/calculator.proto
│     │  └─ Services/CalculatorService.cs
│     └─ CalcGrpcClient/              # Console client: unary, lỗi, deadline, hủy, stream
└─ GrpcSubmissionSystem/              # Phần 3: EduSubmit gRPC (5000 + 5101)
   ├─ GrpcSubmissionSystem.slnx
   ├─ Directory.Build.props
   ├─ README.md                       # Hướng dẫn chạy nhanh
   └─ src/
      ├─ Grading.GrpcService/         # 5101: grading.proto + notification.proto (BT4)
      │  ├─ Protos/grading.proto
      │  ├─ Protos/notification.proto
      │  └─ Services/                 # GradingService, NotificationService, 2 kho in-memory
      ├─ Submission.GrpcApi/          # 5000: REST cửa trước + là client gRPC cửa sau
      └─ Submission.GrpcClient/       # Console: demo, history, watch (BT2), notify (BT4), bench (BT3)
```

> Ảnh trong `img/` được chụp từ chính các cửa sổ terminal khi chạy thật trên máy, nội dung log giữ nguyên.

---

## I. Phần 2 — CalcGrpc (cổng 5200)

### 1. Hợp đồng `calculator.proto` (viết trước, không viết C# trước)

`CalcGrpc/src/CalcGrpcService/Protos/calculator.proto` có **7 rpc** và **8 message**:

| rpc | Kiểu gọi | Vào → Ra | Ghi chú |
|:---|:---|:---|:---|
| `Add`, `Subtract`, `Multiply`, `Divide` | unary | `CalcRequest` → `CalcReply` | 4 phép dùng chung một cặp message |
| `MultiplicationTable` | server streaming | `TableRequest` → `stream TableRow` | 1 yêu cầu, 10 dòng theo thời gian |
| `Sqrt` | unary | `SqrtRequest` → `CalcReply` | **Bài A** |
| `Countdown` | server streaming | `CountdownRequest` → `stream CountdownTick` | **Bài B** |

`CalcRequest` có 2 trường `double a = 1; double b = 2;`. Số thứ tự trường là định danh nhị phân trên dây — đổi tên được, **không được đổi số** sau khi đã phát hành hợp đồng.

### 2. Một `.proto`, hai bộ mã sinh ra

| Project | Khai báo | Mã nhận được | Dùng để |
|:---|:---|:---|:---|
| `CalcGrpcService` | `GrpcServices="Server"` | `Calculator.CalculatorBase` + các lớp message | Kế thừa, `override`, `MapGrpcService` |
| `CalcGrpcClient` | `GrpcServices="Client"` | `Calculator.CalculatorClient` + các lớp message | `new CalculatorClient(channel)` rồi gọi |

Máy khách trỏ thẳng tới `..\CalcGrpcService\Protos\calculator.proto` nên **chỉ có một bản hợp đồng**: sửa một chỗ, cả hai phía build lại theo. Mã sinh nằm trong `obj/`, mỗi lần build sinh lại nên không sửa và không commit.

### 3. Kết quả chạy thật (2 cửa sổ)

![Kết quả chạy CalcGrpc](img/1-calcgrpc-ket-qua.png)

Tóm tắt đúng như log:

| Ca | Kết quả thật |
|:---|:---|
| Unary | `Add(10, 20) = 30`, `Multiply(7, 8) = 56`, `Divide(100, 4) = 25` |
| Chia cho 0 | `InvalidArgument - Khong the chia cho 0.` (mã + thông điệp đến máy khách nguyên vẹn) |
| Deadline quá khứ | `DeadlineExceeded` |
| Hủy bằng `CancellationToken` | `Cancelled` |
| Server streaming bảng 7 | đủ 10 dòng, tổng 2 109 ms (200 ms/dòng) |
| `Number = 10` | `InvalidArgument - So phai tu 1 den 9.` |
| Deadline 700 ms cho bảng 9 | nhận 4 dòng rồi `DeadlineExceeded`; 4 dòng đã nhận vẫn dùng được |
| Bài A `Sqrt` | `Sqrt(16) = 4`; `Sqrt(-4)` → `InvalidArgument - So am khong co can bac hai.` |
| Bài B `Countdown(5)`, deadline 2,5 s | nhận `tick 5, 4, 3` rồi `DeadlineExceeded sau 3 phan tu` |

Máy chủ log thêm `Service method 'MultiplicationTable' canceled.` / `'Countdown' canceled.` — deadline được **lan truyền** xuống `context.CancellationToken`, dịch vụ tự dừng chứ không chạy tiếp vô ích.

### 4. Bài A và Bài B (luyện tập)

**Bài A — `Sqrt`:** số âm trả `InvalidArgument` đúng nghiệp vụ; số không âm trả `Math.Sqrt`.

**Bài B — `Countdown`:** mỗi giây ghi một `CountdownTick`; máy khách đặt deadline 2,5 s với `N = 5` nên nhận 3 phần tử (5, 4, 3 ở 0 s, 1 s, 2 s) rồi `DeadlineExceeded`.

**Bài C — dự đoán mã trạng thái (ghi vào vở):**

| Tình huống | Mã trạng thái | Giải thích |
|:---|:---|:---|
| (1) Máy khách gọi `Sqrt` nhưng máy chủ chưa `override` | `Unimplemented` | Lớp base có sẵn nhưng ném `Unimplemented` |
| (2) Hủy `Countdown(5)` sau 100 ms | `Cancelled` (nhận 1 phần tử) | Token hủy đến trước deadline |
| (3) Máy chủ ném `Exception` thường | `Unknown`, detail chung chung | Không phải `RpcException` nên mất mã nghiệp vụ |
| (4) Máy chủ đang tắt | `Unavailable` | Không kết nối được subchannel |

### 5. Phá thử CalcGrpc (dự đoán trước khi chạy)

| STT | Thao tác | Dự đoán | Kết quả thật | Giải thích |
|:---:|:---|:---|:---|:---|
| 1 | Mở `http://localhost:5200` bằng trình duyệt | `400` vì chỉ nói HTTP/2 | `400` `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | gRPC chỉ nói HTTP/2; trình duyệt gửi HTTP/1.1 |
| 2 | Xóa khối `Kestrel` trong `appsettings.json` | Máy khách lỗi `HTTP_1_1_REQUIRED` | `Internal ... HTTP/2 error code 'HTTP_1_1_REQUIRED' (0xd)` | Chạy `http://` không TLS phải ép `"Protocols": "Http2"` |
| 3 | Tắt máy chủ rồi chạy máy khách | `Unavailable` | `Unavailable - Error connecting to subchannel.` | Không có tiến trình lắng nghe ở 5200 |
| 4 | Gọi `MultiplicationTable(Number = 10)` | `InvalidArgument` | `InvalidArgument - So phai tu 1 den 9.` | Máy chủ kiểm tra dữ liệu trước khi ghi luồng |
| 5 | Deadline 700 ms cho bảng 9 (200 ms/dòng) | 4 dòng rồi `DeadlineExceeded` | đúng 4 dòng rồi `DeadlineExceeded` | Hạn chót cắt giữa luồng, phần đã nhận vẫn hợp lệ |
| 6 | Đổi `rpc Add` thành `rpc Cong` nhưng quên sửa `override` | Lỗi biên dịch `CS0115` | `error CS0115: 'CalculatorService.Add(...)': no suitable method found to override` | Hợp đồng lệch lộ ra lúc build, không đợi đến lúc chạy |
| 7 | Đổi số thứ tự trường ở phía máy khách (`a = 2; b = 1`) | Kết quả sai **im lặng** | `Divide(100, 4) = 0,04` (đúng phải là 25), không có lỗi nào báo | Trên dây chỉ có số thứ tự, không có tên trường |

### 6. Bốn kiểu gọi và mã trạng thái

| Kiểu | Ý nghĩa | Ví dụ trong bài |
|:---|:---|:---|
| Unary | 1 yêu cầu → 1 phản hồi | `Add`, `GradeSubmission` |
| Server streaming | 1 yêu cầu → nhiều phản hồi | `MultiplicationTable`, `WatchSubmissions` |
| Client streaming | nhiều yêu cầu → 1 phản hồi | tải tệp bài nộp theo khúc (thiết kế) |
| Hai chiều | hai luồng độc lập | chat / trao đổi liên tục (thiết kế) |

Mã hay gặp: `OK 200`, `InvalidArgument 400`, `NotFound 404`, `Unimplemented 501`, `Unavailable 503`, `DeadlineExceeded 504`, `Cancelled 499`, `Internal 500`. Trên dây, mã gRPC nằm trong trailer `grpc-status`; mã HTTP của lời gọi gRPC hầu như luôn là 200.

---

## II. Phần 3 — EduSubmit gRPC (REST cổng 5000 + gRPC cổng 5101)

### 1. Kiến trúc và luồng một bài nộp

```text
Trình duyệt / PowerShell / Submission.GrpcClient
        │  JSON (HTTP/1.1)
        ▼
Submission.GrpcApi · cổng 5000
  POST /api/submissions  →  GradingServiceClient (SINH)  →  GrpcChannel http://localhost:5101
        │  Protobuf (HTTP/2)
        ▼
Grading.GrpcService · cổng 5101
  GradingService : GradingServiceBase (SINH)
  GradeSubmission / GetSubmissionHistory / WatchSubmissions
```

Một request đi qua 4 lần đổi dạng: **JSON → record C# → Protobuf → message C#** ở máy chủ; chiều về ngược lại. Trình duyệt **không** gọi thẳng 5101 vì (a) dịch vụ chỉ nói HTTP/2 + Protobuf, trình duyệt nhận 400; (b) đây là API nội bộ, không nên lộ ra ngoài. `Submission.GrpcApi` đứng ở biên làm gateway.

![Ba cửa sổ: Grading, API và client](img/2-edusubmit-rest-va-grpc.png)

### 2. Năm câu hỏi thiết kế gRPC

1. **Ranh giới — ai gọi ai, trong hay ngoài, có cần chờ?**
   - Máy khách ngoài chỉ thấy `Submission.GrpcApi` (REST/JSON, cổng 5000).
   - Bên trong, API gọi `Grading.GrpcService` (gRPC/Protobuf, cổng 5101).
   - Cần điểm ngay để trả cho sinh viên → chọn RPC **đồng bộ** (unary + `await`).

2. **Thủ tục — tên rpc là động từ gì, kiểu gọi nào?**
   - `rpc GradeSubmission` — unary.
   - BT1 thêm `rpc GetSubmissionHistory` — unary trả `repeated`.
   - BT2 thêm `rpc WatchSubmissions` — server streaming.

3. **Thông điệp — trường nào, kiểu gì, số mấy?**
   - Vào: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - Ra: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `GradeRecord` (BT1/BT2): `submission_id 1`, `assignment_id 2`, `student_id 3`, `score 4`, `feedback 5`, `graded_at 6`.

4. **Lỗi và thời gian — mã nào, deadline bao lâu, hủy khi nào?**
   - Thiếu `student_id`/`answer_text` → `InvalidArgument`.
   - Mọi lời gọi nội bộ đặt **deadline 3 giây** và truyền `HttpContext.RequestAborted`.
   - Dịch vụ chấm tắt/quá hạn → API trả **503** kèm chi tiết, không để 500.

5. **Kết nối — địa chỉ nào, ai giữ `.proto`, bên nào Server/Client?**
   - `GradingUrl` đọc từ `appsettings.json`, mặc định `http://localhost:5101`.
   - `.proto` đặt trong `Grading.GrpcService`; API và console trỏ tới bằng đường dẫn tương đối.
   - Server: `GrpcServices="Server"`; hai phía gọi: `GrpcServices="Client"`; `GrpcChannel` đăng ký **singleton** trong DI.

### 3. Vì sao phải khai báo Server/Client đúng phía?

- `GrpcServices="Server"` sinh `GradingService.GradingServiceBase` để **kế thừa** và `MapGrpcService<GradingService>()` — không sinh client.
- `GrpcServices="Client"` sinh `GradingService.GradingServiceClient` để **gọi** — không sinh base.
- Đã thử đổi API sang `Server`: build báo `CS0426: The type name 'GradingServiceClient' does not exist in the type 'GradingService'`.
- Nếu service khai `Client` thì ngược lại, không có lớp base để `override`.
- Mã sinh nằm trong `obj/`, **không sửa, không commit** (đã có trong `.gitignore`).

### 4. Tám bước của EduSubmit và kết quả kiểm tra

| Bước | Việc | Kết quả thật |
|:---:|:---|:---|
| 1 | Solution 3 project + gói NuGet | `dotnet build` 0 lỗi, 3 project |
| 2 | `grading.proto` + `<Protobuf>` Server/Client | Sinh `GradingServiceBase` và `GradingServiceClient` |
| 3 | `GradingService` + `Program.cs` + Http2 | Nghe ở 5101; GET bằng HTTP/1.1 nhận `400 HTTP/2 only` |
| 4 | API: `GrpcChannel` + client vào DI | `GET :5000/` trả dòng chào |
| 5 | `POST /api/submissions` gọi gRPC | Trả `score 8`, `grader Grading.GrpcService` |
| 6 | Chạy 3 cửa sổ, xem log hai dịch vụ | Cửa sổ 1 in `[Grading] cham bai 1001 cua SV001: 8 diem` |
| 7 | Client gọi gRPC trực tiếp, đo byte | JSON 134 B, Protobuf 79 B; 100 lần: 54 000 B vs 45 641 B |
| 8 | Phá thử + BT1 | Tắt dịch vụ chấm → 503; BT1 trả lịch sử đúng |

### 5. `requests.http` — 12 ca và kết quả thật

![Kiểm thử REST và phá thử](img/3-requests-http-va-pha-thu.png)

| STT | Ca | Kết quả thật |
|:---:|:---|:---|
| 1 | `GET /` | `200` + dòng chào `Submission.GrpcApi dang chay...` |
| 2 | Nộp bài 65 ký tự | `200` `score 8`, `grader Grading.GrpcService` |
| 3 | Câu trả lời `"ok"` | `200` `score 3` (dưới 12 ký tự) |
| 4 | Thiếu `answerText` | `400` `{"error":"Thieu answerText."}` — **đã sửa lỗi thật của giáo trình** |
| 5 | `answerText: null` | `400` cùng thông điệp, không để Protobuf ném `ArgumentNullException` |
| 6 | JSON hỏng | `400 BadHttpRequestException` |
| 7 | `GET /api/submissions/1002` | `200` + kết quả đã lưu |
| 8 | `GET /api/students/SV001/history` | `200`, BT1 trả 4 bản ghi |
| 9 | Thiếu `Content-Type` | `415 Unsupported Media Type` |
| 10 | `GET /api/submissions` (sai method) | `405 Method Not Allowed` |
| 11 | GET cổng 5101 bằng HTTP/1.1 | `400` `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` |
| 12 | Tắt `Grading.GrpcService` rồi POST | `503` — lần đầu `DeadlineExceeded` (hạn 3 s), lần sau `Unavailable` |

### 6. Đo JSON và Protobuf (Bước 7 + BT3)

![So sánh dung lượng](img/5-so-sanh-byte.png)

| Phép đo | JSON (REST) | Protobuf (gRPC) | Nhận xét |
|:---|:---:|:---:|:---|
| Nội dung 1 **yêu cầu** | **134 B** | **79 B** (59%) | Bỏ tên trường; câu trả lời 65 ký tự chiếm phần lớn |
| Nội dung 1 **phản hồi** | **127 B** | **84 B** (66%) | Phần cố định (id, điểm, grader) khó nén hơn |
| **100 lần gọi**, byte trên socket | **54 000 B** / 12 ms | **45 641 B** / 22 ms | Header HTTP/2 + khung làm khoảng cách còn **85%** (giảm 15%) |

Giải thích:

- Protobuf **không gửi tên trường**, chỉ gửi số thứ tự + giá trị, nên phần nội dung nhỏ hơn khoảng 41%.
- Khi tính cả header, khoảng cách hẹp lại vì mỗi lời gọi HTTP/2 vẫn có frame/header; 100 lời gọi nhỏ trên `localhost` nên **gRPC không nhanh hơn** (12 ms so với 22 ms — chênh lệch trong cùng máy, thời gian dao động).
- Lợi thế tốc độ của gRPC hiện rõ hơn khi mạng thật, gọi song song, thông điệp lớn hoặc streaming — không phải khi đo 100 gói nhỏ tuần tự trên localhost.
- Số liệu đo bằng cách bọc `NetworkStream` trong `SocketsHttpHandler.ConnectCallback` để đếm byte thật cả hai chiều. Mã sinh viên `BENCH` được dùng để không ghi log/không lưu lịch sử, đảm bảo công bằng.

### 7. BT1–BT4 (đã chạy thật)

![BT1, BT2, BT3, BT4](img/4-bt1-bt2-bt3-bt4.png)

**BT1 — `GetSubmissionHistory` (bắt buộc, unary + `repeated`)**

- Đúng tên và số thứ tự trường như đề: `HistoryRequest.student_id = 1`, `GradeRecord` 1..6.
- `student_id` rỗng → `InvalidArgument - Thieu student_id.`
- Kết quả thật: `SV001` trả 2 bản ghi (bài 1001, 1002) kèm điểm và thời điểm chấm.
- Có thêm đường REST `GET /api/students/{studentId}/history` để thấy API biên bọc BT1.

**BT2 — `WatchSubmissions` (server streaming)**

- Đăng ký một lần cho `SV001`, sau đó mỗi bài vừa chấm của đúng SV được đẩy vào luồng qua `Channel<GradeRecord>`.
- Kết quả thật: nộp bài cho `SV002` → **không** vào luồng; nộp 2 bài cho `SV001` → nhận đúng 2 sự kiện (1004, 1005), sau đó hủy luồng.
- **Khác biệt khi gỡ lỗi so với unary:** lỗi có thể đến **giữa** luồng chứ không chỉ lúc gọi; phải đặt breakpoint trong `await foreach`, xem log cả hai phía và nhớ rằng máy khách hủy sẽ làm `WriteAsync` phía máy chủ ném `OperationCanceledException` (đã bắt và dọn dẹp trong `finally`).

**BT3 — So sánh REST và gRPC 100 lần**

- Thêm `POST /api/grading` chạy **cùng logic chấm** nhưng không qua gRPC, rồi đo byte/thời gian ở cả hai đường.
- Kết quả: 54 000 B (REST) so với 45 641 B (gRPC) — 85%; thời gian 12 ms so với 22 ms. Nguyên nhân: nội dung Protobuf nhỏ hơn nhưng header/khung và độ trễ h2c trên cùng máy làm lợi thế tốc độ không hiện ra.

**BT4 — `notification.proto` (thiết kế + chạy thử)**

```proto
service NotificationService {
  rpc SendNotification (SendNotificationRequest) returns (SendNotificationReply); // unary
  rpc WatchNotifications (WatchNotificationsRequest) returns (stream Notification); // server streaming
}

enum NotificationKind {
  NOTIFICATION_KIND_UNSPECIFIED = 0;
  NOTIFICATION_KIND_GRADED = 1;
  NOTIFICATION_KIND_DEADLINE = 2;
  NOTIFICATION_KIND_ANNOUNCEMENT = 3;
}
```

- `SendNotification` là **unary** vì bên gửi cần biết "đã nhận" (id, thời điểm, số người nhận).
- `WatchNotifications` là **server streaming** vì mở một lần rồi nhận nhiều thông báo theo thời gian.
- `enum` trong proto3 luôn có giá trị `0` làm "chưa đặt": máy khách cũ không gửi trường này thì máy chủ đọc ra `UNSPECIFIED` và từ chối bằng `InvalidArgument` (đã thử).
- Kết quả thật: luồng của `SV001` nhận đúng 2 thông báo (Graded, Deadline); thông báo cho `SV002` không lọt vào.

### 8. Phá thử EduSubmit gRPC

| STT | Thao tác | Dự đoán | Kết quả thật | Giải thích |
|:---:|:---|:---|:---|:---|
| 1 | Tắt `Grading.GrpcService` rồi POST | `503`, không phải 500 | `503` `gRPC DeadlineExceeded` (lần đầu) rồi `Unavailable` | API biên bắt `RpcException` và báo rõ dịch vụ nội bộ chết |
| 2 | JSON thiếu `answerText` | Lỗi 500 vì Protobuf không nhận null | `400` `Thieu answerText.` | **Đã sửa** bằng kiểm tra `request.AnswerText is null` trước khi tạo message |
| 3 | JSON hỏng | `400` | `400 BadHttpRequestException` | Model binding của Minimal API |
| 4 | Thiếu `Content-Type` | `415` | `415 Unsupported Media Type` | Binding JSON yêu cầu header đúng |
| 5 | GET vào `/api/submissions` | `405` | `405 Method Not Allowed` | Chỉ đăng ký `MapPost` |
| 6 | Mở `http://localhost:5101` bằng trình duyệt | `400` HTTP/2 only | `400` `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | Dịch vụ nội bộ không phục vụ trình duyệt |
| 7 | Xóa khối `Kestrel` của Grading | API trả `503` | `503` `gRPC Internal ... HTTP_1_1_REQUIRED (0xd)` | Thiếu ép HTTP/2 khi chạy không TLS |
| 8 | Đổi `<Protobuf ... GrpcServices="Client">` của API thành `Server` | Build lỗi vì không có client | `CS0426: 'GradingServiceClient' does not exist` | Server chỉ sinh lớp cơ sở |
| 9 | Nộp bài cho SV002 khi đang xem luồng SV001 | Không nhận | Không nhận | Lọc theo `student_id` trong `GradeStore` |

### 9. API hướng máy khách và API nội bộ trong EduSubmit

| Vai trò | Biên ngoài (client-facing) | Bên trong (internal) |
|:---|:---|:---|
| Thành phần | `Submission.GrpcApi` · cổng 5000 | `Grading.GrpcService` · cổng 5101 |
| Ai gọi | Trình duyệt, PowerShell, `Submission.GrpcClient` | Chỉ API nộp bài / console nội bộ |
| Định dạng | JSON (văn bản, đọc và gỡ lỗi được) | Protobuf (nhị phân, kiểu chặt) |
| Giao thức | HTTP/1.1 | HTTP/2 |
| Hợp đồng | Tài liệu REST + DTO | `grading.proto` |
| Ưu tiên | Dễ dùng, dễ khám phá, tương thích ngược | Nhanh, gọn, streaming, kiểm tra kiểu lúc biên dịch |
| Bảo mật | API key/OAuth2, giới hạn tần suất | mTLS, service mesh (khi triển khai thật) |

Kết luận: hệ thống dùng **cả hai** — REST/GraphQL ở cửa trước, gRPC ở cửa sau. gRPC không thay REST.

### 10. Ghi chú kỹ thuật đáng chú ý

- **DI:** `GrpcChannel` và `GradingServiceClient` đăng ký `AddSingleton` — một kênh dùng chung, giữ kết nối HTTP/2, không tạo lại mỗi request.
- **Deadline + hủy:** mọi lời gọi nội bộ có `deadline: DateTime.UtcNow.AddSeconds(3)` và `cancellationToken: http.RequestAborted`; ai đến trước thì thắng.
- **Kestrel:** `Grading.GrpcService` và `CalcGrpcService` ép `"Protocols": "Http2"` vì chạy `http://` không TLS; API 5000 **không** ép để trình duyệt/REST vẫn gọi được.
- **Mã bài nộp:** `SubmissionStore` tăng dần 1001, 1002… (bản giáo trình cố định 1001).
- **Version thực tế:** .NET 10, `Grpc.AspNetCore` 2.71.0, `Grpc.Net.Client` 2.71.0, `Grpc.Tools` 2.71.0, `Google.Protobuf` 3.30.2 (các gói có sẵn trong máy; API tương đương bản 2.85/3.36 trong slide). `Directory.Build.props` giữ `AllowMissingPrunePackageData` như Bài 4.
- **Gỡ lỗi:** không dùng trình duyệt/REST Client cho gRPC; dùng client console, log hai phía, Postman gRPC hoặc `grpcurl`. REST Client chỉ thử phần REST ở cổng 5000 (`requests.http`).

---

## III. Cách chạy

### 1. Dòng lệnh (3 cửa sổ)

```powershell
# Cửa sổ 1 — dịch vụ chấm (bên trong)
dotnet run --project GrpcSubmissionSystem/src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2 — API nộp bài (cửa trước)
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3 — máy khách (chọn 1 trong các lệnh)
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient                 # demo + BT1 + đo byte
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- watch        # BT2
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- notify       # BT4
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- bench        # BT3
```

CalcGrpc:

```powershell
dotnet run --project CalcGrpc/src/CalcGrpcService --urls http://localhost:5200
dotnet run --project CalcGrpc/src/CalcGrpcClient
```

> Nếu cổng bị chiếm, đổi `--urls` và truyền URL mới cho client. Với client EduSubmit: `-- demo http://localhost:5000 http://localhost:5101`.

### 2. Trong VS Code

1. Mở **thư mục `Bai5`** (File → Open Folder).
2. Cài extension **C# Dev Kit** (hoặc C#).
3. Mở Run and Debug, chọn một trong 8 cấu hình có sẵn:
   `1. CalcGrpcService (5200)`, `2. CalcGrpcClient`, `3. Grading.GrpcService (5101)`, `4. Submission.GrpcApi (5000)`, `5–8` là các chế độ của `Submission.GrpcClient`.
4. Bấm F5 cho từng cửa sổ (VS Code tự mở terminal riêng). Cấu hình build nằm trong `.vscode/tasks.json`.

---

## IV. Tự kiểm theo 5 tiêu chí (10 điểm)

| Tiêu chí | Điểm | Minh chứng trong thư mục `Bai5` |
|:---|:---:|:---|
| 1. Chạy được | 4 | Build 0 lỗi; CalcGrpc đủ 4 phép + streaming; `POST :5000` trả điểm do gRPC chấm; gọi thẳng gRPC 5101 được; có BT1 `GetSubmissionHistory`; ảnh `1`, `2`, `4` |
| 2. `requests.http` | 2 | 12 ca: `GET /`, nộp đúng, câu trả lời ngắn, thiếu `answerText`, `null`, JSON hỏng, xem lại bài, history, 415, 405, 400 HTTP/2, 503 khi tắt dịch vụ chấm; ảnh `3` |
| 3. Giải thích | 2 | Mục II.2 (5 câu hỏi thiết kế), II.3 (Server/Client), II.6 (bảng số đo + giải thích), II.9 (API ngoài/trong) |
| 4. Phá thử | 1 | Bảng I.5 (7 dòng) và II.8 (9 dòng), đều có dự đoán trước, kết quả thật, giải thích |
| 5. Git & PR | 1 | ≥ 8 commit theo bước, `.gitignore` loại `bin/`, `obj/`; PR `Bai5 - DTC245200390 - Thân Tuấn Linh`; chỉ sửa thư mục `Bai5` |

---

## V. Git và Pull Request

Bài làm nằm gọn trong thư mục `Bai5`. Các bước đưa lên GitHub:

```powershell
# 1. Tạo nhánh riêng trong repo của lớp
git checkout -b bai5-dtc245200390

# 2. Commit theo bước (tối thiểu 8 commit)
git add Bai5/CalcGrpc
git commit -m "Bai5 - B1: tao solution CalcGrpc"
git add Bai5/CalcGrpc/src/CalcGrpcService/Protos
git commit -m "Bai5 - B2: viet calculator.proto"
git add Bai5/CalcGrpc/src/CalcGrpcService
git commit -m "Bai5 - B3-B5: sinh ma, CalculatorService, Kestrel Http2"
git add Bai5/CalcGrpc/src/CalcGrpcClient
git commit -m "Bai5 - B6-B8: client unary, loi, deadline, streaming"
git add Bai5/GrpcSubmissionSystem/src/Grading.GrpcService
git commit -m "Bai5 - E1-E3: Grading.GrpcService + grading.proto"
git add Bai5/GrpcSubmissionSystem/src/Submission.GrpcApi
git commit -m "Bai5 - E4-E5: API nop bai goi gRPC"
git add Bai5/GrpcSubmissionSystem/src/Submission.GrpcClient
git commit -m "Bai5 - E7: client, BT1-BT4"
git add Bai5/requests.http Bai5/README.md Bai5/img Bai5/.vscode
git commit -m "Bai5 - E8: requests.http, README, anh minh chung"

# 3. Đẩy nhánh và tạo PR
git push -u origin bai5-dtc245200390
```

> Có thể chạy `./git-commit-theo-buoc.ps1` để tự động tạo 10 commit theo đúng thứ tự trên (script kiểm tra `git` trước khi chạy).

Kiểm tra trước khi nộp: `git status` không có `bin/`, `obj/`, không có tệp rác; `dotnet build` cả hai solution đều 0 lỗi.

---

## VI. Kết luận

- RPC giữ cảm giác "gọi hàm", nhưng khác gọi hàm cục bộ ở bốn thứ có thể hỏng: mạng/máy chủ, thời gian chờ, bên gọi bỏ đi, dữ liệu lệch hợp đồng.
- gRPC = HTTP/2 + Protobuf + bốn kiểu gọi; `.proto` là hợp đồng duy nhất sinh mã cho cả hai phía.
- Tên trường đổi được, **số thứ tự thì không**; lệch hợp đồng lộ ra lúc biên dịch là nhờ ơn trên.
- Dịch vụ nội bộ hỏng thì API biên phải trả 503 rõ ràng, không để 500.
- Protobuf gọn hơn JSON (79 so với 134 byte) nhưng **không tự động nhanh hơn** — lợi thế thật đến từ mạng, gọi song song và streaming.

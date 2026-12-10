# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

Thư mục này chứa đầy đủ cả **2 phần thực hành** của Bài 5 (môn *Phát triển ứng dụng phân tán*):
1. `CalcGrpc/` — Ví dụ gRPC cơ bản (4 phép tính unary, `MultiplicationTable` server streaming, lỗi/deadline/hủy, và bài luyện tập `Sqrt`, `Countdown`).
2. `GrpcSubmissionSystem/` — Hệ thống **EduSubmit gRPC** gồm REST gateway (`Submission.GrpcApi`), dịch vụ chấm bài (`Grading.GrpcService`), máy khách console (`Submission.GrpcClient`), cùng các bài tập cuối chương **BT1–BT4**.

---

## Cấu trúc thư mục

```text
b5/
├── CalcGrpc/
│   ├── CalcGrpc.slnx
│   └── src/
│       ├── CalcGrpcService/          # Máy chủ gRPC (cổng 5200, HTTP/2)
│       │   └── Protos/calculator.proto
│       └── CalcGrpcClient/           # Máy khách console thử unary, streaming, lỗi, deadline, hủy
├── GrpcSubmissionSystem/
│   ├── GrpcSubmissionSystem.slnx
│   └── src/
│       ├── Grading.GrpcService/      # Dịch vụ chấm bài gRPC (cổng 5101, HTTP/2)
│       │   └── Protos/
│       │       ├── grading.proto     # Hợp đồng chính (GradeSubmission, BT1, BT2)
│       │       └── notification.proto# Thiết kế BT4
│       ├── Submission.GrpcApi/       # Cổng REST ngoài (cổng 5000) gọi gRPC nội bộ
│       └── Submission.GrpcClient/    # Máy khách gRPC trực tiếp + đo JSON/Protobuf + BT1/BT2/BT3
├── requests.http                     # Các ca kiểm thử REST cổng 5000
└── README.md
```

---

## Hướng dẫn build và chạy

### Phần 1: `CalcGrpc`

```powershell
# Terminal 1: chạy máy chủ gRPC ở cổng 5200
dotnet run --project CalcGrpc/src/CalcGrpcService --urls http://localhost:5200

# Terminal 2: chạy máy khách console
dotnet run --project CalcGrpc/src/CalcGrpcClient -- http://localhost:5200
```

### Phần 2: `GrpcSubmissionSystem` (EduSubmit gRPC)

```powershell
# Terminal 1: chạy dịch vụ chấm bài gRPC (HTTP/2, cổng 5101)
dotnet run --project GrpcSubmissionSystem/src/Grading.GrpcService --urls http://localhost:5101

# Terminal 2: chạy cổng REST API (cổng 5000)
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcApi --urls http://localhost:5000

# Terminal 3: gửi bài bằng PowerShell hoặc chạy Submission.GrpcClient
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'

dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 http://localhost:5000
```

---

## Trả lời 5 câu hỏi thiết kế gRPC (EduSubmit)

1. **Ranh giới:** Máy khách bên ngoài (trình duyệt, PowerShell, ứng dụng di động) chỉ gọi qua REST/JSON tới `Submission.GrpcApi` (cổng `5000`). Giao tiếp nội bộ giữa `Submission.GrpcApi` và `Grading.GrpcService` (cổng `5101`) dùng gRPC/Protobuf. Do API cần trả điểm ngay trong phản hồi nộp bài nên đây là lời gọi **RPC đồng bộ về logic** (`await`).
2. **Thủ tục:**
   - `GradeSubmission`: kiểu **unary** (1 yêu cầu chấm bài → 1 kết quả điểm).
   - `GetSubmissionHistory` (BT1): kiểu **unary** (1 mã sinh viên → danh sách bài đã chấm).
   - `WatchSubmissions` (BT2): kiểu **server streaming** (1 lần đăng ký → nhận luồng bản ghi mỗi khi có bài mới chấm xong).
3. **Thông điệp & số thứ tự trường:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest`: `student_id = 1`; `HistoryReply`: `student_id = 1`, `records = 2` (`repeated GradeRecord`).
   - `GradeRecord`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`.
   - Số thứ tự trường được giữ cố định vì trên đường truyền Protobuf chỉ gửi số thứ tự chứ không gửi tên trường.
4. **Lỗi và thời gian:**
   - Mỗi lời gọi gRPC từ `Submission.GrpcApi` đặt **deadline 3 giây** (`DateTime.UtcNow.AddSeconds(3)`) và truyền `httpContext.RequestAborted` làm `CancellationToken` để hủy sớm nếu người dùng đóng kết nối.
   - Khi `Grading.GrpcService` tắt hoặc quá hạn (`RpcException`), `Submission.GrpcApi` bắt lỗi và trả **HTTP 503** (`Service Unavailable`) kèm mô tả rõ ràng, không để rơi xuống lỗi 500.
   - Khi thiếu `studentId` hoặc `answerText` trong JSON đầu vào, `Submission.GrpcApi` kiểm tra và trả **HTTP 400** (sửa lỗi `500 ArgumentNullException` của mã mẫu giáo trình khi truyền `null` vào chuỗi Protobuf).
5. **Kết nối & sinh mã:**
   - Tệp hợp đồng `grading.proto` đặt tại `Grading.GrpcService/Protos/grading.proto`.
   - `Submission.GrpcApi` và `Submission.GrpcClient` trỏ đường dẫn tương đối `..\Grading.GrpcService\Protos\grading.proto` để đảm bảo **một nguồn sự thật duy nhất** cho cả hai phía.
   - `Submission.GrpcApi` đọc `"GradingUrl"` (`http://localhost:5101`) từ `appsettings.json`, đăng ký `GrpcChannel` và `GradingService.GradingServiceClient` dạng `Singleton` trong DI để tái sử dụng kết nối HTTP/2.

---

## Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?

- `Grpc.Tools` đọc cùng một tệp `.proto` lúc build (`dotnet build`) và sinh mã C# vào thư mục `obj/`:
  - Với `GrpcServices="Server"` (ở `CalcGrpcService`, `Grading.GrpcService`): sinh các lớp thông điệp và lớp cơ sở `...Base` để lập trình viên kế thừa và `override` phần xử lý nghiệp vụ.
  - Với `GrpcServices="Client"` (ở `CalcGrpcClient`, `Submission.GrpcApi`, `Submission.GrpcClient`): sinh các lớp thông điệp và client stub `...Client` để gọi thủ tục từ xa như gọi hàm cục bộ, đồng thời **không** sinh lớp `Base` phía máy khách.
- Nhờ sinh mã từ cùng một hợp đồng `.proto`, mọi thay đổi về tên thủ tục hoặc kiểu dữ liệu không khớp sẽ lộ ra ngay ở bước biên dịch.

---

## Phân biệt API hướng máy khách và API nội bộ

| Tiêu chí | API hướng máy khách (`Submission.GrpcApi` :5000) | API nội bộ (`Grading.GrpcService` :5101) |
|---|---|---|
| Mục đích | Phục vụ trình duyệt, di động, REST Client | Giao tiếp dịch vụ với dịch vụ sau tường lửa |
| Công nghệ / giao thức | REST qua HTTP/1.1 hoặc HTTP/2 | gRPC qua HTTP/2 |
| Định dạng dữ liệu | JSON (văn bản, dễ đọc và gỡ lỗi) | Protobuf (nhị phân, gọn nhẹ) |
| Hợp đồng | Endpoint REST + DTO | Tệp `.proto` sinh mã kiểm tra lúc biên dịch |
| Hỗ trợ streaming | Hạn chế (cần SSE/SignalR/WebSocket riêng) | Có sẵn (unary, server, client, 2 chiều) |

---

## Số đo thực tế JSON (REST) và Protobuf (gRPC)

Kết quả đo trực tiếp từ `Submission.GrpcClient` (với cùng nội dung bài nộp `submissionId=1001, assignmentId=1, studentId="SV001"`, câu trả lời 60 ký tự):

### 1. Kích thước phần nội dung (1 lần gọi)

| Thành phần | REST / JSON | gRPC / Protobuf (gồm 5 byte khung) | Tỷ lệ |
|---|---:|---:|---:|
| Yêu cầu (Request) | 136 B | 81 B | 59.6% |
| Phản hồi (Reply) | 127 B | 84 B | 66.1% |
| **Tổng nội dung** | **263 B** | **165 B** | **62.7%** |

### 2. Tổng byte truyền trên socket cho 100 lần gọi (BT3, đếm bằng `SocketsHttpHandler.ConnectCallback`)

| Giao thức | Gửi | Nhận | Tổng byte trên socket | Thời gian (cùng máy) |
|---|---:|---:|---:|---:|
| REST (`POST http://localhost:5000/api/grading`) | 27,400 B | 29,000 B | 56,400 B | 30 ms |
| gRPC (`http://localhost:5101`) | 32,390 B | 11,668 B | 44,058 B | 43 ms |
| **Tỷ lệ gRPC / REST** | — | — | **78.1%** | — |

**Giải thích:**
- Với phần payload thuần túy, Protobuf chỉ gửi số thứ tự trường + kiểu/giá trị (không lặp lại tên trường như `"submissionId"`, `"answerText"`), nên nhỏ hơn JSON rõ rệt (~60–63%).
- Khi tính cả byte trên socket qua 100 lần gọi, tỷ lệ chênh lệch thu hẹp còn **78.1%** vì còn chi phí khung HTTP/2, nén HPACK và header giao thức.
- Trên cùng một máy (loopback) với thông điệp nhỏ, thời gian 100 lần gọi của gRPC (43 ms) không nhanh hơn REST HTTP/1.1 (30 ms) do chi phí đóng khung HTTP/2 và hàng đợi đồng bộ từng lần; ưu thế tốc độ của gRPC thể hiện rõ khi qua mạng thật, thông điệp lớn, gọi song song trên một kết nối hoặc dùng streaming.

---

## Bảng phá thử (dự đoán trước — kết quả thật — giải thích)

| Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|---|---|---|---|
| Mở/gửi HTTP/1.1 tới `http://localhost:5200/` (`CalcGrpcService`) | Bị từ chối vì máy chủ chỉ nghe HTTP/2 | Trả HTTP `400 Bad Request` | Kestrel cấu hình `"Protocols": "Http2"` không chấp nhận kết nối HTTP/1.1 từ trình duyệt/PowerShell |
| Tắt `Grading.GrpcService` (:5101) rồi gọi `POST http://localhost:5000/api/submissions` | API biên bắt `RpcException` và trả lỗi 503 | Trả HTTP `503` với `title: "Dich vu cham bai khong phan hoi"`, `detail: "gRPC DeadlineExceeded: "` | Khi dịch vụ nội bộ không phản hồi trong hạn 3s, API bắt `RpcException` và chuyển thành mã `503` rõ ràng |
| Gửi `POST /api/submissions` thiếu trường `answerText` | Trước khi sửa sẽ lỗi `500 ArgumentNullException`; sau khi sửa trả `400` | Trả HTTP `400 Bad Request` | Chuỗi Protobuf không nhận `null`; endpoint REST đã kiểm tra `request.AnswerText is null` trước khi ánh xạ |
| Gọi `Divide(10, 0)` và `Sqrt(-4)` trong `CalcGrpcClient` | Máy chủ ném `RpcException` với `InvalidArgument` | Nhận `InvalidArgument` kèm thông điệp `"Khong the chia cho 0."` / `"So am khong co can bac hai."` | Mã lỗi và thông điệp nghiệp vụ được gRPC truyền nguyên vẹn từ server sang client |
| Gọi `MultiplicationTable(9, 200)` với `deadline: 700 ms` và `Countdown(5)` với `deadline: 2.5 s` | Luồng nhận được các phần tử đầu rồi bị cắt bởi `DeadlineExceeded` | Bảng 9 nhận 4 dòng rồi `DeadlineExceeded`; `Countdown(5)` nhận 3 số (`5, 4, 3`) rồi `DeadlineExceeded` | Deadline lan truyền qua `context.CancellationToken` giúp cả client và server dừng luồng đúng hạn |

---

## Bài tập cuối chương (BT1 – BT4)

- **BT1 (`GetSubmissionHistory`):** Đã cài đặt đúng tên và số thứ tự trường trong `grading.proto` (`/edusubmit.grading.GradingService/GetSubmissionHistory`), lưu lịch sử theo `student_id` trong `GradingStore`, kiểm tra `student_id` rỗng → `InvalidArgument`, và hỗ trợ tra cứu qua cả gRPC lẫn `GET /api/submissions/{studentId}/history`.
- **BT2 (`WatchSubmissions`):** Dùng `Channel<GradeRecord>` trong `GradingStore` để đẩy sự kiện bài mới chấm theo `student_id` về luồng gRPC. **Khác biệt khi gỡ lỗi streaming so với unary:** với unary chỉ cần kiểm tra điểm vào/ra một lần, còn với streaming lỗi có thể xảy ra *giữa chừng* khi luồng đang mở (hủy token, mất kết nối, rò rỉ subscriber nếu quên `finally { Unsubscribe(id); }`), nên cần đặt breakpoint trong vòng `await foreach` và theo dõi log cả hai phía.
- **BT3 (So sánh 100 lần REST vs gRPC):** Đã bổ sung `POST /api/grading` ở `Submission.GrpcApi` và bộ đo `SocketsHttpHandler.ConnectCallback` trong `Submission.GrpcClient` (dùng mã sinh viên `"BENCH"` để bỏ qua ghi log và lưu lịch sử cho công bằng).
- **BT4 (`notification.proto`):** Đã thiết kế tại [notification.proto](file:///c:/Users/ADMIN/Desktop/b5/GrpcSubmissionSystem/src/Grading.GrpcService/Protos/notification.proto) với:
  - `SendNotification` (**unary**): cần xác nhận ngay hệ thống đã tiếp nhận thông báo (`accepted`, `notification_id`).
  - `WatchNotifications` (**server streaming**): máy khách mở kết nối một lần để nhận liên tục các thông báo mới đẩy xuống theo thời gian thực, kèm `enum NotificationKind` có phần tử `0 = NOTIFICATION_KIND_UNSPECIFIED` theo chuẩn `proto3`.

# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

## 1. Cấu trúc thư mục bài làm
- `CalcGrpc/`: Ví dụ gRPC cơ bản chạy ở cổng `5200`:
  - `src/CalcGrpcService`: Máy chủ gRPC cài đặt 4 phép tính Unary (`Add`, `Subtract`, `Multiply`, `Divide`), Server Streaming (`MultiplicationTable`) và 2 thủ tục luyện tập (`Sqrt`, `Countdown`).
  - `src/CalcGrpcClient`: Máy khách console kiểm thử Unary, bắt `RpcException` (`InvalidArgument`, `DeadlineExceeded`, `Cancelled`) và đọc Server Streaming.
- `GrpcSubmissionSystem/`: Hệ thống EduSubmit tách thành 2 dịch vụ gọi nhau qua gRPC:
  - `src/Grading.GrpcService` (cổng `5101`, HTTP/2): Dịch vụ chấm bài nội bộ, cài đặt `GradeSubmission`, **BT1 `GetSubmissionHistory`**, **BT2 `WatchSubmissions`** (server streaming) và hợp đồng thiết kế **BT4 `Protos/notification.proto`**.
  - `src/Submission.GrpcApi` (cổng `5000`, REST): API hướng máy khách, nhận JSON ở `POST /api/submissions`, gọi gRPC sang `5101`, chuyển đổi lỗi sang HTTP `503` khi dịch vụ nội bộ ngừng hoạt động; đồng thời cung cấp `GET /api/submissions/history/{studentId}` và `POST /api/grading` phục vụ benchmark BT3.
  - `src/Submission.GrpcClient`: Máy khách console gọi gRPC trực tiếp, đo kích thước JSON so với Protobuf, kiểm thử BT1, BT2 và benchmark 100 lần gọi (BT3).
- `requests.http`: 8 ca kiểm thử REST trên cổng `5000` (bao gồm các ca lỗi đầu vào, JSON hỏng và ca phá thử tắt dịch vụ chấm `503`).

---

## 2. Hướng dẫn build và chạy

### A. Chạy `CalcGrpc`
```powershell
# Cửa sổ 1 - Máy chủ gRPC (cổng 5200)
cd Bai5/CalcGrpc
dotnet run --project src/CalcGrpcService --urls http://localhost:5200

# Cửa sổ 2 - Máy khách Console
cd Bai5/CalcGrpc
dotnet run --project src/CalcGrpcClient
```

### B. Chạy `GrpcSubmissionSystem` (EduSubmit gRPC)
```powershell
# Cửa sổ 1 - Dịch vụ chấm bài gRPC (cổng 5101)
cd Bai5/GrpcSubmissionSystem
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2 - API nộp bài REST (cổng 5000)
cd Bai5/GrpcSubmissionSystem
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3 - Máy khách gRPC trực tiếp + đo JSON/Protobuf + kiểm thử BT1/BT2/BT3
cd Bai5/GrpcSubmissionSystem
dotnet run --project src/Submission.GrpcClient
```

---

## 3. Năm câu hỏi thiết kế gRPC cho EduSubmit
1. **Ranh giới giao tiếp:** `Submission.GrpcApi` đứng ở biên ngoài nhận yêu cầu REST/JSON từ trình duyệt hoặc công cụ kiểm thử, rồi gọi nội bộ sang `Grading.GrpcService` bằng gRPC. Do sinh viên cần nhận điểm ngay sau khi nộp bài nên lời gọi sử dụng mô hình RPC đồng bộ (chờ kết quả).
2. **Thủ tục (RPC):**
   - `GradeSubmission` (unary): gửi thông tin 1 bài nộp và nhận về 1 kết quả chấm điểm.
   - `GetSubmissionHistory` (unary - BT1): gửi `student_id`, nhận lại danh sách (`repeated GradeRecord`) các bài đã chấm.
   - `WatchSubmissions` (server streaming - BT2): gửi 1 yêu cầu theo dõi theo `student_id`, nhận liên tục từng bản ghi điểm mỗi khi có bài mới được chấm.
3. **Thông điệp và số thứ tự trường:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest` (`student_id = 1`), `HistoryReply` (`student_id = 1`, `repeated GradeRecord records = 2`), `GradeRecord` (`submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`).
4. **Xử lý lỗi và thời gian:** Đặt `deadline` 3 giây cho lời gọi nội bộ và truyền `CancellationToken` của HTTP request xuống gRPC để hủy kịp thời khi người dùng đóng kết nối. Nếu dịch vụ chấm bị tắt (`Unavailable`) hoặc quá hạn (`DeadlineExceeded`), API biên bắt `RpcException` và trả về HTTP `503 Service Unavailable` thay vì lỗi `500` mơ hồ.
5. **Kết nối và quản lý hợp đồng:** `Submission.GrpcApi` đọc địa chỉ dịch vụ chấm từ cấu hình `GradingUrl` trong `appsettings.json` (`http://localhost:5101`) và đăng ký `GrpcChannel` cùng `GradingServiceClient` dạng `Singleton` trong DI. Tệp `grading.proto` được lưu duy nhất tại `Grading.GrpcService/Protos/grading.proto` để hai bên luôn đồng bộ.

---

## 4. Vì sao cần khai báo `GrpcServices="Server"` và `"Client"`?
- Công cụ `Grpc.Tools` biên dịch tệp `.proto` thành mã C# tự động trong thư mục `obj/` ở mỗi lần `dotnet build`.
- Khai báo `GrpcServices="Server"` (ở `Grading.GrpcService`) sinh ra các lớp message và lớp cơ sở `GradingService.GradingServiceBase` để phía máy chủ kế thừa (`override`) và viết logic chấm bài.
- Khai báo `GrpcServices="Client"` (ở `Submission.GrpcApi` và `Submission.GrpcClient`) sinh ra các lớp message và client stub `GradingService.GradingServiceClient` giúp phía gọi thực hiện lời gọi từ xa giống như gọi hàm cục bộ, tự động đóng gói/mở gói Protobuf và gửi qua HTTP/2.

---

## 5. Phân biệt API hướng máy khách (bên ngoài) và API nội bộ (bên trong)
| Tiêu chí | API hướng máy khách (REST / GraphQL) | API nội bộ (gRPC) |
| :--- | :--- | :--- |
| **Đối tượng sử dụng** | Trình duyệt web, ứng dụng di động, đối tác bên ngoài | Các dịch vụ bên trong hệ thống (sau tường lửa) |
| **Giao thức truyền tải** | HTTP/1.1 hoặc HTTP/2 | HTTP/2 (ghép kênh nhiều luồng trên 1 kết nối, nén header) |
| **Định dạng dữ liệu** | JSON dạng văn bản, con người dễ đọc và gỡ lỗi | Protocol Buffers dạng nhị phân, gọn nhẹ |
| **Hợp đồng & kiểm tra kiểu** | OpenAPI/Swagger hoặc SDL; kiểm tra chủ yếu lúc chạy | Tệp `.proto` sinh mã tự động; kiểm tra kiểu ngay lúc biên dịch |
| **Hỗ trợ Streaming** | Hạn chế (phải dùng thêm SSE hoặc WebSocket) | Tích hợp sẵn (Server, Client và Bidirectional streaming) |
| **Mục tiêu ưu tiên** | Dễ khám phá, thân thiện trình duyệt, tương thích ngược | Độ trễ thấp, băng thông gọn, hợp đồng chặt chẽ |

---

## 6. Số đo kích thước JSON (REST) và Protobuf (gRPC)

### A. So sánh kích thước 1 bài nộp (`SV001`, câu trả lời 60 ký tự)
| Thành phần | REST / JSON | gRPC / Protobuf (+5 byte khung gRPC) | Tỷ lệ gRPC / REST |
| :--- | :---: | :---: | :---: |
| Nội dung yêu cầu (Request) | 134 byte | 79 byte | ~59% |
| Nội dung phản hồi (Response) | 127 byte | 84 byte | ~66% |
| **Tổng cộng** | **261 byte** | **163 byte** | **~62%** |

### B. So sánh 100 lần gọi thực tế trên socket (BT3 - `studentId = "BENCH"`)
| Chỉ số đo (100 lần gọi) | REST (`POST /api/grading`) | gRPC (`GradeSubmission`) | Nhận xét |
| :--- | :---: | :---: | :--- |
| Tổng dung lượng trên socket | ~53.5 KB | ~43.5 KB | gRPC bằng ~81% dung lượng REST |
| Thời gian phản hồi (localhost) | ~24–78 ms | ~62–68 ms | Với gói nhỏ trên cùng máy cục bộ, độ trễ tương đương nhau |

**Giải thích nguyên nhân:**
- Ở mức payload (nội dung), Protobuf nhỏ hơn JSON rõ rệt (~59–62%) vì **không gửi tên trường** (`"submissionId"`, `"answerText"`...) lên đường truyền mà chỉ gửi số thứ tự trường (field number) cùng giá trị mã hóa nhị phân.
- Khi đo toàn bộ byte qua socket trên 100 lần gọi, khoảng cách thu hẹp còn ~81% do gRPC có thêm phần khung (frame) và tiêu đề HTTP/2. Lợi thế tốc độ của gRPC thể hiện rõ nhất khi chạy qua mạng thật, thông điệp lớn, gọi song song nhiều luồng hoặc dùng streaming.

---

## 7. Bảng kết quả Phá thử (Break-it)
| Thao tác | Dự đoán (trước khi chạy) | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Mở `http://localhost:5101` trực tiếp bằng trình duyệt | Trình duyệt không đọc được và báo lỗi giao thức | HTTP `400` (`An HTTP/1.x request was sent to an HTTP/2 only endpoint`) | Dịch vụ gRPC nội bộ chỉ nhận HTTP/2, còn trình duyệt gửi yêu cầu HTTP/1.1. |
| Tắt `Grading.GrpcService` rồi gọi `POST /api/submissions` | API biên không kết nối được và trả mã 503 | HTTP `503 Service Unavailable` (`gRPC Unavailable: Error connecting to subchannel`) | Dịch vụ chấm bị tắt, `Submission.GrpcApi` bắt `RpcException` và trả 503 rõ ràng. |
| Xóa khối `"Kestrel"` (`Protocols: Http2`) trong `appsettings.json` của máy chủ | Máy khách gọi sang bị lỗi kết nối giao thức | `RpcException: Internal` (`HTTP_1_1_REQUIRED`) | Chạy `http://` không TLS bắt buộc phải cấu hình ép `Http2` cho Kestrel. |
| Đổi số thứ tự trường trong `.proto` phía máy khách (`a = 2; b = 1`) | Không báo lỗi biên dịch nhưng kết quả tính bị ngược | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` | Đường truyền Protobuf chỉ dựa vào số thứ tự trường (field number), không dựa vào tên trường. |
| Đổi tên trường trong `.proto` phía máy khách (`so_thu_nhat = 1`) | Kết quả vẫn tính đúng | `Subtract(10, 3) = 7`, `Divide(100, 4) = 25` | Tên trường chỉ dùng khi sinh mã C#, không gửi đi trên dây. |
| Gửi JSON thiếu `answerText` (trước khi vá lỗi) | API gặp lỗi `null` khi tạo message Protobuf | Ban đầu trả `500 ArgumentNullException`; **đã sửa** kiểm tra đầu vào trong `Submission.GrpcApi` để trả về `400 Bad Request` | Chuỗi (`string`) trong Protobuf không chấp nhận giá trị `null`. |

---

## 8. Ghi chú các bài tập mở rộng (BT1, BT2, BT3, BT4)
- **BT1 (`GetSubmissionHistory`):** Đã cài đặt đúng tên thủ tục, message và số thứ tự trường trong `grading.proto`; kiểm tra rỗng `student_id` ném `StatusCode.InvalidArgument`.
- **BT2 (`WatchSubmissions` - Server Streaming):** Sử dụng `Channel<GradeRecord>` trong `GradingStore` để đẩy sự kiện ngay khi có bài mới của đúng sinh viên.
  - *Khác biệt khi gỡ lỗi streaming so với unary:* Với unary chỉ cần đặt breakpoint ở đầu/cuối lời gọi; còn với server streaming kết nối mở kéo dài nên phải đặt breakpoint trong vòng lặp `await foreach`, theo dõi log xen kẽ cả hai tiến trình, kiểm tra việc hủy luồng qua `CancellationToken` và lưu ý ngoại lệ có thể phát sinh **giữa luồng** sau khi đã nhận được một số phần tử.
- **BT3 (Benchmark 100 lần):** Đã tích hợp `POST /api/grading` cùng logic chấm và bộ đếm byte ở tầng socket (`SocketsHttpHandler.ConnectCallback`) ngay trong `Submission.GrpcClient`.
- **BT4 (`notification.proto`):** Nằm tại `GrpcSubmissionSystem/src/Grading.GrpcService/Protos/notification.proto`:
  - `SendNotification` dùng **Unary** vì bên gọi cần nhận xác nhận ngay (`accepted`, `notification_id`) cho từng thông báo gửi đi.
  - `WatchNotifications` dùng **Server Streaming** vì bên nhận chỉ cần đăng ký một lần rồi liên tục nhận các thông báo mới đẩy về mà không phải gọi lặp lại (polling).
  - `enum NotificationKind` có giá trị `NOTIFICATION_KIND_UNSPECIFIED = 0` theo chuẩn proto3 để tương thích ngược khi máy khách cũ không truyền trường này.

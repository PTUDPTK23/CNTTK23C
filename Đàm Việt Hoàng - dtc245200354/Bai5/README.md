# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

## 1. Trả lời 3 câu hỏi đầu giờ
1. **Hàm chấm bài `Grade(bai)` chuyển sang một máy khác. Có cách nào để chỗ gọi vẫn chỉ viết một dòng "gọi hàm" như cũ không?**
   * Có, bằng cách dùng RPC (gRPC): chỗ gọi chỉ cần viết `var reply = await gradingClient.GradeSubmissionAsync(req);`.
   * Phần đóng gói dữ liệu (marshalling), gửi qua mạng HTTP/2 và mở gói kết quả đều do `GradingServiceClient` (client stub sinh tự động từ tệp `.proto`) đảm nhận. Tuy nhiên, khác với gọi hàm cục bộ, lời gọi qua mạng có thể hỏng nên phải đặt `deadline`, truyền `CancellationToken` và bắt `RpcException`.
2. **Vì sao trình duyệt của sinh viên KHÔNG gọi thẳng dịch vụ chấm bài, mà phải đi qua API nộp bài?**
   * Dịch vụ chấm `Grading.GrpcService` là API nội bộ, chỉ giao tiếp bằng **HTTP/2 + Protobuf** (trình duyệt mở trực tiếp bằng HTTP/1.1 sẽ nhận lỗi `400`), và không nên để lộ dịch vụ nội bộ ra ngoài tường lửa.
   * `Submission.GrpcApi` (cổng `5000`) đóng vai trò cửa trước (gateway) nhận REST/JSON từ trình duyệt, PowerShell hoặc ứng dụng di động, rồi chuyển tiếp lời gọi gRPC sang `Grading.GrpcService` (cổng `5101`).
3. **Cùng một bài nộp, gửi bằng JSON (REST) và bằng Protobuf (gRPC): bên nào nhỏ hơn, nhỏ hơn khoảng bao nhiêu phần trăm?**
   * **Protobuf nhỏ hơn JSON** vì không gửi tên trường trên dây truyền (chỉ gửi số thứ tự trường và giá trị nhị phân).
   * Kết quả đo thực tế từ `Submission.GrpcClient` cho một yêu cầu bài nộp (câu trả lời 60 ký tự): Protobuf là **79 byte** (gồm 5 byte khung gRPC) so với JSON **134 byte** (khoảng **59%**); tính cả yêu cầu và phản hồi là **163 byte** so với **261 byte** (**62,5%**). Khi gọi 100 lần trên socket thật (tính cả header HTTP/2 và khung), tổng byte gRPC bằng **78,8%** so với REST.

---

## 2. Giải thích thiết kế & Kiến trúc hệ thống

### a. Trả lời 5 câu hỏi thiết kế gRPC (EduSubmit)
1. **Ranh giới**: `Submission.GrpcApi` đứng ở biên ngoài nhận REST/JSON từ người dùng, sau đó gọi nội bộ sang `Grading.GrpcService` qua gRPC. Vì người dùng cần nhận điểm chấm ngay sau khi nộp bài nên dùng lời gọi RPC đồng bộ (`await`).
2. **Thủ tục**:
   * `GradeSubmission` (unary): nhận bài nộp và trả về kết quả chấm.
   * `GetSubmissionHistory` (unary — BT1): lấy lịch sử các bài đã chấm theo `student_id`.
   * `WatchSubmissions` (server streaming — BT2): đăng ký theo dõi theo `student_id`, nhận luồng các bài mới được chấm theo thời gian thực.
3. **Thông điệp**:
   * `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   * `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   * `HistoryRequest` (`student_id = 1`), `HistoryReply` (`student_id = 1`, `repeated GradeRecord records = 2`), `WatchRequest` (`student_id = 1`), `GradeRecord` (`submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`).
4. **Lỗi và thời gian**: Mọi lời gọi từ `Submission.GrpcApi` xuống `Grading.GrpcService` đều đặt `deadline` **3 giây** và truyền `HttpContext.RequestAborted`. Khi dịch vụ chấm tắt, quá hạn hoặc ném `RpcException`, API biên bắt lỗi và trả HTTP **503 Service Unavailable** thay vì để lọt `500`. Đồng thời xử lý lỗi thiếu `answerText` bằng `request.AnswerText ?? ""` để tránh `ArgumentNullException` ở Protobuf.
5. **Kết nối**: Hợp đồng `grading.proto` đặt duy nhất tại `Grading.GrpcService/Protos/grading.proto`. `Submission.GrpcApi` đọc `"GradingUrl"` (`http://localhost:5101`) từ `appsettings.json`, đăng ký `GrpcChannel` và `GradingServiceClient` dạng `Singleton` trong DI để tái sử dụng một kết nối HTTP/2.

### b. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?
* `Grading.GrpcService.csproj` khai báo `GrpcServices="Server"` để `Grpc.Tools` sinh các lớp message và lớp cơ sở `GradingService.GradingServiceBase` cho máy chủ kế thừa và `override`.
* `Submission.GrpcApi.csproj` và `Submission.GrpcClient.csproj` khai báo `GrpcServices="Client"` trỏ chung về `..\Grading.GrpcService\Protos\grading.proto` để sinh lớp message và `GradingService.GradingServiceClient` dùng để gọi dịch vụ. Cả hai phía dùng chung một tệp `.proto` nên lệch hợp đồng sẽ lộ ngay lúc biên dịch.

### c. Phân biệt API hướng máy khách (bên ngoài) và API nội bộ (bên trong)
* **API hướng máy khách (`Submission.GrpcApi` — REST/JSON, cổng `5000`)**: phục vụ trình duyệt, di động, `requests.http`. Dữ liệu JSON dạng văn bản dễ đọc, dễ kiểm thử và ưu tiên tính tương thích ngược.
* **API nội bộ (`Grading.GrpcService` — gRPC/Protobuf + HTTP/2, cổng `5101`)**: dùng cho các dịch vụ bên trong gọi nhau. Protobuf nhị phân gọn nhẹ, kiểm tra kiểu chặt chẽ lúc biên dịch, hỗ trợ multiplexing nhiều luồng trên 1 kết nối và có sẵn streaming.

---

## 3. Kết quả chạy thực hành

### Phần 1: `CalcGrpc`
* **Bước 1 — Tạo solution, cài gói gRPC và `.gitignore`**:
  ![Bước 1 cài gói](anh/calc-b1-cai-goi.jpg)
* **Bước 2 — Viết hợp đồng `calculator.proto` (Unary + Server Streaming)**:
  ![Bước 2 calculator.proto](anh/calc-b2-proto.jpg)
* **Bước 3 — Khai báo `<Protobuf>` Server/Client, build và kiểm tra mã sinh trong `obj/` (`Calculator.cs`, `CalculatorGrpc.cs`)**:
  ![Bước 3 sinh mã từ proto](anh/calc-b3-sinh-ma.jpg)
* **Bước 4 — Hiện thực `CalculatorService` kế thừa `CalculatorBase` và build kiểm tra**:
  ![Bước 4 CalculatorService](anh/calc-b4-service.jpg)
* **Bước 5 — Cấu hình `Program.cs` (`AddGrpc`/`MapGrpcService`) và ép `Protocols: Http2` trong `appsettings.json`**:
  ![Bước 5 cấu hình HTTP/2](anh/calc-b5-http2.jpg)
* **Bước 6 — Máy khách gọi Unary (`Add`, `Multiply`)**:
  ![Bước 6 gọi Unary](anh/calc-b6-unary.jpg)
* **Bước 7 — Kiểm tra 3 cơ chế chống treo (`InvalidArgument`, `DeadlineExceeded`, `Cancelled`)**:
  ![Bước 7 lỗi deadline cancel](anh/calc-b7-loi-deadline-cancel.jpg)
* **Bước 8 & tổng hợp — Server Streaming (`MultiplicationTable` bảng 7 và bảng 9 với deadline 700 ms)**:
  ![Bước 8 server streaming](anh/calc-b8-streaming.jpg)
  ![Chạy đầy đủ CalcGrpcClient](anh/calc-b9-tong-hop.jpg)
* **Luyện tập mở rộng (trang 45–46 — `Sqrt` và `Countdown`)**:
  ```text
  Luyen tap Bai A: Sqrt
  Sqrt(16) = 4
  Sqrt(-4) -> Loi RPC: InvalidArgument - So am khong co can bac hai.

  Luyen tap Bai B: Countdown(5), deadline 2.5s
  tick: 5
  tick: 4
  tick: 3
  -> Loi RPC: DeadlineExceeded
  ```

### Phần 2: EduSubmit gRPC (`GrpcSubmissionSystem`)
* **Bước 1 — Tạo solution 3 project (`Grading.GrpcService`, `Submission.GrpcApi`, `Submission.GrpcClient`) và cài gói NuGet**:
  ![E1 tạo solution](anh/edu-e1-solution.jpg)
* **Bước 2 — Viết hợp đồng `grading.proto` và khai báo `<Protobuf>` Server/Client**:
  ![E2 grading.proto](anh/edu-e2-proto.jpg)
* **Bước 3 — Khởi chạy `Grading.GrpcService` ở cổng `5101` (HTTP/2) và thử mở bằng trình duyệt (nhận lỗi `400 HTTP/2 only`)**:
  ![E3 GradingService 5101](anh/edu-e3-grading-5101.jpg)
  ![E3 mở 5101 bằng trình duyệt](anh/edu-e3-trinh-duyet-5101.jpg)
* **Bước 4 — Khởi chạy `Submission.GrpcApi` ở cổng `5000` và kiểm tra `GET /`**:
  ![E4 chạy Submission.GrpcApi](anh/edu-e4-api-5000.jpg)
  ![E4 GET cổng 5000](anh/edu-e4-get-root.jpg)
* **Bước 5 & 6 — Build `Submission.GrpcApi`, xử lý lỗi lúc chưa map dịch vụ chấm và hoàn thiện luồng `POST /api/submissions` → gRPC**:
  ![E5 build Submission.GrpcApi](anh/edu-e5-build-api.jpg)
  ![E5 thử gọi khi dịch vụ chấm chưa map gRPC](anh/edu-e5-loi-truoc-khi-sua.jpg)
  *(Sau khi bổ sung `AddGrpc()` / `MapGrpcService<GradingService>()` trong `Grading.GrpcService/Program.cs` và sửa thiếu `answerText` bằng `request.AnswerText ?? ""`, kết quả chạy thật đạt `200 OK`)*:
  ```text
  POST http://localhost:5000/api/submissions (normal):
  {"submissionId":1001,"score":8,"feedback":"Bai nop co cau tra loi ro rang, du thong tin chinh.","grader":"Grading.GrpcService"}

  POST http://localhost:5000/api/submissions (missing answerText):
  {"submissionId":1003,"score":3,"feedback":"Bai nop can bo sung lap luan va vi du cu the hon.","grader":"Grading.GrpcService"}
  ```
* **Bước 7 & BT1–BT3 — Kết quả chạy `Submission.GrpcClient` (đo JSON vs Protobuf và 100 lần gọi qua socket thật)**:

| Phép đo | REST / JSON | gRPC / Protobuf | Tỷ lệ gRPC / REST | Ghi chú |
| :--- | ---: | ---: | ---: | :--- |
| Nội dung 1 yêu cầu (`GradeSubmissionRequest`) | 134 B | 79 B | **59,0%** | Protobuf bỏ tên trường, +5 B khung gRPC |
| Nội dung 1 phản hồi (`GradeSubmissionReply`) | 127 B | 84 B | **66,1%** | Protobuf bỏ tên trường, +5 B khung gRPC |
| Tổng 1 lượt (yêu cầu + phản hồi) | 261 B | 163 B | **62,5%** | Chênh lệch rõ ở phần payload |
| 100 lần gọi qua socket thật (BT3, `BENCH`) | 55 900 B (37 ms) | 44 058 B (46 ms) | **78,8%** | Header HTTP/2 làm khoảng cách hẹp lại; trên cùng máy localhost gói nhỏ gRPC không nhanh hơn REST |

---

## 4. Bảng kết quả phá thử (`CalcGrpc` & `EduSubmit gRPC`)

| STT | Tình huống phá thử | Dự đoán | Kết quả chạy thật | Giải thích |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Đổi số thứ tự trường phía client trong `CalcGrpc`: `a = 2; b = 1` (tráo vị trí với server `a = 1; b = 2`) | Kết quả phép trừ và chia bị đảo ngược | Không báo lỗi; `Subtract(10, 3) = -7`, `Divide(100, 4) = 0,04` | Trên dây Protobuf chỉ truyền số thứ tự trường chứ không truyền tên trường nên sai ngầm dữ liệu. |
| 2 | Mở `http://localhost:5200` hoặc `5101` bằng trình duyệt | Trình duyệt không gọi được dịch vụ gRPC | Trả về `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | Trình duyệt gửi HTTP/1.1 khi không TLS, còn dịch vụ gRPC chỉ nhận HTTP/2. |
| 3 | Tắt máy chủ `CalcGrpcService` rồi chạy `CalcGrpcClient` | Client không kết nối được và ném `RpcException` | `StatusCode="Unavailable"`, `Detail="Error connecting to subchannel."` | Không có tiến trình lắng nghe ở cổng `5200`. |
| 4 | Gọi `POST /api/submissions` khi `Grading.GrpcService` chưa map gRPC hoặc bị tắt | API biên bắt lỗi gRPC và trả về HTTP `503` | Trả HTTP `503 Server Unavailable` (`gRPC Unimplemented` khi chưa map; `gRPC Unavailable` khi tắt dịch vụ) | `Submission.GrpcApi` bắt `RpcException` và chuyển thành `503` rõ ràng thay vì `500`. |
| 5 | Gửi JSON thiếu `answerText` tới `POST /api/submissions` | Trước khi sửa: lỗi `500` do chuỗi `null`; sau khi sửa: trả `200` | Trước khi sửa: `500 ArgumentNullException`; sau khi sửa `request.AnswerText ?? ""`: `200 OK` (`score = 3`) | Chuỗi trong Protobuf3 không nhận `null`; đã xử lý mặc định chuỗi rỗng ở API biên. |
| 6 | Xóa cấu hình `"Protocols": "Http2"` trong `appsettings.json` của dịch vụ gRPC | Lỗi giao thức khi chạy `http://` không TLS | `StatusCode.Internal` (`HTTP_1_1_REQUIRED`) — API trả `503` | Kestrel không TLS mặc định từ chối HTTP/2 nếu không khai báo ép dùng `Http2`. |

Minh chứng ảnh phá thử:

* Mở trình duyệt vào cổng HTTP/2 (`5200`):
  ![Phá thử mở trình duyệt 5200](anh/calc-phathu-trinh-duyet-400.jpg)
* Tắt máy chủ `CalcGrpcService` rồi chạy client:
  ![Phá thử tắt máy chủ](anh/calc-phathu-tat-may-chu.jpg)
* Tráo số thứ tự trường `a = 2; b = 1` trong `calculator.proto` phía client:
  ![Phá thử đổi số thứ tự](anh/calc-phathu-doi-so-thu-tu.jpg)

---

## 5. Ghi chú Bài tập cuối chương (BT1 – BT4)
* **BT1 (`GetSubmissionHistory`)**: Lưu các bài đã chấm vào `SubmissionStore` (trừ mã `"BENCH"`), trả về `HistoryReply` đúng tên và số thứ tự trường của `GradeRecord`; `student_id` rỗng ném `StatusCode.InvalidArgument`.
* **BT2 (`WatchSubmissions`)**: Dùng `Channel<GradeRecord>` đẩy theo thời gian thực các bài vừa chấm đúng `student_id` đang theo dõi.
  * *Khác biệt khi gỡ lỗi streaming so với unary*: lời gọi unary chỉ có 1 request–response rồi kết thúc, còn streaming giữ kết nối mở lâu dài và dữ liệu về từng phần theo thời gian; lỗi (`DeadlineExceeded`, `Cancelled`) có thể xảy ra **giữa luồng**. Khi debug cần đặt breakpoint trong vòng `await foreach`, xem log cả hai phía và hủy đăng ký trong khối `finally`.
* **BT3 (So sánh 100 lần REST vs gRPC)**: Dùng `SocketsHttpHandler.ConnectCallback` bọc `NetworkStream` đo byte thật trên socket cho `POST :5102/api/grading` (HTTP/1.1) và `:5101` (HTTP/2).
* **BT4 (`Grading.GrpcService/Protos/notification.proto`)**: Thiết kế `SendNotification` kiểu **unary** (vì bên gửi cần biết chắc thông báo đã được tiếp nhận) và `WatchNotifications` kiểu **server streaming** (client mở một lần để nhận nhiều thông báo mới); `enum NotificationKind` đặt giá trị `0 = NOTIFICATION_KIND_UNSPECIFIED` theo chuẩn `proto3`.

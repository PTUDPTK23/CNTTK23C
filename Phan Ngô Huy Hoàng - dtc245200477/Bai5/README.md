# BÀI 5: GIAO TIẾP GIỮA CÁC DỊCH VỤ VỚI gRPC

- **Họ và tên:** Phan Ngô Huy Hoàng
- **Mã sinh viên:** `dtc245200477`
- **Lớp:** CNTT K23C – Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Môn học:** Phát triển ứng dụng phân tán
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## 1. Cấu trúc thư mục

```text
Phan Ngô Huy Hoàng - dtc245200477/
└── Bai5/
    ├── README.md                          # Thiết kế, giải thích kỹ thuật, bảng số đo, bảng phá thử & minh chứng
    ├── anh/                               # Thư mục lưu ảnh chụp màn hình terminal & requests.http
    ├── CalcGrpc/                          # Phần 2: Máy chủ & máy khách gRPC (cổng 5200)
    │   ├── CalcGrpc.slnx
    │   ├── .gitignore
    │   └── src/
    │       ├── CalcGrpcService/           # Protos/calculator.proto, Services/CalculatorService.cs, Program.cs, appsettings.json
    │       └── CalcGrpcClient/            # Program.cs (4 phép toán, lỗi, deadline, hủy, server streaming)
    └── GrpcSubmissionSystem/              # Phần 3: EduSubmit gRPC (cổng 5000 REST -> 5101 gRPC)
        ├── GrpcSubmissionSystem.slnx
        ├── .gitignore
        ├── requests.http                  # 9 ca kiểm thử REST Client ở cổng 5000
        └── src/
            ├── Grading.GrpcService/       # Protos/grading.proto, Services/GradingService.cs, GradeHistoryStore.cs (BT1)
            ├── Submission.GrpcApi/        # Cổng REST 5000 gọi gRPC 5101 (DI GrpcChannel, deadline 3s, 503 khi lỗi)
            └── Submission.GrpcClient/     # Gọi gRPC trực tiếp, đo JSON vs Protobuf, kiểm thử BT1 GetSubmissionHistory
```

---

## 2. Giải thích & Thiết kế (Tiêu chí 3)

### 2.1. 5 câu hỏi thiết kế gRPC cho EduSubmit (Slide 28 & 50)

1. **Ranh giới (Ai gọi ai? Nội bộ hay bên ngoài? Có cần chờ kết quả?):**
   - Máy khách bên ngoài (trình duyệt, REST Client, PowerShell) chỉ gọi **REST/JSON** tới `Submission.GrpcApi` (cổng `5000`).
   - `Submission.GrpcApi` đóng vai trò cổng biên (gateway), gọi nội bộ bằng **gRPC/Protobuf** tới `Grading.GrpcService` (cổng `5101`).
   - Vì API nộp bài cần điểm chấm ngay để trả về cho sinh viên nên dùng **RPC đồng bộ** (`await`).
2. **Thủ tục (Tên `rpc` và kiểu gọi):**
   - `rpc GradeSubmission (GradeSubmissionRequest) returns (GradeSubmissionReply);` — kiểu **Unary** (1 yêu cầu $\rightarrow$ 1 phản hồi).
   - **BT1 (bắt buộc):** `rpc GetSubmissionHistory (HistoryRequest) returns (HistoryReply);` — kiểu **Unary**, trả danh sách bài đã chấm (`repeated GradeRecord`).
3. **Thông điệp (`message` và số thứ tự trường):**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest`: `student_id = 1`.
   - `HistoryReply`: `student_id = 1`, `records = 2` (`repeated GradeRecord`).
   - `GradeRecord`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`.
4. **Lỗi và thời gian (`StatusCode`, `Deadline`, `CancellationToken`):**
   - Đặt `deadline: DateTime.UtcNow.AddSeconds(3)` và truyền `cancellationToken: httpContext.RequestAborted` cho lời gọi gRPC từ `Submission.GrpcApi`.
   - Nếu `Grading.GrpcService` tắt hoặc quá hạn (`RpcException`), `Submission.GrpcApi` bắt lỗi và trả **HTTP `503 Service Unavailable`** thay vì để văng `500`.
   - Với `GetSubmissionHistory`, nếu `student_id` rỗng thì dịch vụ chấm ném `RpcException(StatusCode.InvalidArgument, "Thieu student_id.")`.
   - **Sửa lỗi thiếu `answerText` (Slide 59):** Code gốc giáo trình bị `500 ArgumentNullException` khi JSON thiếu `answerText` (vì chuỗi Protobuf không nhận `null`). Đã sửa trong `Submission.GrpcApi` để kiểm tra `request.AnswerText is null` và trả về `400 Bad Request` rõ ràng.
5. **Kết nối (Địa chỉ, nơi giữ `.proto`, Server/Client):**
   - `Grading.GrpcService` giữ tệp hợp đồng duy nhất `Protos/grading.proto` và nghe `HTTP/2` không TLS tại `http://localhost:5101`.
   - `Submission.GrpcApi` và `Submission.GrpcClient` cùng trỏ tới `..\Grading.GrpcService\Protos\grading.proto` với `GrpcServices="Client"`.
   - `Submission.GrpcApi` đọc `"GradingUrl"` từ `appsettings.json` (`http://localhost:5101`) và đăng ký `GrpcChannel` + `GradingService.GradingServiceClient` dạng `Singleton` trong DI.

---

### 2.2. Vì sao dùng `GrpcServices="Server"` và `GrpcServices="Client"`?

- Một tệp `.proto` duy nhất đóng vai trò **hợp đồng chung** cho cả hai phía. Khi `dotnet build`, công cụ `Grpc.Tools` (`protoc` + plugin C#) tự sinh mã vào thư mục `obj/` (không sửa tay, không commit):
  - **`GrpcServices="Server"`** (ở `CalcGrpcService`, `Grading.GrpcService`): sinh các lớp `message` và lớp cơ sở trừu tượng `*.Base` (`Calculator.CalculatorBase`, `GradingService.GradingServiceBase`) để máy chủ **kế thừa và `override`** các thủ tục. Nếu đổi tên `rpc` trong `.proto` mà quên sửa code dịch vụ, trình biên dịch báo lỗi ngay lúc build (`CS0115: no suitable method found to override`).
  - **`GrpcServices="Client"`** (ở `CalcGrpcClient`, `Submission.GrpcApi`, `Submission.GrpcClient`): sinh các lớp `message` và lớp đại diện `*.Client` (`Calculator.CalculatorClient`, `GradingService.GradingServiceClient`) để máy khách **tạo đối tượng từ `GrpcChannel` và gọi hàm**, không làm lộ `*.Base` ở phía máy khách.

---

### 2.3. So sánh API hướng máy khách (bên ngoài) và API nội bộ (bên trong)

| Tiêu chí | API hướng máy khách (REST / GraphQL) | API nội bộ (gRPC) |
|:---|:---|:---|
| **Vị trí trong EduSubmit** | Cổng biên `Submission.GrpcApi` (cổng `5000`) | Giữa `Submission.GrpcApi` $\rightarrow$ `Grading.GrpcService` (cổng `5101`) |
| **Đối tượng gọi** | Trình duyệt, ứng dụng di động, PowerShell, REST Client | Dịch vụ nội bộ sau tường lửa |
| **Định dạng & Giao thức** | JSON văn bản trên HTTP/1.1 hoặc HTTP/2 | Protobuf nhị phân trên **HTTP/2 bắt buộc** |
| **Hợp đồng** | OpenAPI / SDL | Tệp `.proto` sinh mã kiểm tra kiểu lúc biên dịch |
| **Ưu tiên** | Dễ đọc, dễ gỡ lỗi từ trình duyệt/REST Client, tương thích ngược | Nhanh, gọn, kiểu dữ liệu chặt, hỗ trợ streaming |

---

### 2.4. Bảng số đo kích thước gói tin: JSON vs Protobuf

Đo trực tiếp bằng `Submission.GrpcClient` cho cùng một bài nộp (`submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`, `answerText = "gRPC dung hop dong .proto de tao client stub va server stub."`):

| Thành phần | JSON (REST) | Protobuf (gRPC, gồm 5 byte khung) | Tỉ lệ Protobuf / JSON |
|:---|---:|---:|---:|
| **Yêu cầu (`GradeSubmissionRequest`)** | `134 B` | `79 B` (`74 B` payload + `5 B` khung) | **59%** |
| **Phản hồi (`GradeSubmissionReply`)** | `127 B` | `84 B` | **66%** |
| **Tổng cộng (1 cặp gọi)** | `261 B` | `163 B` | **62%** |

**Giải thích:** Protobuf **không gửi tên trường** (`"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`) qua mạng mà chỉ gửi **số thứ tự trường + kiểu dây + giá trị nhị phân** (ví dụ `08 E9 07` cho `submission_id = 1001`). Nhờ bỏ phần tên trường lặp đi lặp lại trong JSON, gói tin yêu cầu giảm ~41% kích thước nội dung.

---

## 3. Bảng phá thử (Tiêu chí 4)

| STT | Thao tác phá thử | Dự đoán trước khi chạy | Kết quả thật quan sát được | Giải thích |
|:---:|:---|:---|:---|:---|
| **1** | Tắt `Grading.GrpcService` (cổng `5101`) rồi gửi `POST /api/submissions` qua cổng `5000` | API biên bắt `RpcException` và trả về HTTP `503` | Trả về **`503 Service Unavailable`** với thông báo `gRPC Unavailable: Error connecting to subchannel.` | Dịch vụ nội bộ chết, `Submission.GrpcApi` không kết nối được subchannel và chuyển mã lỗi gRPC `Unavailable` thành HTTP `503`. |
| **2** | Mở `http://localhost:5101` hoặc `http://localhost:5200` bằng trình duyệt (HTTP/1.1) | Trình duyệt không nói được HTTP/2 + Protobuf nên bị từ chối | Nhận **`400 Bad Request`**: `An HTTP/1.x request was sent to an HTTP/2 only endpoint.` | Máy chủ gRPC chỉ lắng nghe HTTP/2; trình duyệt mặc định gửi HTTP/1.1 tới địa chỉ `http://` không TLS. |
| **3** | Xóa khối `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }` trong `appsettings.json` | Máy khách gRPC kết nối không TLS sẽ lỗi giao thức | Máy khách nhận `RpcException`: `Internal` / `HTTP_1_1_REQUIRED` | Khi chạy `http://` không TLS, Kestrel mặc định dùng HTTP/1.1 nên phải ép `"Protocols": "Http2"`. |
| **4** | Gửi JSON thiếu trường `answerText` tới `POST /api/submissions` | Nếu không kiểm tra `null` ở API biên, chuỗi Protobuf sẽ báo lỗi | Code gốc bị **`500 ArgumentNullException`**; sau khi sửa kiểm tra `null` trả về **`400 Bad Request`** | Chuỗi `string` trong Protobuf không chấp nhận giá trị `null`. API biên cần xác thực dữ liệu đầu vào trước khi tạo `GradeSubmissionRequest`. |
| **5** | Đổi số thứ tự trường ở `.proto` phía máy khách (`a = 2; b = 1` trong `CalcRequest`) | Không báo lỗi biên dịch nhưng kết quả `Subtract`/`Divide` bị đảo ngược | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` | Tên trường không đi trên dây, chỉ có số thứ tự trường đi trên dây; đổi số làm hai bên đọc nhầm giá trị của nhau một cách im lặng. |

---

## 4. Minh chứng kết quả chạy (Ảnh chụp màn hình)

### 4.1. Phần 2 – `CalcGrpcService` (Máy chủ gRPC cổng `5200` · Câu hỏi ② ④ ⑤)
- **Kết quả của phần nào:** Phần 2 – Bước 4, 5, 8 (`src/CalcGrpcService`).
- **Nội dung hiển thị:** Máy chủ ghi nhận ngoại lệ `InvalidArgument` khi chia cho `0`, đẩy lần lượt 10 dòng bảng cửu chương `7` (`[Server] da gui dong 1..10`) và tự hủy luồng bảng cửu chương `9` sau 4 dòng (`Service method 'MultiplicationTable' canceled`) khi phía máy khách hết `deadline` 700 ms.

![CalcGrpcService](anh/calc-service.jpg)

---

### 4.2. Phần 2 – `CalcGrpcClient` (Máy khách gRPC · Câu hỏi ① ② ④)
- **Kết quả của phần nào:** Phần 2 – Bước 6, 7, 8 (`src/CalcGrpcClient`).
- **Nội dung hiển thị:** Máy khách nhận mã lỗi `Cancelled` khi hủy bằng `CancellationToken`, nhận đủ 10 dòng server streaming bảng cửu chương `7`, và nhận `DeadlineExceeded sau 4 dong` ở bảng cửu chương `9` (mỗi dòng trễ 200 ms, `deadline` 700 ms).

![CalcGrpcClient](anh/calc-client.jpg)

---

### 4.3. Phần 3 – `Grading.GrpcService` (Dịch vụ chấm nội bộ cổng `5101` · Câu hỏi ② ⑤)
- **Kết quả của phần nào:** Phần 3 – Bước E3 (`src/Grading.GrpcService`).
- **Nội dung hiển thị:** Dịch vụ chấm bài gRPC khởi động thành công và lắng nghe HTTP/2 tại `http://localhost:5101`.

![Grading.GrpcService](anh/edusubmit-grading-service.jpg)

---

### 4.4. Phần 3 – `Submission.GrpcApi` (Cổng REST/JSON biên ngoài cổng `5000` · Câu hỏi ① ⑤)
- **Kết quả của phần nào:** Phần 3 – Bước E4, E5 (`src/Submission.GrpcApi`).
- **Nội dung hiển thị:** Cổng API hướng máy khách khởi động thành công tại `http://localhost:5000`, sẵn sàng nhận REST `POST /api/submissions` và chuyển tiếp gRPC sang `http://localhost:5101`.

![Submission.GrpcApi](anh/edusubmit-api.jpg)

---

### 4.5. Phần 3 – `Submission.GrpcClient` (Gọi gRPC trực tiếp & Đo kích thước JSON vs Protobuf · Câu hỏi ③)
- **Kết quả của phần nào:** Phần 3 – Bước E7 (`src/Submission.GrpcClient`).
- **Nội dung hiển thị:** Gọi trực tiếp `GradeSubmission` tới `http://localhost:5101` trả về `SubmissionId = 1001`, `Score = 8`, `Grader = Grading.GrpcService`; đo kích thước gói tin cho thấy **Yêu cầu: JSON 134 B vs Protobuf 79 B (59%)**, **Phản hồi: JSON 127 B vs Protobuf 84 B (66%)**, **Tổng: JSON 261 B vs Protobuf 163 B (62%)**, kèm chuỗi byte Protobuf dạng hex.

![Submission.GrpcClient](anh/edusubmit-client.jpg)

---

### 4.6. Phần 3 – BT1 `GetSubmissionHistory` (Lịch sử chấm bài & kiểm tra `InvalidArgument` · Câu hỏi ② ④)
- **Kết quả của phần nào:** Bài tập cuối chương **BT1 (bắt buộc)** trong `GradingService` và `Submission.GrpcClient` (Bước E8).
- **Nội dung hiển thị:** Gọi `GetSubmissionHistory("SV001")` trả về danh sách `repeated GradeRecord` gồm 3 bản ghi đã chấm (`8 diem`); gọi `GetSubmissionHistory("")` với `student_id` rỗng bị máy chủ từ chối bằng `InvalidArgument: Thieu student_id.`.

![BT1 GetSubmissionHistory](anh/edusubmit-bt1-history.jpg)

---

### 4.7. Phần 3 – `requests.http` ca hợp lệ `POST /api/submissions` (`200 OK` · Câu hỏi ①)
- **Kết quả của phần nào:** Tiêu chí 2 (`requests.http` – ca #4 gửi bài có `answerText: "ok"` ở cổng REST `5000`).
- **Nội dung hiển thị:** `Submission.GrpcApi` nhận JSON, chuyển sang Protobuf gọi `Grading.GrpcService` chấm và trả về `HTTP/1.1 200 OK` với `submissionId: 1002`, `score: 3`, `grader: "Grading.GrpcService"`.

![requests.http 200 OK](anh/edusubmit-requests-ok.jpg)

---

### 4.8. Phần 3 – `requests.http` ca thiếu `answerText` (`400 Bad Request` · Câu hỏi ④ & Sửa lỗi Slide 59)
- **Kết quả của phần nào:** Tiêu chí 2 (`requests.http` – ca #5 gửi JSON thiếu trường `answerText`) và sửa lỗi `500 ArgumentNullException` của code giáo trình.
- **Nội dung hiển thị:** API biên kiểm tra đầu vào hợp lệ trước khi tạo `GradeSubmissionRequest`, trả về `HTTP/1.1 400 Bad Request` với `{ "error": "Thieu studentId hoac answerText." }`.

![requests.http 400 Bad Request](anh/edusubmit-requests-400.jpg)

---

### 4.9. Phần 3 – Phá thử tắt `Grading.GrpcService` (`503 Service Unavailable` · Câu hỏi ④)
- **Kết quả của phần nào:** Tiêu chí 4 – Bảng phá thử ca #1 & `requests.http` ca #9 (tắt `Grading.GrpcService` ở cổng `5101` rồi gửi bài qua cổng REST `5000`).
- **Nội dung hiển thị:** Terminal dưới hiển thị dịch vụ chấm đã tắt (`Application is shutting down...`); `Submission.GrpcApi` bắt `RpcException` và trả về `HTTP/1.1 503 Service Unavailable` với `"detail": "gRPC Unavailable: Error connecting to subchannel."`.

![Pha thu 503 Service Unavailable](anh/edusubmit-phathu-503.jpg)

# Phần 3: Hệ thống nộp và chấm bài EduSubmit gRPC (`GrpcSubmissionSystem`)

- **Họ và tên:** Cấn Văn Thái
- **Mã sinh viên:** DTC245200867
- **Lớp:** CNTTK23C — Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Công nghệ sử dụng:** .NET 10.0, ASP.NET Core gRPC, Google.Protobuf, Kestrel HTTP/2

---

## 1. Kiến trúc hệ thống

```text
GrpcSubmissionSystem/
├── images/                     # Ảnh minh chứng chạy thực tế (buoc1.png -> buoc8.png)
├── src/
│   ├── Grading.GrpcService/    # Dịch vụ chấm điểm nội bộ gRPC (cổng 5101, kèm BT1)
│   ├── Submission.GrpcApi/     # Cổng biên ngoài REST API JSON -> gRPC (cổng 5000)
│   └── Submission.GrpcClient/  # Client gọi trực tiếp gRPC, đo byte & kiểm thử BT1
├── GrpcSubmissionSystem.slnx
├── requests.http               # Bộ 7 kịch bản kiểm thử REST cổng 5000
└── README.md
```

---

## 2. Trả lời 5 câu hỏi thiết kế gRPC

1. **Ranh giới dịch vụ:** `Submission.GrpcApi` (cổng `5000`) đứng ở biên ngoài tiếp nhận yêu cầu REST/JSON từ người dùng, sau đó gọi đồng bộ nội bộ sang `Grading.GrpcService` (cổng `5101`) bằng gRPC để nhận điểm và phản hồi ngay.
2. **Thủ tục RPC:**
   - `GradeSubmission (GradeSubmissionRequest) returns (GradeSubmissionReply)` — Unary RPC chấm điểm một bài nộp.
   - `GetSubmissionHistory (HistoryRequest) returns (HistoryReply)` — Unary RPC tra cứu danh sách bài đã chấm của một sinh viên (BT1).
3. **Thông điệp và số thứ tự trường:**
   - `GradeSubmissionRequest`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`.
   - `GradeSubmissionReply`: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
   - `HistoryRequest`: `student_id = 1`; `GradeRecord`: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `score = 4`, `feedback = 5`, `graded_at = 6`; `HistoryReply`: `student_id = 1`, `records = 2`.
4. **Xử lý lỗi và thời gian chờ:** Đặt `deadline: 3 giây` cho cuộc gọi gRPC từ API biên. Nếu dịch vụ chấm tắt (`Unavailable`) hoặc quá hạn (`DeadlineExceeded`), `Submission.GrpcApi` bắt `RpcException` và trả về HTTP `503 Service Unavailable` thay vì để sập thành lỗi `500`. Nếu thiếu `answerText`, API biên chặn ngay và trả về HTTP `400 Bad Request`.
5. **Quản lý kết nối và hợp đồng:** `Submission.GrpcApi` đăng ký `GrpcChannel` và `GradingServiceClient` dạng `Singleton` trong DI container trỏ tới cấu hình `GradingUrl` (`http://localhost:5101`). Tệp `grading.proto` đặt duy nhất tại `Grading.GrpcService/Protos/` và liên kết sang hai project Client.

---

## 3. API ngoài/trong và vai trò `Server` / `Client`

- **API ngoài (REST/JSON) vs API trong (gRPC/Protobuf):** Các trình duyệt và công cụ HTTP thông thường giao tiếp qua HTTP/1.1 và JSON nên không gọi trực tiếp vào dịch vụ gRPC (`HTTP/2 only`). `Submission.GrpcApi` đóng vai trò cổng chuyển đổi ở biên ngoài: nhận JSON dễ đọc từ Client, kiểm tra dữ liệu đầu vào rồi gọi gRPC nhị phân hiệu năng cao ở bên trong.
- **Vai trò `GrpcServices="Server"` và `GrpcServices="Client"`:** Từ cùng một tệp `grading.proto`, công cụ `Grpc.Tools` sinh mã khác nhau cho từng vai trò:
  - `Grading.GrpcService` dùng `GrpcServices="Server"` để sinh lớp trừu tượng `GradingService.GradingServiceBase`, từ đó lớp `GradingService` kế thừa và cài đặt logic chấm điểm.
  - `Submission.GrpcApi` và `Submission.GrpcClient` dùng `GrpcServices="Client"` để sinh lớp đại diện `GradingService.GradingServiceClient` dùng để gọi thủ tục từ xa như gọi hàm cục bộ.

---

## 4. So sánh kích thước gói tin JSON và Protobuf

Kết quả đo trực tiếp từ `Submission.GrpcClient` với cùng một nội dung bài nộp của `SV001`:

| Thành phần gói tin | REST / JSON | gRPC / Protobuf (gồm 5B khung gRPC) | Chênh lệch |
| :--- | :---: | :---: | :---: |
| Yêu cầu (`GradeSubmissionRequest`) | 134 byte | 79 byte | Giảm 55 byte (~41.0%) |
| Phản hồi (`GradeSubmissionReply`) | 127 byte | 84 byte | Giảm 43 byte (~33.9%) |
| **Tổng cộng 1 lượt gọi** | **261 byte** | **163 byte** | **Giảm 98 byte (~37.5%)** |

- **Giải thích:** Protobuf mã hóa dữ liệu ở dạng nhị phân và chỉ truyền **số thứ tự trường** (`1, 2, 3, 4`) thay vì lặp lại toàn bộ chuỗi tên trường (`"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`) như JSON, giúp giảm đáng kể băng thông truyền tải giữa các dịch vụ nội bộ.

---

## 5. Kết quả bài tập bắt buộc BT1 (`GetSubmissionHistory`)

- Lưu trữ lịch sử chấm bài an toàn đa luồng bằng `ConcurrentBag<GradeRecord>` trong `GradingService`.
- Khi gọi `GetSubmissionHistory` với `student_id = "SV001"`, dịch vụ trả về đầy đủ danh sách các bài đã chấm kèm điểm số và thời gian chấm (`graded_at`).
- Khi truyền `student_id` rỗng (`""`), dịch vụ ném `RpcException` với mã chuẩn `StatusCode.InvalidArgument` (`Thieu student_id.`).

---

## 6. Minh chứng chạy thực tế

![Bước 1 - Tạo solution và cấu hình Protobuf](images/buoc1.png)
![Bước 2 - Cài đặt dịch vụ Grading.GrpcService](images/buoc2.png)
![Bước 3 - Khởi chạy Grading.GrpcService cổng 5101](images/buoc3.png)
![Bước 4 - Cấu hình GradingUrl trong Submission.GrpcApi](images/buoc4.png)
![Bước 5 - Cài đặt endpoint REST POST /api/submissions](images/buoc5.png)
![Bước 6 - Thông luồng REST 5000 sang gRPC 5101](images/buoc6.png)
![Bước 7 - Đo kích thước gói tin JSON và Protobuf](images/buoc7.png)
![Bước 8 - Kiểm thử BT1 GetSubmissionHistory](images/buoc8.png)

---

## 7. Bảng tổng hợp kiểm thử & "Phá thử" EduSubmit

| Kịch bản kiểm thử | Dự đoán | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| `POST /api/submissions` với `answerText` dài 60 ký tự | Chấm thành công, trả về 8 điểm | HTTP `200 OK` (`score: 8`, `grader: "Grading.GrpcService"`) | Cổng REST chuyển tiếp sang gRPC thành công và nhận kết quả chấm. |
| `POST /api/submissions` thiếu trường `answerText` | Bị từ chối do thiếu nội dung bài làm | HTTP `400 Bad Request` (`answerText khong duoc de trong`) | Kiểm tra hợp lệ ở tầng REST trước khi gán vào trường `string` của Protobuf (không nhận `null`). |
| Gửi JSON sai cú pháp (thiếu dấu `}`) | Lỗi định dạng yêu cầu | HTTP `400 Bad Request` | ASP.NET Core Minimal API tự động từ chối payload JSON không hợp lệ. |
| Tắt `Grading.GrpcService` (cổng `5101`) rồi gửi bài qua cổng `5000` | Dịch vụ biên báo lỗi không kết nối được dịch vụ chấm | HTTP `503 Service Unavailable` (`gRPC Unavailable`) | Dịch vụ nội bộ ngừng hoạt động, `Submission.GrpcApi` bắt `RpcException` và ánh xạ sang mã `503`. |
| Gọi `GetSubmissionHistory` với `student_id = ""` | Từ chối tham số rỗng | `RpcException: InvalidArgument (Thieu student_id.)` | Máy chủ gRPC kiểm tra tham số đầu vào và trả về mã trạng thái chuẩn của gRPC. |
| Truy cập `http://localhost:5101` trực tiếp bằng trình duyệt | Trình duyệt không đọc được | HTTP `400` (`HTTP/1.x request ... HTTP/2 only`) | Kestrel của `Grading.GrpcService` được cấu hình chỉ chấp nhận giao thức HTTP/2. |

---

## 8. Hướng dẫn chạy và kiểm thử nhanh

1. **Khởi động dịch vụ chấm gRPC (Terminal 1):**
   ```powershell
   dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
   ```
2. **Khởi động cổng REST API biên ngoài (Terminal 2):**
   ```powershell
   dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
   ```
3. **Chạy kiểm thử:**
   - Mở tệp `requests.http` bằng VS Code (extension REST Client) và bấm **Send Request** cho từng ca kiểm thử.
   - Hoặc chạy Console Client đo gói tin và kiểm tra lịch sử BT1:
     ```powershell
     dotnet run --project src/Submission.GrpcClient
     ```

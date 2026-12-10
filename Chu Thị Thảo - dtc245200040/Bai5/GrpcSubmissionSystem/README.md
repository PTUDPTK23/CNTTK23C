# BÀI 5 – XÂY DỰNG HỆ THỐNG GIAO TIẾP gRPC

**Sinh viên:** Chu Thị Thảo  
**Mã sinh viên:** dtc245200040  
**Lớp:** CNTTK23C  
**Nhánh Git:** `bai5-grpc-dtc245200040`

## 1. Giới thiệu

Xây dựng hệ thống nộp bài và chấm điểm sử dụng kiến trúc kết hợp RESTful API và gRPC.

Hệ thống gồm ba thành phần:

- **Grading.GrpcService:** gRPC Server tiếp nhận yêu cầu chấm điểm.
- **Submission.GrpcApi:** REST API nhận bài nộp, gọi Grading Server thông qua gRPC.
- **Submission.GrpcClient:** Console Client cho phép sinh viên nhập và gửi bài làm.

## 2. Công nghệ sử dụng

- .NET 10
- C#
- ASP.NET Core Minimal API
- gRPC
- Protocol Buffers
- HTTP/2
- HttpClient
- PowerShell

## 3. Cấu trúc dự án

```text
GrpcSubmissionSystem/
├── GrpcSubmissionSystem.slnx
├── README.md
└── src/
    ├── Grading.GrpcService/
    │   ├── Protos/
    │   │   └── grading.proto
    │   ├── Services/
    │   │   └── GradingServiceImpl.cs
    │   └── Program.cs
    ├── Submission.GrpcApi/
    │   ├── Models/
    │   │   └── SubmissionRequest.cs
    │   └── Program.cs
    └── Submission.GrpcClient/
        └── Program.cs
```

## 4. Chức năng

### 4.1. Grading gRPC Server

- Sử dụng HTTP/2 trên cổng 5101.
- Cung cấp RPC `GradeSubmission`.
- Nhận thông tin bài nộp.
- Tính điểm và trả về nhận xét.
- Trả về tên dịch vụ chấm điểm.

### 4.2. Submission REST API

- Sử dụng HTTP trên cổng 5000.
- Cung cấp API `POST /api/submissions`.
- Kiểm tra dữ liệu đầu vào.
- Gọi Grading Server thông qua gRPC.
- Trả kết quả chấm điểm về Client.
- Xử lý lỗi khi Grading Server không khả dụng.

### 4.3. Submission Client

- Nhập Assignment ID.
- Nhập Student ID.
- Nhập nội dung bài làm.
- Gửi yêu cầu đến REST API bằng HttpClient.
- Hiển thị kết quả chấm điểm.

## 5. Cách chạy chương trình

Mở ba cửa sổ PowerShell tại thư mục `GrpcSubmissionSystem`.

**Terminal 1 – Grading Server:**

```powershell
dotnet run --project .\src\Grading.GrpcService\Grading.GrpcService.csproj
```

**Terminal 2 – Submission REST API:**

```powershell
dotnet run --project .\src\Submission.GrpcApi\Submission.GrpcApi.csproj
```

**Terminal 3 – Submission Client:**

```powershell
dotnet run --project .\src\Submission.GrpcClient\Submission.GrpcClient.csproj
```

## 6. Kiểm thử

### Trường hợp 1: Gửi bài hợp lệ

Thông tin kiểm thử:

- Assignment ID: `B5-01`
- Student ID: `dtc245200040`
- AnswerText: Nội dung giải thích về gRPC, Protocol Buffers và HTTP/2.

Kết quả thực tế:

- HTTP Status: 200
- Submission ID: 1002
- Score: 10
- Feedback: Bai lam rat day du.
- Grader: Grading.GrpcService

### Trường hợp 2: Dữ liệu không hợp lệ

Để trống Student ID.

Kết quả thực tế:

- HTTP Status: 400
- Client thông báo gửi bài thất bại.
- Server trả thông báo các trường bắt buộc không được để trống.

## 7. Build Solution

```powershell
dotnet build .\GrpcSubmissionSystem.slnx
```

Kết quả: Build succeeded, cả ba project biên dịch thành công.

## 8. Kết luận

Đã xây dựng và kiểm thử thành công hệ thống nộp bài kết hợp RESTful API và gRPC. Submission Client gửi dữ liệu đến Submission API, sau đó API giao tiếp với Grading Server thông qua gRPC để nhận kết quả chấm điểm.
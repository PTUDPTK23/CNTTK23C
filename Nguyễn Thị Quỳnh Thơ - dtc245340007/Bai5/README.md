# Bài 5 · Giao tiếp giữa các dịch vụ với gRPC

Thư mục thực hành gồm hai phần theo lộ trình Bài 5:

1. [`CalcGrpc/`](./CalcGrpc/README.md) — Phần 2: Ví dụ máy tính gRPC (cổng `5200`), 4 phép tính unary, `MultiplicationTable` (server streaming), xử lý lỗi `RpcException` / `deadline` / `CancellationToken`, cùng bài luyện tập `Sqrt` & `Countdown` và bảng phá thử.
2. [`GrpcSubmissionSystem/`](./GrpcSubmissionSystem/README.md) — Phần 3: Hệ thống **EduSubmit gRPC** gồm dịch vụ chấm bài nội bộ `Grading.GrpcService` (cổng `5101`, HTTP/2), API cổng REST → gRPC `Submission.GrpcApi` (cổng `5000`), máy khách console `Submission.GrpcClient`, cùng các bài tập cuối chương BT1 (`GetSubmissionHistory`), BT2 (`WatchSubmissions`), BT3 (đo 100 lần REST vs gRPC) và BT4 (`Protos/notification.proto`).

## Chạy nhanh EduSubmit gRPC

```powershell
# Cửa sổ 1 - Dịch vụ chấm bài gRPC (cổng 5101)
dotnet run --project GrpcSubmissionSystem/src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2 - API nộp bài REST -> gRPC (cổng 5000)
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3 - Thử REST bằng PowerShell hoặc chạy Submission.GrpcClient
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- http://localhost:5101 http://localhost:5000
```

## Tệp kiểm thử & tài liệu chi tiết

- Kiểm thử REST (10 ca ở cổng `5000`): [`requests.http`](./requests.http) (bản đồng bộ tại [`GrpcSubmissionSystem/requests.http`](./GrpcSubmissionSystem/requests.http))
- Chi tiết Phần 2 (`CalcGrpc`), đáp án Câu C & bảng phá thử: [`CalcGrpc/README.md`](./CalcGrpc/README.md)
- Chi tiết Phần 3 (`EduSubmit gRPC`), 5 câu hỏi thiết kế gRPC, giải thích `Server`/`Client`, số đo JSON vs Protobuf, BT1–BT4 & bảng phá thử: [`GrpcSubmissionSystem/README.md`](./GrpcSubmissionSystem/README.md)

## Ảnh minh chứng nhanh (`CalcGrpc`)

- **Bước 4 — Build & commit `CalculatorService`**:
  ![Build và commit CalculatorService](./CalcGrpc/images/b4-calculator-service-commit.jpg)
- **Bước 6 — Máy khách kết nối `http://localhost:5200`**:
  ![Máy khách kết nối CalcGrpcService](./CalcGrpc/images/b6-client-connect.jpg)
- **Bước 7 — Commit mã lỗi, deadline, hủy yêu cầu**:
  ![Commit mã lỗi, deadline, hủy yêu cầu](./CalcGrpc/images/b7-error-deadline-cancel-commit.jpg)
- **Bước 8 — Kết quả `DeadlineExceeded`, `Cancelled` và Server streaming**:
  ![Kết quả DeadlineExceeded, Cancelled và Server streaming](./CalcGrpc/images/b8-server-streaming-run.jpg)

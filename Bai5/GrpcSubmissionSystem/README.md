# GrpcSubmissionSystem

Hệ thống nộp bài, chấm điểm tự động và tra cứu lịch sử bài nộp xây dựng trên .NET sử dụng **gRPC** kết hợp **REST API Gateway**.

## Thành phần
- **`Grading.GrpcService`** (`http://localhost:5101`): gRPC server xử lý `GradeSubmission` và `GetSubmissionHistory` theo `Protos/grading.proto`.
- **`Submission.GrpcApi`** (`http://localhost:5102`): REST API gateway dùng `Grpc.Net.ClientFactory` gọi sang `Grading.GrpcService` qua `POST /api/submissions` và `GET /api/submissions/{studentId}/history`.
- **`Submission.GrpcClient`**: Console client kiểm thử trực tiếp các RPC của `Grading.GrpcService`.

## Cách chạy
Mở 3 terminal tại thư mục gốc `GrpcSubmissionSystem`:
1. `dotnet run --project src/Grading.GrpcService/Grading.GrpcService.csproj`
2. `dotnet run --project src/Submission.GrpcApi/Submission.GrpcApi.csproj`
3. `dotnet run --project src/Submission.GrpcClient/Submission.GrpcClient.csproj`

## Kiểm thử REST API
```powershell
Invoke-RestMethod -Method Post -Uri "http://localhost:5102/api/submissions" `
  -ContentType "application/json" `
  -Body '{"submissionId":102,"assignmentId":1,"studentId":"SV001","answerText":"API REST goi sang gRPC service thanh cong va tra ve diem so cung lich su cham bai chi tiet."}'

Invoke-RestMethod -Method Get -Uri "http://localhost:5102/api/submissions/SV001/history"
```
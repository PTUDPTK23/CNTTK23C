# GrpcSubmissionSystem

Hệ thống nộp bài và chấm điểm kết hợp REST API Gateway (`Submission.GrpcApi`) và dịch vụ gRPC (`Grading.GrpcService`), kèm console client (`Submission.GrpcClient`) đo kích thước gói tin JSON và Protobuf.

## Kiến trúc & Cổng chạy
- `Grading.GrpcService`: `http://localhost:5101` (gRPC / HTTP/2, hợp đồng `Protos/grading.proto`)
- `Submission.GrpcApi`: `http://localhost:5000` (REST gateway gọi gRPC tới `GradingUrl`)
- `Submission.GrpcClient`: Console client gọi trực tiếp `GradingService` và so sánh byte JSON vs Protobuf

## Cách chạy
1. Chạy gRPC service:
   `dotnet run --project src/Grading.GrpcService --urls http://localhost:5101`
2. Chạy REST API gateway:
   `dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000`
3. Chạy console client đo kích thước:
   `dotnet run --project src/Submission.GrpcClient -- http://localhost:5101`

## Các endpoint & RPC chính
- `POST /api/submissions` -> gọi gRPC `GradeSubmission`
- `GET /api/submissions/history/{studentId}` -> gọi gRPC `GetSubmissionHistory` (trả HTTP `400` khi `student_id` rỗng / `InvalidArgument`, HTTP `503` khi dịch vụ gRPC không phản hồi)

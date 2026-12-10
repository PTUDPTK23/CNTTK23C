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
## Minh ch?ng k?t qu? ch?y

![Minh ch?ng 1](../../minhchung%20bai5/image1.png)
![Minh ch?ng 2](../../minhchung%20bai5/image2.png)
![Minh ch?ng 3](../../minhchung%20bai5/image3.png)
![Minh ch?ng 4](../../minhchung%20bai5/image4.png)
![Minh ch?ng 5](../../minhchung%20bai5/image5.png)
![Minh ch?ng 6](../../minhchung%20bai5/image6.png)
![Minh ch?ng 7](../../minhchung%20bai5/image7.png)
![Minh ch?ng 8](../../minhchung%20bai5/image8.png)
![Minh ch?ng 9](../../minhchung%20bai5/image9.png)
![Minh ch?ng 10](../../minhchung%20bai5/image10.png)
![Minh ch?ng 11](../../minhchung%20bai5/image11.png)
![Minh ch?ng 12](../../minhchung%20bai5/image12.png)
![Minh ch?ng 13](../../minhchung%20bai5/image13.png)
![Minh ch?ng 14](../../minhchung%20bai5/image14.png)
![Minh ch?ng 15](../../minhchung%20bai5/image15.png)
![Minh ch?ng 16](../../minhchung%20bai5/image16.png)
![Minh ch?ng 17](../../minhchung%20bai5/image17.png)
![Minh ch?ng 18](../../minhchung%20bai5/image18.png)
![Minh ch?ng 19](../../minhchung%20bai5/image19.png)
![Minh ch?ng 20](../../minhchung%20bai5/image20.png)
![Minh ch?ng 21](../../minhchung%20bai5/image21.png)
![Minh ch?ng 22](../../minhchung%20bai5/image22.png)
![Minh ch?ng 23](../../minhchung%20bai5/image23.png)
![Minh ch?ng 24](../../minhchung%20bai5/image24.png)
![Minh ch?ng 25](../../minhchung%20bai5/image25.png)
![Minh ch?ng 26](../../minhchung%20bai5/image26.png)
![Minh ch?ng 27](../../minhchung%20bai5/image27.png)

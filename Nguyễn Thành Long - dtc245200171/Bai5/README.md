# Bai 5 - gRPC

Thu muc nay chua hai bai thuc hanh:

- `CalcGrpc`: may chu va may khach gRPC, unary RPC, server streaming, loi va deadline.
- `GrpcSubmissionSystem`: EduSubmit tach thanh REST API va dich vu cham gRPC.

## Build

```powershell
dotnet build CalcGrpc/CalcGrpc.slnx
dotnet build GrpcSubmissionSystem/GrpcSubmissionSystem.slnx
```

## Chay

```powershell
dotnet run --project CalcGrpc/src/CalcGrpcService --urls http://localhost:5200
dotnet run --project CalcGrpc/src/CalcGrpcClient

dotnet run --project GrpcSubmissionSystem/src/Grading.GrpcService --urls http://localhost:5101
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcApi --urls http://localhost:5000
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient
```

Chay dich vu Grading va Submission API tren hai cua so rieng, sau do tu thu REST/BT1:

```powershell
dotnet run KiemThu/KichBanTest.cs
```

Benchmark 100 lan REST/gRPC:

```powershell
dotnet run --project GrpcSubmissionSystem/src/Submission.GrpcClient -- --benchmark
```

Khong co lenh push trong quy trinh nay; repository chi duoc chuan bi local.

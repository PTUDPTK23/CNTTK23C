# CalcGrpc — luyện gRPC cơ bản (cổng 5200)

| rpc | Kiểu | Vào → Ra |
|:---|:---|:---|
| `Add`, `Subtract`, `Multiply`, `Divide` | unary | `CalcRequest` → `CalcReply` |
| `MultiplicationTable` | server streaming | `TableRequest` → `stream TableRow` |
| `Sqrt` (Bài A) | unary | `SqrtRequest` → `CalcReply` |
| `Countdown` (Bài B) | server streaming | `CountdownRequest` → `stream CountdownTick` |

```powershell
dotnet build

dotnet run --project src/CalcGrpcService --urls http://localhost:5200
dotnet run --project src/CalcGrpcClient
```

Máy khách in kết quả 4 phép, lỗi chia 0, `DeadlineExceeded`, `Cancelled`, bảng cửu chương (kèm ca deadline 700 ms cắt giữa luồng), `Sqrt`, `Countdown`. Xem giải thích và ảnh minh chứng ở [`../README.md`](../README.md).

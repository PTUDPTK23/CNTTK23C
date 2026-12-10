# GrpcSubmissionSystem — EduSubmit gRPC

Hệ hai dịch vụ nói chuyện với nhau bằng gRPC:

| Thành phần | Cổng | Vai trò |
|:---|:---:|:---|
| `Submission.GrpcApi` | 5000 | REST/JSON ở biên ngoài; là **máy khách gRPC** gọi dịch vụ chấm |
| `Grading.GrpcService` | 5101 | Dịch vụ nội bộ: `grading.proto` + `notification.proto` (BT4), HTTP/2 + Protobuf |
| `Submission.GrpcClient` | — | Console: demo, BT1 history, BT2 watch, BT3 bench, BT4 notify |

## Chạy

```powershell
dotnet build

# Cửa sổ 1
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101

# Cửa sổ 2
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000

# Cửa sổ 3
dotnet run --project src/Submission.GrpcClient                  # demo + BT1
dotnet run --project src/Submission.GrpcClient -- watch         # BT2
dotnet run --project src/Submission.GrpcClient -- notify        # BT4
dotnet run --project src/Submission.GrpcClient -- bench         # BT3
```

`GradingUrl` cấu hình trong `Submission.GrpcApi/appsettings.json`.

## Hợp đồng

- `src/Grading.GrpcService/Protos/grading.proto`
  - `GradeSubmission` (unary)
  - `GetSubmissionHistory` (unary, `repeated GradeRecord`) — BT1
  - `WatchSubmissions` (server streaming) — BT2
- `src/Grading.GrpcService/Protos/notification.proto`
  - `SendNotification` (unary)
  - `WatchNotifications` (server streaming) — BT4

Hai project phía gọi khai `<Protobuf ... GrpcServices="Client">` và trỏ thẳng tới tệp `.proto` trong project máy chủ — chỉ có một bản hợp đồng.

## Endpoint REST

| Method | Đường dẫn | Việc |
|:---|:---|:---|
| GET | `/` | Kiểm tra dịch vụ |
| POST | `/api/submissions` | Nhận JSON, gọi gRPC, trả JSON (503 nếu dịch vụ chấm lỗi) |
| GET | `/api/submissions/{id}` | Xem lại kết quả |
| GET | `/api/students/{studentId}/history` | Bọc `GetSubmissionHistory` (BT1) |
| POST | `/api/grading` | Chấm bằng REST thuần (BT3, để so byte) |

Bộ kiểm thử đầy đủ nằm ở [`../requests.http`](../requests.http). Báo cáo chi tiết ở [`../README.md`](../README.md).

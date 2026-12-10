
# BÀI 5 – CALC GRPC

## 1. Giới thiệu

CalcGrpc là ứng dụng minh họa giao tiếp giữa Client và Server bằng gRPC trên .NET 10.

Hệ thống gồm hai project:
- CalcGrpcService: gRPC Server.
- CalcGrpcClient: Console Client.

## 2. Công nghệ sử dụng

- .NET 10
- C#
- gRPC
- Protocol Buffers (Protobuf)
- HTTP/2
- Grpc.AspNetCore
- Grpc.Net.Client
- Google.Protobuf

## 3. Cấu trúc dự án

```text
CalcGrpc/
├── CalcGrpc.slnx
├── README.md
└── src/
    ├── CalcGrpcService/
    │   ├── Protos/
    │   │   └── calculator.proto
    │   ├── Services/
    │   │   └── CalculatorService.cs
    │   └── Program.cs
    └── CalcGrpcClient/
        └── Program.cs
```

## 4. Các chức năng

### 4.1. Unary RPC

- Add: phép cộng hai số.
- Subtract: phép trừ hai số.
- Multiply: phép nhân hai số.
- Divide: phép chia hai số.

Khi mẫu số bằng 0, Server trả về RpcException với mã InvalidArgument.

### 4.2. Server Streaming

Phương thức MultiplicationTable nhận số cần lập bảng và gửi lần lượt 10 dòng kết quả về Client.

Ví dụ: MultiplicationTable với Number = 7 trả về bảng cửu chương từ 7 x 1 đến 7 x 10.

### 4.3. Deadline và Cancellation

- Deadline: giới hạn thời gian thực hiện lời gọi gRPC.
- Cancellation: cho phép Client chủ động hủy lời gọi đang thực hiện.

## 5. Cách chạy chương trình

Mở Terminal tại thư mục CalcGrpc.

### Bước 1: Build solution

```powershell
dotnet build .\CalcGrpc.slnx
```

### Bước 2: Chạy Server

```powershell
dotnet run --project .\src\CalcGrpcService
```

Server chạy tại:

```text
http://localhost:5200
```

### Bước 3: Chạy Client

Mở một Terminal khác:

```powershell
dotnet run --project .\src\CalcGrpcClient
```

## 6. Kết quả kiểm thử

| Nội dung | Kết quả mong đợi |
|---|---|
| Add(10, 20) | 30 |
| Subtract(20, 5) | 15 |
| Multiply(7, 8) | 56 |
| Divide(100, 4) | 25 |
| Divide(10, 0) | InvalidArgument |
| MultiplicationTable(7) | 10 dòng kết quả |
| Deadline | DeadlineExceeded |
| Cancellation | Cancelled |

## 7. Kết luận

Đã xây dựng và kiểm thử thành công ứng dụng gRPC với các phương thức Unary RPC, Server Streaming, xử lý lỗi, Deadline và Cancellation.

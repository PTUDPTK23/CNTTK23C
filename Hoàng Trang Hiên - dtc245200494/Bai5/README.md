# Bài 5 – Xây dựng dịch vụ gRPC (`CalcGrpc`)

## Thông tin sinh viên
- **Họ và tên:** Hoàng Trang Hiên
- **Mã sinh viên:** `dtc245200494`
- **Lớp:** CNTT K23C – Phát triển ứng dụng phân tán
- **Thư mục nộp bài:** `Hoàng Trang Hiên - dtc245200494/Bai5/`

---

## Cấu trúc dự án

```text
Bai5/
├── README.md
├── images/
│   ├── b1_build.png
│   ├── b1_sln_list.png
│   ├── b2_calculator_proto.png
│   ├── b3_sinh_ma_proto.png
│   ├── b4_calculator_service.png
│   ├── b5_program_server.png
│   ├── b5_appsettings_http2.png
│   ├── b6_server_running.png
│   ├── b6_client_unary.png
│   └── b7_chong_treo.png
└── CalcGrpc/
    ├── .gitignore
    ├── CalcGrpc.slnx
    └── src/
        ├── CalcGrpcService/            # Máy chủ gRPC (HTTP/2, cổng 5200)
        │   ├── CalcGrpcService.csproj
        │   ├── Program.cs
        │   ├── appsettings.json
        │   ├── Properties/launchSettings.json
        │   ├── Protos/calculator.proto
        │   └── Services/CalculatorService.cs
        └── CalcGrpcClient/             # Máy khách console gọi gRPC
            ├── CalcGrpcClient.csproj
            └── Program.cs
```

---

## Hướng dẫn build và chạy

Đứng trong thư mục `CalcGrpc/`:

1. **Build toàn bộ solution:**
   ```bash
   dotnet build
   ```
2. **Terminal 1 – Chạy máy chủ gRPC (cổng `5200`):**
   ```bash
   dotnet run --project src/CalcGrpcService
   ```
3. **Terminal 2 – Chạy máy khách console:**
   ```bash
   dotnet run --project src/CalcGrpcClient
   ```

---

## Kết quả thực hiện từng bước

### Bước 1: Tạo solution, hai project và cài gói gRPC
- Tạo solution `CalcGrpc.slnx` gồm máy chủ `CalcGrpcService` (mẫu `web`, cài `Grpc.AspNetCore`) và máy khách `CalcGrpcClient` (mẫu `console`, cài `Google.Protobuf`, `Grpc.Net.Client`, `Grpc.Tools`).
- Tạo `.gitignore` và kiểm tra bằng `dotnet build` (0 lỗi) và `dotnet sln list`.

![Bước 1 - Kết quả dotnet build](images/b1_build.png)

![Bước 1 - Danh sách project trong solution](images/b1_sln_list.png)

---

### Bước 2: Viết hợp đồng `calculator.proto`
- Tạo `src/CalcGrpcService/Protos/calculator.proto` định nghĩa `service Calculator` cùng các `message` tương ứng.
- **Trả lời câu hỏi kiểm tra:**
  - `service Calculator` có **5 thủ tục (rpc)**: `Add`, `Subtract`, `Multiply`, `Divide`, `MultiplicationTable`.
  - Thủ tục là **streaming**: `MultiplicationTable` (server streaming, trả về `stream TableRow`).
  - `CalcRequest` có **2 trường**: `double a = 1` và `double b = 2`.

![Bước 2 - Hợp đồng calculator.proto](images/b2_calculator_proto.png)

---

### Bước 3: Khai báo `<Protobuf>` trong `.csproj` và sinh mã tự động
- Khai báo `GrpcServices="Server"` trong `CalcGrpcService.csproj` và `GrpcServices="Client"` (trỏ tới `../CalcGrpcService/Protos/calculator.proto`) trong `CalcGrpcClient.csproj`.
- Chạy `dotnet build` thành công (0 lỗi), tự động sinh 2 tệp `Calculator.cs` và `CalculatorGrpc.cs` trong thư mục `obj/Debug/net10.0/`.

![Bước 3 - Build sinh mã từ file proto](images/b3_sinh_ma_proto.png)

---

### Bước 4: Cài đặt `CalculatorService` kế thừa `Calculator.CalculatorBase`
- Cài đặt đầy đủ 4 phép toán `Add`, `Subtract`, `Multiply`, `Divide` trong `src/CalcGrpcService/Services/CalculatorService.cs`.
- Với `Divide`, kiểm tra `request.B == 0` và ném `RpcException` kèm mã trạng thái `StatusCode.InvalidArgument` và thông điệp `"Khong the chia cho 0."`.

![Bước 4 - Cài đặt CalculatorService và build 0 lỗi](images/b4_calculator_service.png)

---

### Bước 5: Cấu hình gRPC trong `Program.cs` và HTTP/2 trong `appsettings.json`
- `builder.Services.AddGrpc()`: đăng ký dịch vụ lõi gRPC (HTTP/2, Protobuf, middleware).
- `app.MapGrpcService<CalculatorService>()`: gắn `CalculatorService` vào tuyến `/calc.Calculator/*`.
- `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }`: bật HTTP/2 cho kết nối `http://` không TLS.

![Bước 5 - Cấu hình Program.cs phía Server](images/b5_program_server.png)

![Bước 5 - Cấu hình Kestrel HTTP/2 trong appsettings.json](images/b5_appsettings_http2.png)

---

### Bước 6: Máy khách tạo kênh, tạo client và gọi thủ tục unary
- Chạy máy chủ tại `http://localhost:5200` (Terminal 1) và máy khách (Terminal 2) gọi `AddAsync(10, 20)` → `30` và `MultiplyAsync(7, 8)` → `56`.

![Bước 6 - Máy chủ CalcGrpcService đang chạy tại cổng 5200](images/b6_server_running.png)

![Bước 6 - Máy khách gọi thủ tục Add và Multiply](images/b6_client_unary.png)

---

### Bước 7: Ba cơ chế chống "treo" (mã lỗi, deadline, hủy yêu cầu)
- **Mã lỗi:** gọi `DivideAsync(10, 0)` → bắt `RpcException` nhận `InvalidArgument - Khong the chia cho 0.`.
- **Deadline:** đặt `deadline: DateTime.UtcNow.AddMilliseconds(-1)` → bắt `StatusCode.DeadlineExceeded`.
- **Hủy yêu cầu:** dùng `CancellationTokenSource` đã `Cancel()` → bắt `StatusCode.Cancelled`.

![Bước 7 - Cài đặt và kiểm thử 3 cơ chế chống treo](images/b7_chong_treo.png)

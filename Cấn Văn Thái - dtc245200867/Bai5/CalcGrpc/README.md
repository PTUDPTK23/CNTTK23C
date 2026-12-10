# Bài 5.1: Giao tiếp giữa các dịch vụ với gRPC

- **Họ và tên:** Cấn Văn Thái
- **MSSV:** DTC245200867
- **Lớp:** CNTTK23C

---

## Phần 2: Thực hành CalcGrpc (Bước 1 – Bước 8)

### Bước 1: Tạo solution, 2 project và cài đặt gói NuGet
- Tạo solution `CalcGrpc` gồm 2 project: `CalcGrpcService` (mẫu `web`, cài gói `Grpc.AspNetCore`) và `CalcGrpcClient` (mẫu `console`, cài 3 gói `Google.Protobuf`, `Grpc.Net.Client`, `Grpc.Tools`).
- Kiểm tra `dotnet build` đạt `0 Error(s)`.

![Bước 1 - Tạo solution và cài gói](images/buoc1.png)

---

### Bước 2: Viết hợp đồng `calculator.proto`
- Định nghĩa tệp `src/CalcGrpcService/Protos/calculator.proto` với `syntax = "proto3"`, `package calc`, `option csharp_namespace = "CalcGrpc"`.
- Khai báo `service Calculator` gồm 5 thủ tục (4 Unary: `Add`, `Subtract`, `Multiply`, `Divide`; 1 Server Streaming: `MultiplicationTable`) và 4 message (`CalcRequest`, `CalcReply`, `TableRequest`, `TableRow`).

![Bước 2 - Hợp đồng calculator.proto](images/buoc2.png)

---

### Bước 3: Khai báo `<Protobuf>` trong `.csproj` và sinh mã
- Khai báo `GrpcServices="Server"` trong `CalcGrpcService.csproj` và `GrpcServices="Client"` (trỏ tới `..\CalcGrpcService\Protos\calculator.proto`) trong `CalcGrpcClient.csproj`.
- Chạy `dotnet build`, công cụ `Grpc.Tools` tự động sinh hai tệp `Calculator.cs` và `CalculatorGrpc.cs` trong thư mục `obj/Debug/net10.0/Protos/`.

![Bước 3 - Sinh mã tự động từ .proto](images/buoc3.png)

---

### Bước 4: Hiện thực `CalculatorService` phía Server
- Tạo lớp `CalculatorService` kế thừa `Calculator.CalculatorBase`, override các phương thức tính toán và ném `RpcException` với mã `StatusCode.InvalidArgument` khi chia cho `0`.

![Bước 4 - Hiện thực CalculatorService](images/buoc4.png)

---

### Bước 5: Cấu hình `Program.cs` và HTTP/2 phía Server
- Đăng ký `builder.Services.AddGrpc()` và `app.MapGrpcService<CalculatorService>()` trong `Program.cs`.
- Cấu hình `"Protocols": "Http2"` cho Kestrel trong `appsettings.json` để chạy được HTTP/2 không TLS trên cổng `5200`.

![Bước 5 - Cấu hình Program.cs và HTTP/2](images/buoc5.png)

---

### Bước 6: Máy khách tạo kênh, tạo client và gọi thủ tục Unary
- Khởi tạo `GrpcChannel.ForAddress("http://localhost:5200")` và `new Calculator.CalculatorClient(channel)`.
- Gọi thành công các phép tính cơ bản: `Add(10, 20) = 30`, `Multiply(7, 8) = 56`, `Divide(100, 4) = 25`.

![Bước 6 - Gọi RPC Unary cơ bản](images/buoc6.png)

---

### Bước 7: Xử lý lỗi, Deadline và hủy yêu cầu (`CancellationToken`)
- Kiểm thử 3 cơ chế chống treo cuộc gọi:
  - **Mã lỗi nghiệp vụ:** `Divide(10, 0)` trả về `InvalidArgument - Khong the chia cho 0.`
  - **Deadline:** Gọi `Add` với deadline quá khứ trả về `DeadlineExceeded`.
  - **Hủy yêu cầu:** Gọi `cts.Cancel()` trả về `Cancelled`.

![Bước 7 - Lỗi, Deadline và Hủy](images/buoc7.png)

---

### Bước 8: Server Streaming – Bảng cửu chương
- Gọi `MultiplicationTable` với số `7` (delay 200ms/dòng): Client nhận lần lượt đủ 10 dòng qua `await foreach`.
- Gọi `MultiplicationTable` với số `9` kèm `deadline: 700ms`: Client nhận được 4 dòng đầu tiên thì dừng với lỗi `DeadlineExceeded`, phía Server tự động hủy luồng qua `context.CancellationToken`.

![Bước 8 - Kết quả chạy Server Streaming hai cửa sổ](images/buoc8.png)

---

### Bảng kiểm thử "Phá thử" CalcGrpc

| Thao tác | Dự đoán trước khi chạy | Kết quả thật | Giải thích |
| :--- | :--- | :--- | :--- |
| Mở `http://localhost:5200` bằng trình duyệt web | Trình duyệt không kết nối được hoặc báo lỗi giao thức | Lỗi HTTP `400` (`HTTP/1.x request ... HTTP/2 only endpoint`) | Dịch vụ gRPC chỉ giao tiếp qua HTTP/2 và Protobuf, không hỗ trợ HTTP/1.1 của trình duyệt. |
| Xóa khối `"Kestrel"` (`"Protocols": "Http2"`) trong `appsettings.json` | Client không gọi được Server | Lỗi `RpcException`: `Internal` (`HTTP_1_1_REQUIRED`) | Khi chạy `http://` không có TLS, Kestrel mặc định không bật HTTP/2 nên phải cấu hình ép dùng `Http2`. |
| Tắt `CalcGrpcService` rồi chạy `CalcGrpcClient` | Client báo lỗi không tìm thấy Server | Lỗi `RpcException`: `Unavailable` (`Error connecting to subchannel`) | Máy chủ gRPC đã dừng hoạt động nên kênh `GrpcChannel` không thể mở kết nối TCP. |
| Đổi số thứ tự trường trong `.proto` phía Client (`a = 2; b = 1`) nhưng không sửa Server | Kết quả tính toán bị đảo ngược | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` (sai âm thầm) | Protobuf truyền dữ liệu nhị phân dựa trên **số thứ tự trường**, không gửi tên biến nên 2 bên hiểu ngược tham số. |
| Đổi tên biến trong `.proto` phía Client (`so_thu_nhat = 1; so_thu_hai = 2`) | Vẫn chạy đúng như bình thường | `Subtract(10, 3) = 7` | Tên trường không được gửi qua mạng, chỉ số thứ tự `1` và `2` đi trên dây nên dữ liệu vẫn khớp. |
| Gọi `MultiplicationTable` với `Number = 10` | Server từ chối vì ngoài khoảng 1–9 | Lỗi `RpcException`: `InvalidArgument` (`So phai tu 1 den 9.`) | Logic phía Server kiểm tra dữ liệu đầu vào và ném `RpcException` kèm mã trạng thái chuẩn về Client. |

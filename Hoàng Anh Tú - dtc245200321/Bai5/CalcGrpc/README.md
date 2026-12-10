# Bài 5: Giao tiếp giữa các dịch vụ với gRPC

**Họ tên:** Hoàng Anh Tú  
**MSSV:** DTC245200321  
**Lớp:** CNTT K23C

## CalcGrpc

Ví dụ gRPC bằng C#/.NET: một dịch vụ máy tính gồm bốn RPC unary và một RPC server streaming.

## Chạy

Mở hai terminal tại thư mục `CalcGrpc`.

Terminal 1 - khởi động server trên cổng 5200:

```powershell
dotnet run --project src/CalcGrpcService --urls http://localhost:5200
```

Terminal 2 - chạy client:

```powershell
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

Build solution thủ công nếu cần:

```powershell
dotnet build CalcGrpc.slnx
```

Client hiển thị bốn phép toán, lỗi `InvalidArgument` khi chia cho 0, lỗi deadline/hủy, bảng cửu chương streaming đủ 10 dòng và một luồng bị cắt khi hết deadline.

## Thành phần chính

- `src/CalcGrpcService/Protos/calculator.proto`: hợp đồng Protobuf dùng chung.
- `src/CalcGrpcService/Services/CalculatorService.cs`: nghiệp vụ máy chủ.
- `src/CalcGrpcService/Program.cs`: đăng ký `AddGrpc` và ánh xạ dịch vụ.
- `src/CalcGrpcClient/Program.cs`: tạo channel, client stub và gọi RPC.
- Hai tệp `.csproj` sinh mã server/client từ cùng một `.proto`.

Khi dùng HTTP không TLS, Kestrel được cấu hình chỉ nhận HTTP/2 trong `appsettings.json`. Máy khách và máy chủ cùng dùng một hợp đồng; không thay đổi số thứ tự field đã phát hành.

## Các ca phá thử

| Thao tác | Kết quả mong đợi | Giải thích |
|---|---|---|
| Gọi `Divide(10, 0)` | `InvalidArgument` | Server từ chối mẫu số bằng 0. |
| Dùng deadline đã hết hạn | `DeadlineExceeded` | Client không chờ RPC quá hạn. |
| Hủy token trước lời gọi | `Cancelled` | Cancellation token hủy RPC phía client. |
| Gọi bảng với số 10 | `InvalidArgument` | Server chỉ chấp nhận số từ 1 đến 9. |
| Mở `http://localhost:5200` bằng trình duyệt | HTTP 400 / HTTP/2 only | Endpoint gRPC không phải REST endpoint; HTTP không TLS được cấu hình HTTP/2. |
| Dừng server rồi chạy client | `Unavailable` | Không có dịch vụ lắng nghe tại địa chỉ đã cấu hình. |

Ảnh chụp màn hình VS Code của mã nguồn được liệt kê tại [images/README.md](images/README.md); kết quả chạy thực tế được mô tả ở trên.

## Ảnh minh chứng

Tám ảnh chụp màn hình source/configuration: [mở danh sách ảnh](images/README.md).

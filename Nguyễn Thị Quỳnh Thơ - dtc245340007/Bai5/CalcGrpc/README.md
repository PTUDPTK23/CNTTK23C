# CalcGrpc (Phần 2 · Bài 5: Kỹ thuật lập trình cơ bản với gRPC)

Ví dụ tối giản minh họa quy trình làm việc với gRPC trên .NET 10: viết hợp đồng `calculator.proto` trước, dùng `Grpc.Tools` sinh mã Server/Client, rồi điền nghiệp vụ cho hai đầu, kèm xử lý lỗi chuẩn gRPC (`RpcException`), `deadline`, `CancellationToken` và `server streaming`.

## Cấu trúc thư mục

- `CalcGrpc.slnx`: Solution gồm 2 project
- `src/CalcGrpcService/Protos/calculator.proto`: Hợp đồng gRPC (`Add`, `Subtract`, `Multiply`, `Divide`, `MultiplicationTable`, `Sqrt`, `Countdown`)
- `src/CalcGrpcService/Services/CalculatorService.cs`: Kế thừa `Calculator.CalculatorBase`, hiện thực 5 thủ tục chính + 2 thủ tục luyện tập (`Sqrt`, `Countdown`)
- `src/CalcGrpcService/appsettings.json`: Khai báo `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }` để chạy HTTP/2 không TLS trên cổng `5200`
- `src/CalcGrpcClient/Program.cs`: Máy khách console gọi unary, bắt lỗi `InvalidArgument`, `DeadlineExceeded`, `Cancelled`, đọc luồng `MultiplicationTable`, và chạy bài luyện tập `Sqrt` / `Countdown`

## Cách chạy

```powershell
# Terminal 1 - Máy chủ (cổng 5200, HTTP/2)
dotnet run --project src/CalcGrpcService --urls http://localhost:5200

# Terminal 2 - Máy khách
dotnet run --project src/CalcGrpcClient -- http://localhost:5200
```

## Ảnh minh chứng thực hành

- **Bước 4 — Build thành công & commit `CalculatorService`**:
  ![Build và commit CalculatorService](./images/b4-calculator-service-commit.jpg)

- **Bước 6 — Máy khách kết nối `CalcGrpcService` tại `http://localhost:5200`**:
  ![Máy khách kết nối CalcGrpcService](./images/b6-client-connect.jpg)

- **Bước 7 — Commit mã lỗi, deadline, hủy yêu cầu**:
  ![Commit mã lỗi, deadline, hủy yêu cầu](./images/b7-error-deadline-cancel-commit.jpg)

- **Bước 8 — Kết quả `DeadlineExceeded`, `Cancelled` và Server streaming bảng cửu chương 7**:
  ![Kết quả DeadlineExceeded, Cancelled và Server streaming](./images/b8-server-streaming-run.jpg)

## Kết quả chạy thực tế

```text
Da ket noi den CalcGrpcService tai http://localhost:5200.
Add(10, 20) = 30
Multiply(7, 8) = 56
Divide(100, 4) = 25
Divide(10, 0) -> Loi RPC: InvalidArgument
  - Khong the chia cho 0.
Add voi deadline qua khu -> Loi RPC: DeadlineExceeded
Add bi huy -> Loi RPC: Cancelled

Server streaming: bang cuu chuong 7
  nhan dong 1: 7 x 1 = 7
  ...
  nhan dong 10: 7 x 10 = 70

Luong co deadline 700 ms, moi dong 200 ms
nhan dong 1: 9 x 1 = 9
nhan dong 2: 9 x 2 = 18
nhan dong 3: 9 x 3 = 27
nhan dong 4: 9 x 4 = 36
  -> Loi RPC: DeadlineExceeded sau 4 dong

Luyen tap Bai A: Sqrt
Sqrt(16) = 4
Sqrt(-4) -> Loi RPC: InvalidArgument - So am khong co can bac hai.

Luyen tap Bai B: Countdown(5) voi deadline 2.5s
  Countdown tick: 5
  Countdown tick: 4
  Countdown tick: 3
  -> Loi RPC: DeadlineExceeded sau 3 phan tu (5, 4, 3)
```

## Trả lời phần luyện tập (Câu C · Dự đoán mã trạng thái)

| Tình huống | Mã trạng thái | Giải thích |
|---|---|---|
| (1) Máy khách gọi `Sqrt` nhưng máy chủ chưa `override` | `Unimplemented` | Lớp cơ sở `CalculatorBase` mặc định ném `RpcException(StatusCode.Unimplemented)` cho mọi phương thức chưa ghi đè. |
| (2) Máy khách đặt `cancellationToken` hủy sau 100 ms cho `Countdown(5)` | `Cancelled` | Phần tử đầu tiên (`5`) gửi ngay ở ~0 s nên máy khách kịp nhận 1 phần tử, sau 100 ms token hủy kích hoạt và ngắt luồng. |
| (3) Máy chủ ném `Exception` thường (không phải `RpcException`) | `Unknown` | gRPC không tự lộ ngoại lệ nội bộ sang máy khách; máy khách chỉ nhận `StatusCode.Unknown` với `Detail` chung chung. Lỗi nghiệp vụ cần ném `RpcException` với `StatusCode` rõ ràng. |
| (4) Máy chủ đang tắt | `Unavailable` | Không mở được kết nối TCP/HTTP2 tới địa chỉ máy chủ. |

## Bảng phá thử CalcGrpc

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Mở `http://localhost:5200` bằng trình duyệt hoặc `Invoke-WebRequest` (HTTP/1.1) | Trình duyệt báo lỗi giao thức hoặc HTTP `400` vì máy chủ chỉ nghe HTTP/2 | Server trả `400 Bad Request` (`HTTP/1.x request ... HTTP/2 only endpoint`) | Kestrel được cấu hình `"Protocols": "Http2"` ở `appsettings.json` nên từ chối kết nối HTTP/1.1. |
| Xóa khối `"Kestrel"` trong `appsettings.json` (chạy `http://` không TLS) | Máy khách gRPC không gọi được vì Kestrel không bật HTTP/2 | `RpcException` với `StatusCode.Internal` (`HTTP_1_1_REQUIRED`) | Chạy `http://` không có TLS thì Kestrel mặc định hạ về HTTP/1.1, phải ép `"Protocols": "Http2"`. |
| Tắt `CalcGrpcService` rồi chạy `CalcGrpcClient` | Máy khách báo không kết nối được máy chủ (`Unavailable`) | `RpcException` với `StatusCode.Unavailable` (`Error connecting to subchannel.`) | Không có tiến trình nào lắng nghe tại cổng `5200`. |
| Đổi số thứ tự trường ở `.proto` phía máy khách (`a = 2; b = 1`) rồi gọi `Subtract(10, 3)` và `Divide(100, 4)` | Không báo lỗi biên dịch nhưng hai tham số bị tráo chỗ cho nhau | `Subtract(10, 3) = -7`, `Divide(100, 4) = 0.04` (sai im lặng) | Protobuf chỉ gửi số thứ tự trường (`1`, `2`) trên dây chứ không gửi tên trường; tráo số thứ tự làm máy chủ đọc nhầm `a` thành `b`. |
| Gọi `MultiplicationTable` với `Number = 10` | Máy chủ từ chối vì ngoài phạm vi `1..9` | `RpcException` với `StatusCode.InvalidArgument` (`So phai tu 1 den 9.`) | `CalculatorService.MultiplicationTable` kiểm tra `request.Number < 1 || request.Number > 9` trước khi mở luồng phản hồi. |

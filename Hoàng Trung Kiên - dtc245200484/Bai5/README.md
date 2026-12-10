# BÀI 5: XÂY DỰNG ỨNG DỤNG GỌI THỦ TỤC TỪ XA BẰNG gRPC

**Sinh viên:** Hoàng Trung Kiên  
**Mã sinh viên:** dtc245200484  
**Lớp:** CNTT K23C

## 1. Giới thiệu

Bài tập này xây dựng một ứng dụng tính toán phân tán sử dụng công nghệ gRPC trên nền tảng .NET 10.

Ứng dụng gồm hai thành phần chính là máy chủ (CalcGrpcService) và máy khách (CalcGrpcClient). Máy khách gửi yêu cầu tính toán đến máy chủ thông qua gRPC, máy chủ xử lý và trả kết quả về cho máy khách.

## 2. Công nghệ sử dụng

- Ngôn ngữ lập trình: C#.
- Nền tảng: .NET 10.
- Công nghệ giao tiếp: gRPC.
- Giao thức: HTTP/2.
- Công cụ lập trình: Visual Studio Code.

## 3. Cấu trúc chương trình

```text
CalcGrpc/
├── Anh/
│   ├── B8_ServerStreaming.png
│   ├── B9_ThuNghiem_Browser.png
│   ├── B9_ThuNghiem_ServerOff.png
│   └── B9_3_ThuNghiem_InvalidNumber.png
├── src/
│   ├── CalcGrpcClient/
│   │   ├── Protos/
│   │   │   └── calculator.proto
│   │   └── Program.cs
│   └── CalcGrpcService/
│       ├── Services/
│       │   └── CalculatorService.cs
│       ├── Protos/
│       │   └── calculator.proto
│       ├── Program.cs
│       └── appsettings.json
├── .gitignore
├── CalcGrpc.slnx
└── README.md
```

## 4. Các chức năng đã thực hiện

- Xây dựng máy chủ và máy khách gRPC.
- Thực hiện các phép tính cộng, trừ, nhân và chia.
- Bổ sung chức năng tính căn bậc hai bằng thủ tục `Sqrt`.
- Xử lý lỗi khi thực hiện phép chia cho 0.
- Kiểm tra Deadline khi gọi thủ tục từ xa.
- Xử lý yêu cầu bị hủy bằng CancellationToken.
- Thực hiện Server Streaming để gửi bảng cửu chương từ máy chủ đến máy khách.
- Kiểm tra thời gian chờ của luồng dữ liệu bằng Deadline.
- Kiểm tra dữ liệu đầu vào không hợp lệ và trả về mã trạng thái gRPC phù hợp.

## 5. Cách chạy chương trình

Mở Terminal tại thư mục CalcGrpc.

**Bước 1: Khởi động máy chủ**

```powershell
dotnet run --project src/CalcGrpcService
```

Quan sát dòng `Now listening on` để biết địa chỉ và cổng máy chủ đang sử dụng.

**Bước 2: Khởi động máy khách**

Mở Terminal thứ hai và chạy:

```powershell
dotnet run --project src/CalcGrpcClient -- http://localhost:5203
```

Lưu ý: Thay `5203` bằng đúng cổng máy chủ hiển thị ở dòng `Now listening on` nếu cổng chạy khác.

## 6. Kết quả thực hiện

Chương trình đã chạy thành công với các kết quả kiểm tra:

- Add(10, 20) trả về 30.
- Multiply(7, 8) trả về 56.
- Divide(100, 4) trả về 25.
- Chia cho 0 nhận lỗi `InvalidArgument`.
- Yêu cầu hết thời gian chờ nhận lỗi `DeadlineExceeded`.
- Yêu cầu bị hủy nhận lỗi `Cancelled`.
- Server Streaming gửi thành công 10 dòng bảng cửu chương 7.
- Bảng cửu chương 9 bị dừng khi hết thời gian Deadline.
- MultiplicationTable với Number = 10 nhận lỗi `InvalidArgument`.
- Sqrt(16) trả về 4.
- Sqrt(-4) nhận lỗi `InvalidArgument` với nội dung `So am khong co can bac hai.`

## 7. Bảng phá thử

| STT | Tình huống kiểm tra | Dự đoán trước khi chạy | Kết quả thực tế |
|---|---|---|---|
| 1 | Mở địa chỉ gRPC bằng trình duyệt | Không thể gọi trực tiếp thủ tục gRPC bằng trình duyệt thông thường | Hiển thị thông báo HTTP/1.x request được gửi đến endpoint chỉ hỗ trợ HTTP/2 |
| 2 | Tắt máy chủ rồi chạy máy khách | Máy khách không thể kết nối đến máy chủ | Nhận lỗi `Unavailable`, không thể kết nối đến máy chủ |
| 3 | Gửi yêu cầu chia cho 0 | Máy chủ trả về lỗi InvalidArgument | Đã kiểm tra, nhận `InvalidArgument` |
| 4 | Gửi yêu cầu với Deadline đã hết hạn | Máy khách nhận lỗi DeadlineExceeded | Đã kiểm tra, nhận `DeadlineExceeded` |
| 5 | Gửi yêu cầu MultiplicationTable với Number = 10 | Máy chủ từ chối dữ liệu nằm ngoài phạm vi từ 1 đến 9 | Đã kiểm tra, nhận `InvalidArgument` với nội dung `So phai tu 1 den 9.` |
| 6 | Gọi Sqrt với giá trị -4 | Máy chủ từ chối giá trị âm | Đã kiểm tra, nhận `InvalidArgument` với nội dung `So am khong co can bac hai.` |

## 8. Kết luận

Qua bài tập này, em đã hiểu cách xây dựng ứng dụng giao tiếp giữa máy khách và máy chủ bằng gRPC. Em đã thực hiện được các phép tính cơ bản, xử lý lỗi RPC, kiểm tra Deadline, Cancellation và Server Streaming.

Ngoài ra, em đã bổ sung chức năng tính căn bậc hai và kiểm tra các trường hợp dữ liệu không hợp lệ. Qua đó, em hiểu rõ hơn cách các thành phần trong một ứng dụng phân tán trao đổi dữ liệu và xử lý yêu cầu với nhau.
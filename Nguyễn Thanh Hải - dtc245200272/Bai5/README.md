# Bài 5 - Phát triển ứng dụng phân tán với gRPC

## Chạy các bài

Mở terminal tại `Bai5` và chạy service/client tương ứng:

```powershell
dotnet run --project .\CalcGrpc\src\CalcGrpcService
dotnet run --project .\CalcGrpc\src\CalcGrpcClient
```

```powershell
dotnet run --project .\GrpcSubmissionSystem\src\Grading.GrpcService
dotnet run --project .\GrpcSubmissionSystem\src\Submission.GrpcApi
dotnet run --project .\GrpcSubmissionSystem\src\Submission.GrpcClient
```

Grading gRPC lắng nghe `http://localhost:5101` bằng HTTP/2; REST API lắng nghe `http://localhost:5000`. Các ca REST nằm trong [requests.http](./requests.http).

## Câu hỏi thiết kế gRPC

1. **Vì sao gRPC sử dụng Protocol Buffers?** Schema `.proto` mô tả hợp đồng và kiểu dữ liệu rõ ràng, hỗ trợ sinh mã client/server; dữ liệu nhị phân thường nhỏ hơn JSON.
2. **Khi nào chọn unary và khi nào chọn streaming?** Unary phù hợp một request/một reply; server streaming phù hợp luồng dữ liệu nhiều phần như bảng nhân, tránh gom toàn bộ kết quả trước khi gửi.
3. **Deadline và cancellation giải quyết vấn đề gì?** Deadline giới hạn thời gian chờ của lời gọi; cancellation cho phép client ngừng tác vụ không còn cần thiết. Server cần truyền token hủy xuống các thao tác chờ I/O.
4. **Vì sao lỗi nghiệp vụ nên dùng status gRPC?** Mã trạng thái như `InvalidArgument`, `DeadlineExceeded` và `Cancelled` giúp caller phân biệt lỗi giao thức/nghiệp vụ thay vì suy luận từ nội dung chuỗi.
5. **Điều gì cần cân nhắc khi thay đổi `.proto`?** Không tái sử dụng field number đã xóa; giữ tương thích schema, kiểm tra client/server được sinh lại và thống nhất phiên bản hợp đồng.

## Vai trò Server và Client

Server triển khai các service được định nghĩa trong `.proto`, xử lý RPC, kiểm tra đầu vào và trả status/reply. Client dùng mã được sinh từ `.proto` để gọi từ xa; ở bài nộp, `Submission.GrpcApi` là REST edge API đồng thời là gRPC client tới grading service. `Submission.GrpcClient` minh họa một client gRPC trực tiếp.

## Đo kích thước một request/reply

`Submission.GrpcClient` đo byte của payload JSON UTF-8 và byte Protobuf (`ToByteArray`) cho cùng một request/reply mẫu. Đo này tính payload ứng dụng, không tính HTTP/2 headers, framing, TLS hay metadata:

| Dữ liệu | Request (B) | Reply (B) | Tổng (B) |
|---|---:|---:|---:|
| JSON UTF-8 | 107 | 69 | 176 |
| Protobuf | 79 | 48 | 127 |

Đây là phép đo từ request/reply mẫu hiện có trong `Submission.GrpcClient`; kích thước phụ thuộc nội dung mẫu và cách serialize JSON.

## API biên ngoài và nội bộ

`POST /api/submissions` là API biên ngoài: REST/JSON dễ dùng từ trình duyệt, mobile hoặc công cụ HTTP, có validate body và chuyển lỗi gRPC thành HTTP 503. `GradingService` trên cổng 5101 là API nội bộ: gRPC/Protobuf phù hợp giao tiếp service-to-service có schema, HTTP/2 và deadline; không nên để client bên ngoài phụ thuộc trực tiếp vào endpoint nội bộ.

## Bảng phá thử

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| POST body không có `answerText` | HTTP 400, không phải 500 | HTTP 400 | API kiểm tra null/chuỗi trống trước khi tạo request gRPC. |
| POST `answerText` hợp lệ | HTTP 200 | HTTP 200, điểm 6 cho nội dung 24 ký tự | Request được chuyển sang Grading service và reply trả về qua REST. |
| Gọi `Divide` với `b = 0` | `InvalidArgument` | `InvalidArgument` | Service từ chối đầu vào không hợp lệ bằng status gRPC. |
| Đọc bảng nhân chậm với deadline 700 ms | Luồng dừng giữa chừng, client nhận `DeadlineExceeded` | Nhận 3 dòng rồi `DeadlineExceeded` | Mỗi dòng chờ 200 ms; deadline hủy RPC trước khi đủ 10 dòng. |
| Client hủy luồng đang đọc | Luồng dừng và client báo hủy | Nhận 1 dòng rồi `Cancelled` | Token hủy được truyền vào thao tác delay và streaming call. |

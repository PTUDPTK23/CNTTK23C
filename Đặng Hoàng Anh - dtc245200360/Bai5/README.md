# Bài 5 – gRPC (Phát triển ứng dụng phân tán)

- Họ tên: **Đặng Hoàng Anh**
- MSSV: **dtc245200360**
- Môi trường: Windows, cmd, .NET 10

## Cấu trúc

```
Bai5/
├─ CalcGrpc/                 Phần 2: máy tính gRPC (cổng 5200)
│  └─ src/CalcGrpcService, src/CalcGrpcClient
└─ GrpcSubmissionSystem/     Phần 3: EduSubmit gRPC
   ├─ src/Grading.GrpcService   (gRPC, cổng 5101)
   ├─ src/Submission.GrpcApi    (REST cổng 5000, gọi gRPC vào 5101)
   ├─ src/Submission.GrpcClient (console gọi gRPC trực tiếp, đo JSON/Protobuf)
   ├─ requests.http             (9 ca REST ở cổng 5000)
   └─ BT4/notification.proto
```

## Cách chạy

**CalcGrpc** (2 cửa sổ cmd, đứng trong thư mục `CalcGrpc`):

```bat
dotnet build
dotnet run --project src\CalcGrpcService --urls http://localhost:5200
dotnet run --project src\CalcGrpcClient -- http://localhost:5200
```

**EduSubmit gRPC** (3 cửa sổ cmd, đứng trong thư mục `GrpcSubmissionSystem`):

```bat
dotnet build GrpcSubmissionSystem.slnx
dotnet run --project src\Grading.GrpcService --urls http://localhost:5101
dotnet run --project src\Submission.GrpcApi --urls http://localhost:5000
dotnet run --project src\Submission.GrpcClient
```

(Hoặc chạy `chay-3-cua-so.bat` để mở sẵn 2 dịch vụ.) Gửi bài thử bằng `requests.http` (VS Code REST Client).

## Đã làm

| Hạng mục | Trạng thái |
|---|---|
| CalcGrpc: Add/Subtract/Multiply/Divide, lỗi, deadline, hủy | Có |
| CalcGrpc: server streaming `MultiplicationTable` | Có |
| Luyện tập: `Sqrt` (A), `Countdown` (B) | Có |
| EduSubmit: `GradeSubmission` (REST → gRPC → REST, deadline 3 s, lỗi → 503) | Có |
| **BT1** `GetSubmissionHistory` (đúng tên và số thứ tự theo đề) | Có |
| BT2 `WatchSubmissions` (server streaming) | Có |
| BT3 so sánh REST/gRPC 100 lần | Chưa làm |
| BT4 `notification.proto` | Có (chỉ viết hợp đồng) |

Sửa lỗi của code giáo trình: JSON thiếu `answerText` trước đây gây 500 `ArgumentNullException`; nay API trả **400** (kiểm tra trước khi tạo message Protobuf, vì chuỗi Protobuf không nhận `null`).

## 5 câu hỏi thiết kế gRPC (viết theo cách của mình)

1. **Ranh giới.** `Submission.GrpcApi` là cổng đối ngoại, nhận JSON từ máy khách bên ngoài. `Grading.GrpcService` nằm bên trong, chỉ `Submission.GrpcApi` gọi vào. API phải có điểm ngay để trả cho sinh viên nên dùng RPC đồng bộ (gọi rồi chờ).
2. **Thủ tục.** `GradeSubmission` dùng unary (1 yêu cầu, 1 phản hồi). BT1 thêm `GetSubmissionHistory` (unary trả danh sách), BT2 thêm `WatchSubmissions` (server streaming) vì một lần đăng ký có thể nhận nhiều bài chấm xong theo thời gian.
3. **Thông điệp.** Yêu cầu: `submission_id=1, assignment_id=2, student_id=3, answer_text=4`. Phản hồi: `submission_id=1, score=2, feedback=3, grader=4`. Số thứ tự là thứ đi trên dây nên đã phát hành thì không đổi, muốn thêm thì thêm trường mới với số mới.
4. **Lỗi và thời gian.** Mỗi lời gọi nội bộ có deadline 3 giây và nhận `HttpContext.RequestAborted` để hủy khi người dùng bỏ đi. Dịch vụ chấm tắt hoặc quá hạn thì bắt `RpcException` và trả **503**, không để lộ thành 500.
5. **Kết nối.** `GrpcChannel` tới `http://localhost:5101`, đọc từ khóa `GradingUrl` trong `appsettings.json` thay vì ghi cứng. Tệp `.proto` đặt trong `Grading.GrpcService`; API và console trỏ tới cùng tệp đó nên chỉ có một bản hợp đồng.

## Vì sao `GrpcServices="Server"` và `"Client"`

Từ một tệp `.proto`, `Grpc.Tools` sinh các lớp message cho cả hai phía, còn phần dịch vụ thì khác nhau. Phía **máy chủ** cần lớp cơ sở `GradingServiceBase` để **kế thừa** và viết nghiệp vụ, nên khai `GrpcServices="Server"`. Phía **máy khách** cần `GradingServiceClient` để **gọi**, nên khai `GrpcServices="Client"`. `Submission.GrpcApi` là một Web API nhưng lại là máy khách gRPC, nên nó khai `Client`; nếu khai nhầm `Server` thì build lỗi vì không có `GradingServiceClient`.

## API bên ngoài và API bên trong

- **Bên ngoài (client-facing):** REST + JSON, cổng 5000. Trình duyệt, điện thoại, REST Client gọi được; ưu tiên dễ dùng, dễ gỡ lỗi, tương thích ngược.
- **Bên trong (internal):** gRPC + Protobuf, cổng 5101, chỉ nói HTTP/2. Ưu tiên gọn, nhanh, kiểu dữ liệu chặt (kiểm tra lúc biên dịch), có streaming. Trình duyệt mở thẳng cổng này sẽ nhận 400.
- Luồng đầy đủ: JSON → record C# (`SubmitAssignmentRequest`) → message Protobuf (`GradeSubmissionRequest`) → gRPC sang dịch vụ chấm → `GradeSubmissionReply` → record `SubmissionResult` → JSON trả về.

## Bảng số đo JSON / Protobuf

Chạy `dotnet run --project src\Submission.GrpcClient` (khi dịch vụ chấm đang chạy) rồi chép số thật vào cột "Máy mình".

| Đo | JSON | Protobuf | Máy mình (điền sau khi chạy) |
|---|---|---|---|
| Nội dung 1 yêu cầu (bài giảng) | 134 B | 79 B (gồm 5 B khung) | JSON ___ / Protobuf ___ |
| Nội dung 1 phản hồi (bài giảng) | 127 B | 84 B | JSON ___ / Protobuf ___ |

**Giải thích:** Protobuf nhỏ hơn vì không gửi tên trường (`submissionId`, `studentId`…), chỉ gửi số thứ tự trường và giá trị. Phần lớn yêu cầu là câu trả lời 60 ký tự, hai bên đều phải gửi, nên mức giảm khoảng 40% chứ không phải 90%. Với gói nhỏ chạy cùng máy, gRPC không nhất thiết nhanh hơn REST; lợi thế tốc độ rõ khi qua mạng thật, gọi song song, thông điệp lớn hoặc streaming.

## Phá thử (cột "Dự đoán" viết trước, "Kết quả thật" điền sau khi chạy)

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt Grading.GrpcService rồi POST bài | API trả 503 (gRPC Unavailable) | ___ | Dịch vụ nội bộ không bắt máy, API biên báo rõ bằng 503 |
| Mở `http://localhost:5101` bằng trình duyệt | 400, báo chỉ nhận HTTP/2 | ___ | Trình duyệt dùng HTTP/1.1, dịch vụ gRPC chỉ nói HTTP/2 |
| Xóa khối `Kestrel` trong appsettings của Grading | API trả 503 (Internal, HTTP_1_1_REQUIRED) | ___ | Không có TLS thì Kestrel phải được ép `Http2` |
| Đổi số thứ tự trường trong `.proto` phía máy khách | Dữ liệu sai nhưng không báo lỗi | ___ | Trên dây chỉ có số thứ tự, tên không đi trên dây |
| JSON thiếu `answerText` | 400 (đã sửa), trước đây 500 | ___ | Chuỗi Protobuf không nhận `null`, nên kiểm tra ở API biên |
| `GrpcServices="Server"` trong Submission.GrpcApi | Lỗi build: không có `GradingServiceClient` | ___ | `Server` chỉ sinh lớp cơ sở, không sinh client |

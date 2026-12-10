# Bài 5 – Giao tiếp giữa các dịch vụ với gRPC

Môn: Phát triển ứng dụng phân tán · Giảng viên: TS. Dương Thu Mây

## Cấu trúc thư mục

```
Bai5/
├─ CalcGrpc/                  Phần 2: máy tính gRPC (cổng 5088)
│  └─ src/CalcGrpcService, src/CalcGrpcClient
├─ GrpcSubmissionSystem/      Phần 3: EduSubmit gRPC
│  ├─ requests.http           ≥ 6 ca REST ở cổng 5000
│  └─ src/
│     ├─ Grading.GrpcService  gRPC server, cổng 5101 (HTTP/2)
│     ├─ Submission.GrpcApi   REST cổng 5000, là máy khách gRPC
│     └─ Submission.GrpcClient  console gọi gRPC trực tiếp, đo JSON/Protobuf
├─ Minhchung/                 log + ảnh chụp kết quả chạy thật
├─ Minh_chung_Bai5_tong_hop.docx       tài liệu minh chứng (ảnh kết quả chạy)
└─ README.md
```

## Cách chạy

```powershell
# CalcGrpc
cd CalcGrpc
dotnet build CalcGrpc.slnx
dotnet run --project src/CalcGrpcService --urls http://localhost:5088      # cửa sổ 1
dotnet run --project src/CalcGrpcClient -- http://localhost:5088           # cửa sổ 2

# EduSubmit
cd GrpcSubmissionSystem
dotnet build GrpcSubmissionSystem.slnx
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101  # cửa sổ 1
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000   # cửa sổ 2
Invoke-RestMethod -Method Post -Uri http://localhost:5000/api/submissions -ContentType "application/json" -Body '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101    # gọi gRPC trực tiếp + BT1 + đo byte
dotnet run --project src/Submission.GrpcClient -- http://localhost:5101 watch SV001 9   # BT2
```

## Kết quả đã chạy

| Mục | Kết quả |
|---|---|
| `dotnet build` | 0 lỗi, 0 cảnh báo (cả hai solution) |
| CalcGrpc | Add=30, Multiply=56, Divide=25; Divide(10,0) → InvalidArgument; deadline → DeadlineExceeded; hủy → Cancelled; bảng cửu chương 7 đủ 10 dòng; luồng deadline 700 ms bị cắt sau 4 dòng |
| Luyện tập | Sqrt(16)=4, Sqrt(-4) → InvalidArgument; Countdown(5) deadline 2,5 s nhận 3 phần tử rồi DeadlineExceeded |
| EduSubmit | POST :5000 → `score 8`, `grader Grading.GrpcService`; log `[Grading] cham bai ...` ở dịch vụ chấm |
| BT1 | `GetSubmissionHistory` trả danh sách theo `student_id`; rỗng → InvalidArgument |
| BT2 | `WatchSubmissions` chỉ đẩy bài của đúng sinh viên; hết deadline thì luồng đóng |

Ảnh minh chứng: `Minh_chung_Bai5_tong_hop.docx` và `Minhchung/img/`.

## 5 câu hỏi thiết kế gRPC (EduSubmit)

1. **Ranh giới.** `Submission.GrpcApi` (nội bộ) gọi `Grading.GrpcService`; bên ngoài chỉ thấy REST. API cần điểm để trả ngay cho sinh viên nên dùng RPC đồng bộ (gọi và chờ).
2. **Thủ tục.** `GradeSubmission` là unary. Bài tập thêm `GetSubmissionHistory` (unary, trả danh sách `repeated`) và `WatchSubmissions` (server streaming, vì đăng ký một lần rồi nhận nhiều cập nhật).
3. **Thông điệp.** Vào: `submission_id=1, assignment_id=2, student_id=3, answer_text=4`. Ra: `submission_id=1, score=2, feedback=3, grader=4`. Số thứ tự là định danh nhị phân trên dây nên không được đổi sau khi phát hành.
4. **Lỗi và thời gian.** Deadline 3 giây cho mỗi lời gọi nội bộ, truyền `HttpContext.RequestAborted` để hủy khi người dùng bỏ đi. `RpcException` được bắt và đổi thành HTTP 503 (không để lộ 500). Dữ liệu sai → `InvalidArgument`.
5. **Kết nối.** `GrpcChannel` tới `http://localhost:5101`, đọc từ `appsettings.json` khóa `GradingUrl`. Tệp `.proto` đặt trong `Grading.GrpcService/Protos`; API và console tham chiếu tới nó với `GrpcServices="Client"`.

## Vì sao có `GrpcServices="Server"` và `"Client"`

Cùng một `grading.proto` nhưng mỗi phía cần mã khác nhau. `Server` sinh lớp cơ sở `GradingServiceBase` để dịch vụ chấm **kế thừa** và viết nghiệp vụ. `Client` sinh `GradingServiceClient` để API và console **gọi**. Máy khách trỏ thẳng tới tệp `.proto` của máy chủ (`..\Grading.GrpcService\Protos\grading.proto`) nên chỉ có một bản hợp đồng; sửa một chỗ thì cả hai phía build lại theo. Mã sinh nằm trong `obj/`, không sửa và không commit.

## Số đo JSON và Protobuf (chạy thật)

| Đo | REST/JSON | gRPC/Protobuf | Ghi chú |
|---|---|---|---|
| Yêu cầu | 134 B | 79 B (59%) | Protobuf bỏ tên trường, chỉ gửi số thứ tự + giá trị (+5 B khung gRPC) |
| Phản hồi | 127 B | 84 B | |
| Tổng một lần gọi | 261 B | 163 B (62%) | |

Giải thích: JSON gửi lặp tên trường (`submissionId`, `assignmentId`...) ở mỗi lần gọi, còn Protobuf chỉ gửi tag số. Con số trên chỉ đo nội dung gói tin; header HTTP/2 làm khoảng cách hẹp lại khi tính cả byte trên socket, và với gói nhỏ chạy cùng máy thì gRPC không tự nhiên nhanh hơn. Lợi thế tốc độ chỉ rõ qua mạng thật, gọi song song, thông điệp lớn hoặc streaming.

## API bên ngoài và bên trong

- **Bên ngoài (client-facing):** `Submission.GrpcApi`, REST + JSON, cổng 5000. Ưu tiên dễ dùng, dễ khám phá, gọi được từ trình duyệt/PowerShell, tương thích ngược.
- **Bên trong (internal):** `Grading.GrpcService`, gRPC + Protobuf, cổng 5101. Ưu tiên gọn, kiểu dữ liệu chặt (kiểm tra lúc biên dịch), có streaming. Không ai bên ngoài gọi thẳng; trình duyệt mở 5101 nhận `400 HTTP/1.x request was sent to an HTTP/2 only endpoint`.
- `Submission.GrpcApi` đứng ở biên: nhận JSON, đổi sang Protobuf, gọi gRPC, đổi kết quả về JSON. REST vẫn giữ cửa trước, gRPC lo việc phía sau.

## Phá thử

> Cột "Dự đoán" là điều dự đoán theo lý thuyết bài giảng trước khi chạy; cột "Kết quả thật" lấy từ lần chạy thực tế (xem ảnh trong `Minh_chung_Bai5_tong_hop.docx`).

### CalcGrpc

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Mở `http://localhost:5088` bằng trình duyệt | Bị từ chối | `400 An HTTP/1.x request was sent to an HTTP/2 only endpoint` | Máy chủ chỉ nói HTTP/2 |
| Xóa khối `Kestrel` trong `appsettings.json` | Máy khách không gọi được | `Internal ... HTTP_1_1_REQUIRED` | Không TLS thì phải ép `Http2` |
| Tắt máy chủ rồi chạy máy khách | Lỗi kết nối | `Unavailable "Error connecting to subchannel."` | Máy chủ không bắt máy |
| `.proto` máy khách đổi số: `a = 2; b = 1` | Kết quả sai im lặng | `Subtract(10,3) = -7`, `Divide(100,4) = 0.04` | Trên dây chỉ có số thứ tự |
| `.proto` máy khách đổi tên: `so_thu_nhat = 1` | Vẫn đúng | `Subtract(10,3) = 7` | Tên không đi trên dây |
| `MultiplicationTable` với `Number = 10` | Bị từ chối | `InvalidArgument "So phai tu 1 den 9."` | Máy chủ kiểm tra dữ liệu vào |
| Đổi rpc `Add` thành `Cong` ở máy chủ | Lỗi build | `CS0115 no suitable method found to override` | Lệch hợp đồng lộ ra lúc biên dịch |

### EduSubmit

| Thao tác | Dự đoán | Kết quả thật | Giải thích |
|---|---|---|---|
| Tắt dịch vụ chấm rồi gửi bài | 503 | `503 ... gRPC DeadlineExceeded` (xem ghi chú) | Dịch vụ nội bộ chết, API biên báo rõ, không trả 500 |
| `GradingUrl` trỏ cổng 5999 | 503 | `503 ... gRPC DeadlineExceeded` | Sai địa chỉ nội bộ |
| Dịch vụ chấm thiếu `Http2` | 503 | `503 ... gRPC Internal HTTP_1_1_REQUIRED` | Thiếu `Protocols: Http2` |
| JSON thiếu `answerText` | 500 (lỗi giáo trình) | Sau khi sửa: `400 Can co studentId va answerText.` | Chuỗi Protobuf không nhận `null`; kiểm tra ở API biên |
| JSON hỏng / thiếu Content-Type / GET | 400 / 415 / 405 | 400 / 415 / 405 | Phần REST giống Bài 2 |
| Mở `http://localhost:5101` bằng trình duyệt | 400 | `400 HTTP/1.x ... HTTP/2 only` | Dịch vụ nội bộ không phục vụ trình duyệt |

> Ghi chú: giáo trình ghi `Unavailable`, nhưng ở máy này (kênh dùng chung đăng ký bằng DI, deadline 3 giây) lỗi nhận được là `DeadlineExceeded`. Cả hai đều bị bắt bởi `RpcException` và đổi thành 503.

## Lỗi của code giáo trình đã sửa

Gửi JSON thiếu `answerText` làm Protobuf ném `ArgumentNullException` (HTTP 500). Đã thêm kiểm tra ở `Submission.GrpcApi/Program.cs`: thiếu `answerText` hoặc `studentId` thì trả 400.

## Gợi ý commit theo bước (≥ 8 commit)

```
Bai5 - B1: tao solution CalcGrpc
Bai5 - B2-B3: calculator.proto va sinh ma
Bai5 - B4-B6: CalculatorService va may khach goi unary
Bai5 - B7-B8: loi, deadline, huy, server streaming
Bai5 - LT: Sqrt va Countdown
Bai5 - E1: tao solution EduSubmit
Bai5 - E2: grading.proto
Bai5 - E3: Grading.GrpcService
Bai5 - E4-E5: Submission.GrpcApi goi gRPC
Bai5 - E7: Submission.GrpcClient do JSON/Protobuf
Bai5 - E8: pha thu, BT1 GetSubmissionHistory, BT2 WatchSubmissions
Bai5 - requests.http, README, minh chung
```


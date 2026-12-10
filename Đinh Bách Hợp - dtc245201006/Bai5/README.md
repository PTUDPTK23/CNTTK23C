# Bài 5 - Giao tiếp giữa các dịch vụ với gRPC

Thư mục này gồm:

- `CalcGrpc/`: máy tính gRPC (Phần 2), máy chủ cổng 5200.
- `GrpcSubmissionSystem/`: EduSubmit gRPC (Phần 3), gồm `Grading.GrpcService` (cổng 5101), `Submission.GrpcApi` (cổng 5000) và `Submission.GrpcClient` (console).
- `requests.http`: 7 ca thử phần REST ở cổng 5000.

## Cách chạy EduSubmit

Mở ba terminal, đứng ở thư mục `GrpcSubmissionSystem`:

```powershell
# Terminal 1
dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
# Terminal 2
dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
# Terminal 3 (gọi gRPC trực tiếp, đo kích thước, thử BT1)
dotnet run --project src/Submission.GrpcClient
```

![Chạy ba cửa sổ](images/phan3buoc6.png)

---

## 1. Năm câu hỏi thiết kế gRPC cho EduSubmit

1. **Ranh giới.** `Submission.GrpcApi` là cổng ngoài, nhận JSON từ máy khách. Nó gọi `Grading.GrpcService` ở bên trong. Vì API cần điểm ngay để trả cho sinh viên nên dùng gọi đồng bộ (gọi rồi chờ kết quả).
2. **Thủ tục.** `GradeSubmission` là unary (một yêu cầu, một phản hồi). BT1 thêm `GetSubmissionHistory`, cũng là unary.
3. **Thông điệp.** Vào: `submission_id = 1`, `assignment_id = 2`, `student_id = 3`, `answer_text = 4`. Ra: `submission_id = 1`, `score = 2`, `feedback = 3`, `grader = 4`.
4. **Lỗi và thời gian.** Mỗi lời gọi có deadline 3 giây. Nếu dịch vụ chấm tắt hoặc quá hạn thì `RpcException` bị bắt lại và API trả `503` cho máy khách, không để lộ lỗi 500.
5. **Kết nối.** `GrpcChannel` trỏ tới `http://localhost:5101`, địa chỉ đọc từ `appsettings.json` (khóa `GradingUrl`). Tệp `grading.proto` nằm trong `Grading.GrpcService`, API và console tham chiếu tới đúng tệp đó.

## 2. Vì sao `GrpcServices="Server"` và `GrpcServices="Client"`

Cả hai phía dùng chung **một** tệp `grading.proto`, nhưng mỗi phía cần mã khác nhau:

- `GrpcServices="Server"` (trong `Grading.GrpcService`) sinh lớp cơ sở `GradingServiceBase`. Dịch vụ chấm kế thừa lớp này và `override` các thủ tục.
- `GrpcServices="Client"` (trong `Submission.GrpcApi` và `Submission.GrpcClient`) sinh lớp `GradingServiceClient`. Bên gọi dùng lớp này để gọi như gọi hàm.
- Nếu `Submission.GrpcApi` khai báo nhầm `"Server"` thì build lỗi vì không có `GradingServiceClient`. Lớp message được sinh cho cả hai phía.

## 3. API hướng máy khách và API nội bộ

```
Trình duyệt / PowerShell  --REST + JSON-->  Submission.GrpcApi (:5000)  --gRPC + Protobuf-->  Grading.GrpcService (:5101)
        JSON  ->  record C#  ->  GradeSubmissionRequest  ->  (xử lý)  ->  GradeSubmissionReply  ->  JSON
```

- **Ranh giới ngoài** (REST/JSON, cổng 5000): máy khách gọi vào, ưu tiên dễ dùng, dễ thử bằng trình duyệt hoặc REST Client.
- **Ranh giới trong** (gRPC/Protobuf, cổng 5101): chỉ dịch vụ gọi dịch vụ, ưu tiên gọn, kiểu dữ liệu chặt, có thể streaming.
- Trình duyệt mở `http://localhost:5101` nhận lỗi 400 vì dịch vụ chấm chỉ nói HTTP/2, nên người ngoài không gọi thẳng vào được.

![Trình duyệt mở cổng 5101](images/phan3buoc3web.png)

## 4. Số đo JSON và Protobuf

Cùng một bài nộp (`SV001`, câu trả lời 60 ký tự), đo bằng `Submission.GrpcClient`:

| Đo       | JSON (REST) | Protobuf (gRPC) |
| -------- | ----------- | --------------- |
| Yêu cầu  | 134 byte    | 79 byte         |
| Phản hồi | 127 byte    | 84 byte         |
| Tổng     | 261 byte    | 163 byte        |

Protobuf nhỏ hơn khoảng **38%**. Protobuf tính cả 5 byte khung gRPC của mỗi thông điệp.

**Giải thích:** JSON gửi lại tên trường (`submissionId`, `studentId`...) trong mọi lần gọi. Protobuf không gửi tên trường, chỉ gửi số thứ tự trường và giá trị, nên gọn hơn. Mức chênh không quá lớn vì phần lớn dung lượng là nội dung câu trả lời (chuỗi), mà chuỗi thì cả hai định dạng đều phải gửi nguyên.

Chỉ so kích thước nội dung. Mình chưa đo thời gian, và gọi gRPC không tự động nhanh hơn REST với gói nhỏ chạy cùng máy.

![Số đo kích thước](images/phan3buoc7.png)

## 5. BT1 - `GetSubmissionHistory`

Hợp đồng thêm vào `grading.proto` đúng tên và số thứ tự theo đề:

- `HistoryRequest { string student_id = 1; }`
- `HistoryReply { string student_id = 1; repeated GradeRecord records = 2; }`
- `GradeRecord { submission_id = 1, assignment_id = 2, student_id = 3, score = 4, feedback = 5, graded_at = 6 }`

Dịch vụ chấm lưu mỗi lần chấm vào `GradeStore` (lưu trong bộ nhớ). `GetSubmissionHistory` trả danh sách bài đã chấm của sinh viên, và ném `InvalidArgument` khi `student_id` rỗng.

![Kết quả BT1](images/phan3buoc_bt1.png)

## 6. Phá thử CalcGrpc

| Thao tác                                  | Dự đoán                | Kết quả thật                                                                                  | Giải thích                                                                                         |
| ----------------------------------------- | ---------------------- | --------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| Mở http://localhost:5200 bằng trình duyệt | (điền dự đoán của bạn) | Trình duyệt hiện: "An HTTP/1.x request was sent to an HTTP/2 only endpoint."                  | Máy chủ chỉ nói HTTP/2, trình duyệt gửi HTTP/1.1                                                   |
| Xóa khối "Kestrel" trong appsettings.json | (điền dự đoán của bạn) | `RpcException StatusCode=Internal`, HTTP/2 error code `HTTP_1_1_REQUIRED`                     | Chạy `http://` không có TLS thì Kestrel mặc định không nhận HTTP/2, phải ép `"Protocols": "Http2"` |
| Tắt máy chủ rồi chạy máy khách            | (điền dự đoán của bạn) | `RpcException StatusCode=Unavailable`, Error connecting to subchannel (SocketException 10061) | Máy chủ không chạy nên không ai nhận kết nối                                                       |
| Đổi `rpc Add` thành `rpc Cong` ở .proto   | (điền dự đoán của bạn) | `error CS0115: ... Add ... no suitable method found to override`, build failed                | Hợp đồng và lớp dịch vụ lệch nhau, lỗi lộ ra lúc biên dịch                                         |

![Trình duyệt 5200](images/phan2phathu0.png)
![Xóa Kestrel](images/phan2phathu1.png)
![Tắt máy chủ](images/phan2phathu2.png)
![Đổi Add thành Cong](images/phan2phathu3.png)

## 7. Phá thử EduSubmit

| Thao tác                                    | Dự đoán                | Kết quả thật                                              | Giải thích                                                          |
| ------------------------------------------- | ---------------------- | --------------------------------------------------------- | ------------------------------------------------------------------- |
| Gửi JSON thiếu `answerText` (trước khi sửa) | (điền dự đoán của bạn) | `500` `ArgumentNullException`                             | Chuỗi Protobuf không nhận `null`, đây là lỗi thật của mã giáo trình |
| Gửi JSON thiếu `answerText` (sau khi sửa)   | (điền dự đoán của bạn) | `400` `{"error":"Thieu studentId hoac answerText."}`      | API kiểm tra dữ liệu trước khi gọi gRPC                             |
| Tắt `Grading.GrpcService` rồi gửi bài       | (điền dự đoán của bạn) | `503` `gRPC Unavailable: Error connecting to subchannel.` | Dịch vụ nội bộ chết, API biên báo rõ cho máy khách                  |
| Xóa khối Kestrel của Grading                | (điền dự đoán của bạn) | API trả `503`, `gRPC Internal ... HTTP_1_1_REQUIRED`      | Thiếu `Protocols: Http2`                                            |

![Thiếu answerText trước khi sửa](images/phan3buoc8_ca1.png)
![Thiếu answerText sau khi sửa](images/phan3buoc8_ca1_sua.png)
![Tắt dịch vụ chấm](images/phan3buoc8_ca3.png)
![Xóa Kestrel của Grading](images/phan3buoc8_ca4.png)

### Lỗi đã sửa

Ca thiếu `answerText` là lỗi thật của mã giáo trình. Đã thêm kiểm tra ở đầu `MapPost` trong `Submission.GrpcApi/Program.cs`: thiếu `studentId` hoặc `answerText` thì trả `400`.

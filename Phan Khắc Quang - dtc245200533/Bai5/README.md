# Bài 5 – Giao tiếp dịch vụ nội bộ bằng gRPC (.NET 10)

- **Sinh viên**: Phan Khắc Quang
- **MSSV**: `DTC245200533`
- **Lớp**: CNTT K23C – Học phần Phát triển ứng dụng phân tán

---

## 1. Cấu trúc thư mục `Bai5`

```text
Bai5/
├─ CalcGrpc/                             # Phần 1: Calculator gRPC (4 phép unary + server streaming + deadline/hủy)
│  ├─ CalcGrpc.slnx
│  └─ src/
│     ├─ CalcGrpcService/                # Máy chủ gRPC (cổng 5200, HTTP/2)
│     └─ CalcGrpcClient/                 # Máy khách console
├─ GrpcSubmissionSystem/                 # Phần 2: EduSubmit REST -> gRPC + BT1, BT2, BT4
│  ├─ GrpcSubmissionSystem.slnx
│  ├─ requests.http                      # 8 ca kiểm thử REST cổng 5000 (kèm ghi chú ca 503)
│  └─ src/
│     ├─ Grading.GrpcService/            # Dịch vụ chấm bài gRPC nội bộ (cổng 5101, HTTP/2)
│     │  └─ Protos/
│     │     ├─ grading.proto             # Hợp đồng chấm bài + BT1 GetSubmissionHistory + BT2 WatchSubmissions
│     │     └─ notification.proto        # BT4: Hợp đồng thông báo (unary + server streaming + enum)
│     ├─ Submission.GrpcApi/             # API biên REST/JSON (cổng 5000) gọi gRPC :5101
│     └─ Submission.GrpcClient/          # Máy khách gRPC trực tiếp (:5101) đo JSON/Protobuf + test BT1, BT2
├─ MinhChung_Bai5_CalcGrpc_Anh.docx      # Ảnh chụp màn hình minh chứng các bước chạy thật
└─ README.md
```

---

## 2. Hướng dẫn chạy kiểm thử

### 2.1. Chạy `CalcGrpc` (2 tiến trình)
- **Terminal 1 (máy chủ gRPC, cổng 5200)**:
  ```powershell
  cd CalcGrpc
  dotnet run --project src/CalcGrpcService --urls http://localhost:5200
  ```
- **Terminal 2 (máy khách console)**:
  ```powershell
  cd CalcGrpc
  dotnet run --project src/CalcGrpcClient -- http://localhost:5200
  ```
  Kết quả: chạy đủ 4 phép (`Add`, `Multiply`, `Divide(100,4)=25`, `Divide(10,0) -> InvalidArgument`), `DeadlineExceeded`, `Cancelled`, server streaming bảng cửu chương 7 (10 dòng) và bảng 9 có deadline 700 ms (nhận 4 dòng rồi dừng báo `DeadlineExceeded`).

### 2.2. Chạy `GrpcSubmissionSystem` (3 tiến trình)
- **Terminal 1 (dịch vụ chấm bài gRPC nội bộ, cổng 5101)**:
  ```powershell
  cd GrpcSubmissionSystem
  dotnet run --project src/Grading.GrpcService --urls http://localhost:5101
  ```
- **Terminal 2 (API biên REST/JSON, cổng 5000)**:
  ```powershell
  cd GrpcSubmissionSystem
  dotnet run --project src/Submission.GrpcApi --urls http://localhost:5000
  ```
- **Terminal 3 (chạy các ca trong `requests.http` hoặc gọi client gRPC trực tiếp)**:
  ```powershell
  cd GrpcSubmissionSystem
  dotnet run --project src/Submission.GrpcClient -- http://localhost:5101
  ```

---

## 3. Trả lời 5 câu hỏi thiết kế gRPC

1. **Vai trò của Client Stub và Server Stub trong gRPC?**
   - Từ một tệp hợp đồng `.proto` duy nhất, `Grpc.Tools` sinh ra **Client Stub** (`GradingServiceClient`, `CalculatorClient`) và **Server Stub** (`GradingServiceBase`, `CalculatorBase`).
   - Client gọi dịch vụ từ xa như gọi hàm cục bộ (`await client.GradeSubmissionAsync(req)`), stub tự lo tuần tự hóa Protobuf, đóng khung gRPC, gửi qua HTTP/2 và giải mã phản hồi. Server chỉ cần kế thừa lớp `XxxBase` và viết logic nghiệp vụ.

2. **gRPC khác RPC cổ điển ở ba trụ cột nào?**
   - **HTTP/2**: ghép kênh (multiplexing) nhiều yêu cầu trên một kết nối TCP, nén header (HPACK), hỗ trợ truyền hai chiều (streaming).
   - **Protocol Buffers (Protobuf)**: định dạng nhị phân nhỏ gọn, có lược đồ kiểu tĩnh chặt chẽ (`.proto`).
   - **Bốn kiểu gọi chuẩn hóa**: Unary, Server streaming, Client streaming, Bidirectional streaming — kèm sẵn `StatusCode`, `deadline` và `CancellationToken`.

3. **Ý nghĩa của số thứ tự trường (field number) trong `.proto` và vì sao không được tùy tiện thay đổi?**
   - Khi tuần tự hóa nhị phân, Protobuf **không gửi tên trường** mà chỉ gửi **số thứ tự trường** (`1`, `2`, `3`...).
   - Nếu đổi số thứ tự trường sau khi triển khai, máy khách cũ và máy chủ mới sẽ ánh xạ sai dữ liệu hoặc giải mã lỗi. Khi cần nâng cấp phải thêm trường mới với số mới và đánh dấu `reserved` cho số cũ.

4. **Vì sao trình duyệt không gọi thẳng `Grading.GrpcService` (`:5101`)?**
   - `Grading.GrpcService` chạy thuần HTTP/2 không TLS (h2c) và trao đổi dữ liệu nhị phân Protobuf — trình duyệt gửi HTTP/1.1 sẽ nhận lỗi `400`.
   - Về kiến trúc, dịch vụ chấm bài là **API nội bộ**, không nên lộ trực tiếp ra ngoài; cần có API biên (`Submission.GrpcApi`) kiểm soát xác thực, kiểm tra đầu vào và chuyển đổi JSON ↔ Protobuf.

5. **Vì sao `GrpcServices="Server"` và `GrpcServices="Client"` khác nhau? Vì sao `Submission.GrpcApi` là web project nhưng khai báo `Client`?**
   - `GrpcServices="Server"` chỉ sinh lớp cơ sở `XxxBase` (để máy chủ kế thừa và cài đặt xử lý).
   - `GrpcServices="Client"` chỉ sinh lớp `XxxClient` (để phía gọi tạo stub và gọi RPC).
   - `Submission.GrpcApi` là ứng dụng web phục vụ **REST/JSON** cho bên ngoài, nhưng trong giao tiếp gRPC nội bộ nó đóng vai trò **người gọi** tới `Grading.GrpcService`, nên phải cài bộ gói máy khách (`Google.Protobuf`, `Grpc.Net.Client`, `Grpc.Tools`) và khai báo `GrpcServices="Client"`.

---

## 4. Kiến trúc API biên ngoài và API nội bộ

```text
[Client / Browser / REST Client]
        │  HTTP/1.1 + JSON (API biên ngoài)
        ▼
[Submission.GrpcApi :5000]  ── đăng ký Singleton GrpcChannel + GradingServiceClient
        │  HTTP/2 + Protobuf (API nội bộ, deadline 3s)
        ▼
[Grading.GrpcService :5101] ── chấm điểm + lưu GradingStore + phát Channel (BT2)
```

- **Biên ngoài (REST/JSON)**: thân thiện với trình duyệt, dễ kiểm thử bằng `requests.http`/Postman, trả mã HTTP chuẩn (`200`, `400`, `503`).
- **Nội bộ (gRPC/Protobuf)**: hợp đồng chặt chẽ sinh mã tự động, truyền dữ liệu nhị phân gọn nhẹ, có deadline lan truyền và streaming. Khi dịch vụ nội bộ gặp sự cố (`RpcException`), API biên bắt lỗi và trả `503 Service Unavailable` rõ ràng thay vì để treo kết nối.

---

## 5. Bảng số đo kích thước JSON vs Protobuf (đo thật từ `Submission.GrpcClient`)

Câu trả lời thử nghiệm: `"gRPC dung hop dong .proto de tao client stub va server stub."` (`submissionId = 1001`, `assignmentId = 1`, `studentId = "SV001"`).

| Thành phần | REST / JSON | gRPC / Protobuf (gồm 5 byte khung gRPC) | Tỷ lệ Protobuf / JSON |
| :--- | :---: | :---: | :---: |
| Nội dung 1 yêu cầu (`Request`) | **134 byte** | **79 byte** | **59%** |
| Nội dung 1 phản hồi (`Reply`) | **127 byte** | **84 byte** | **66%** |
| **Tổng 1 cặp yêu cầu + phản hồi** | **261 byte** | **163 byte** | **62%** |

- **Chuỗi hex Protobuf thật đo được**: `08E90710011A055356303031223C6752...`
- **Giải thích**:
  - Protobuf nhỏ gọn hơn rõ rệt vì **bỏ hoàn toàn tên trường** (`"submissionId"`, `"assignmentId"`, `"studentId"`, `"answerText"`), thay bằng thẻ định danh 1 byte (field number + wire type) và mã hóa số nguyên dạng Varint.
  - Phần nội dung chuỗi văn bản (`answerText`, `feedback`) chiếm phần lớn kích thước nên không thể nén về 0; ngoài ra trên cùng máy cục bộ với gói nhỏ, gRPC không tự động nhanh hơn REST mà lợi thế thể hiện rõ khi gọi qua mạng thật, gọi song song (multiplexing HTTP/2), thông điệp lớn hoặc streaming.

---

## 6. Bài tập mở rộng đã cài đặt (BT1, BT2, BT4)

- **BT1 – `GetSubmissionHistory` (bắt buộc)**:
  - Khai báo đúng tên và số thứ tự trường trong `grading.proto` (`HistoryRequest`, `HistoryReply`, `GradeRecord` với 6 trường `1..6`).
  - `GradingStore` lưu lại các bản ghi đã chấm; gọi `GetSubmissionHistory` với `student_id` rỗng trả về `StatusCode.InvalidArgument ("Thieu student_id.")`.
  - Hỗ trợ gọi trực tiếp qua gRPC (`Submission.GrpcClient`) và qua REST (`GET /api/submissions/history/{studentId}`).
- **BT2 – `WatchSubmissions` (server streaming)**:
  - Dùng `System.Threading.Channels.Channel<GradeRecord>` trong `GradingStore` để phát sự kiện bài vừa chấm cho đúng `student_id` đang lắng nghe; hủy luồng gọn gàng qua `context.CancellationToken`.
  - **Khác biệt khi gỡ lỗi so với unary**: ở unary lỗi trả về ngay khi `await`, còn với server streaming lỗi hoặc hủy (`DeadlineExceeded` / `Cancelled`) có thể xảy ra **giữa luồng** sau khi đã nhận được một số bản ghi; cần đặt breakpoint trong vòng `await foreach` và theo dõi log đồng thời cả 2 tiến trình.
- **BT4 – `notification.proto`**:
  - Đặt tại `src/Grading.GrpcService/Protos/notification.proto`, gồm `SendNotification` (unary – cần xác nhận đã gửi kèm `notification_id`), `WatchNotifications` (server streaming – mở 1 lần để nhận nhiều thông báo theo thời gian thực) và `enum NotificationKind` có giá trị `0` (`NOTIFICATION_KIND_UNSPECIFIED = 0`) theo chuẩn proto3.

---

## 7. Bảng phá thử (7 ca)

| # | Thao tác phá thử | Dự đoán | Kết quả thật | Giải thích |
| :-: | :--- | :--- | :--- | :--- |
| 1 | Tắt cửa sổ `Grading.GrpcService` (`:5101`) rồi gửi `POST :5000/api/submissions` | API không gọi được gRPC và báo lỗi 503 | Trả **503 Service Unavailable** (`gRPC Unavailable: Error connecting to subchannel.`) | Dịch vụ nội bộ ngưng hoạt động; API biên bắt `RpcException` và trả `ProblemDetails` 503 rõ ràng |
| 2 | Gửi `POST /api/submissions` thiếu trường `answerText` | Bản gốc giáo trình ném `500 ArgumentNullException` vì chuỗi Protobuf không nhận `null` | Sau khi sửa kiểm tra đầu vào trong `Submission.GrpcApi`: trả **400 Bad Request** (`{"error":"Thieu answerText."}`) | Protobuf cấm gán `null` cho trường `string`; kiểm tra `request.AnswerText is null` ở API biên chặn lỗi sớm và trả mã 400 chuẩn REST |
| 3 | Gửi `POST /api/submissions` với JSON hỏng (thiếu dấu ngoặc kép) | ASP.NET Core từ chối giải mã JSON | Trả **400 Bad Request** | Tầng Minimal API kiểm tra định dạng JSON trước khi vào handler |
| 4 | Xóa khối `"Kestrel": { "EndpointDefaults": { "Protocols": "Http2" } }` trong `Grading.GrpcService/appsettings.json` | gRPC không thương lượng được HTTP/2 trên cổng `http://` | API trả **503** (`gRPC Internal: HTTP_1_1_REQUIRED`) | Kestrel mặc định chạy HTTP/1.1 khi không dùng TLS; gRPC bắt buộc HTTP/2 |
| 5 | Mở `http://localhost:5101` trực tiếp bằng trình duyệt | Trình duyệt không nói được h2c + Protobuf | Nhận lỗi **400 Bad Request** (HTTP/1.x trên cổng HTTP/2 only) | Cổng `:5101` chỉ dành cho giao tiếp gRPC nội bộ |
| 6 | Đổi `GrpcServices="Client"` thành `"Server"` trong `Submission.GrpcApi.csproj` | Lỗi biên dịch vì thiếu lớp `GradingServiceClient` | `dotnet build` báo lỗi không tìm thấy `GradingServiceClient` | `GrpcServices="Server"` chỉ sinh lớp cơ sở `GradingServiceBase`, không sinh stub phía gọi |
| 7 | Đổi tên `rpc Add` thành `rpc Cong` trong `calculator.proto` rồi build | Lỗi biên dịch do sai chữ ký override | `dotnet build` báo `no suitable method found to override` | Hợp đồng `.proto` kiểm soát chặt chữ ký mã sinh ra ở thời điểm biên dịch |

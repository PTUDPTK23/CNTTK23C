# Bài kiểm tra số 2 — Mã đề 09: Chuẩn bị phòng thi

- **Sinh viên:** Nguyễn Thành Long
- **MSSV:** `dtc245200171`
- **Học phần:** Phát triển ứng dụng phân tán — CNTT K23C

## Cách chạy kiểm tra

Yêu cầu `.NET 10 SDK` và RabbitMQ chạy trên `localhost:5672`. Tại thư mục `KT2_De09`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Mở 3 terminal trong `KT2_De09`:
1. Terminal 1 (có thể bật trước Server): `dotnet run --project Worker`
2. Terminal 2: `dotnet run --project Server`
3. Terminal 3: `dotnet run --project Client -- P101 30`

---

## Vị trí cài đặt theo từng yêu cầu (Câu 1 – 10)

| Câu | Nội dung yêu cầu | Tệp & dòng mã |
|---|---|---|
| **1** | Định nghĩa RPC unary `PrepareExamRoom` trong `.proto` dùng chung | `Protos/exam_room.proto` (dòng 7–18) |
| **2** | Sinh lớp cơ sở Server, kế thừa dịch vụ, đăng ký & ánh xạ gRPC | `Server/Server.csproj` (11–13), `Server/Services/ExamRoomGrpcService.cs` (7), `Server/Program.cs` (22–27) |
| **3** | Client console nhận mã phòng & số bàn, gọi `PrepareExamRoom`, in mã phiếu | `Client/Client.csproj` (12–14), `Client/Program.cs` (12–56) |
| **4** | Kiểm tra mã phòng trống/khoảng trắng hoặc số bàn `< 1`, trả `InvalidArgument` trước khi gửi | `Server/Services/ExamRoomGrpcService.cs` (dòng 21–32) |
| **5** | Sinh mã phiếu mới, tạo JSON (mã phiếu, mã phòng, số bàn), trả chính mã đó | `Server/Services/ExamRoomGrpcService.cs` (35–36, 63–66), `Server/Services/RabbitMqPublisher.cs` (50–51) |
| **6** | Khai báo `exam.rooms`, gửi qua default exchange, chờ hoàn tất mới trả phản hồi | `Server/Services/RabbitMqPublisher.cs` (36–65), `Server/Services/ExamRoomGrpcService.cs` (40–66) |
| **7** | Worker độc lập kết nối RabbitMQ, consumer trên `exam.rooms`, khởi động trước Server | `Worker/Program.cs` (9), `Worker/ExamRoomWorker.cs` (42–75) |
| **8** | Giải mã JSON và ghi 1 dòng ra console gồm mã phiếu, mã phòng, số bàn | `Worker/ExamRoomWorker.cs` (106–117) |
| **9** | Client đặt deadline 3 giây, bắt `RpcException` phân biệt `DeadlineExceeded` và `InvalidArgument` | `Client/Program.cs` (dòng 52–68) |
| **10** | Tắt `auto-ack`, chỉ ack sau khi ghi xong; JSON sai cú pháp từ chối với `requeue=false` | `Worker/ExamRoomWorker.cs` (dòng 72–75, 117–125) |

---

## Kiểm thử & Phá thử (Câu 1 – 10)

| Ca kiểm thử / Phá thử | Thao tác | Kết quả mong đợi & quan sát được | Ảnh minh chứng |
|---|---|---|---|
| **KT1 (Câu 1, 2)** | `dotnet build Test02Starter.slnx` | Sinh code gRPC Server/Client từ `Protos/exam_room.proto`, build `0 Warning(s), 0 Error(s)` | ![Build solution](anh/01_cau1_2_build.png) |
| **KT2 (Câu 7)** | Khởi động `Worker` trước `Server` | Worker tự khai báo `exam.rooms` và lắng nghe bình thường không lỗi | ![Worker trước Server](anh/02_cau7_worker_truoc_server.png) |
| **KT3 (Câu 3, 5, 6, 8)** | `dotnet run --project Client -- P101 30` | Client nhận `PT-855AEF10`, Worker ghi đúng 1 dòng `Phiếu: PT-855AEF10 \| Mã phòng: P101 \| Số bàn: 30` | ![Luồng chính](anh/03_cau3_5_6_8_luong_chinh.png) |
| **PT1 (Câu 4, 9)** | Gửi mã phòng `"   "` và số bàn `0` | Server chặn trước khi gửi RabbitMQ; Client báo `InvalidArgument` | ![InvalidArgument](anh/04_cau4_9_invalid_argument.png) |
| **PT2 (Câu 9)** | RabbitMQ chậm quá 3s / dừng RabbitMQ `docker stop` | Client bắt `DeadlineExceeded` (quá 3 giây) hoặc `Unavailable` khi broker ngắt; Worker tự thử lại sau 2 giây | ![Deadline 3 giây](anh/05_cau9_deadline_va_broker_down.png) |
| **PT3 (Câu 10)** | Đẩy JSON lỗi `{json loi` vào `exam.rooms`, sau đó gửi `B303 40` | Worker bắt `JsonException`, từ chối `requeue=false` và tiếp tục nhận phiếu `PT-8D7BD386` (`B303`, `40` bàn) | ![JSON lỗi requeue=false](anh/06_cau10_json_loi_requeue_false.png) |

# Bài kiểm tra số 2 — Mã đề 09: Chuẩn bị phòng thi

- **Họ và tên:** Nguyễn Trọng Nhuận
- **Mã sinh viên:** `dtc245200568`
- **Lớp:** CNTT K23C
- **Học phần:** Phát triển ứng dụng phân tán
- **Giảng viên:** TS. Dương Thu Mây

---

## Mô tả bài làm

Giải nén toàn bộ gói rồi mở `Test02Starter.slnx`. Bài thực hiện đầy đủ 10 yêu cầu (8 yêu cầu cơ bản + 2 yêu cầu nâng cao) trong `Protos`, `Client`, `Server` và `Worker`:

- `Protos/exam_room.proto`: Hợp đồng `.proto` dùng chung định nghĩa RPC unary `PrepareExamRoom` (`room_code`, `desk_count` -> `ticket_id`).
- `Server/`: Dịch vụ gRPC (`http://localhost:5000`, HTTP/2), kiểm tra dữ liệu trả `InvalidArgument` trước khi gửi, sinh mã phiếu, gửi bản tin JSON qua default exchange vào queue `exam.rooms` (`durable: true`) với publisher confirmations trước khi trả phản hồi.
- `Worker/`: Worker chạy độc lập, tự khai báo `exam.rooms` (khởi động trước `Server` được), tắt `autoAck`, in 1 dòng ra console rồi mới `BasicAck`, từ chối thông điệp JSON lỗi cú pháp hoặc sai dữ liệu với `requeue=false`.
- `Client/`: Ứng dụng console nhận `<mã_phòng> <số_bàn> [địa_chỉ_server]` từ dòng lệnh, đặt deadline 3 giây và phân biệt lỗi `DeadlineExceeded` với `InvalidArgument`.
- `anh/`: 23 ảnh chụp màn hình minh chứng kiểm thử.

---

## Cách build và chạy

Máy cần có .NET 10 SDK (hoặc `$env:DOTNET_ROLL_FORWARD = "Major"` nếu dùng runtime mới hơn) và RabbitMQ trên `localhost:5672`. Trong thư mục chứa solution, chạy:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

Chạy theo thứ tự 3 terminal:

```powershell
# Terminal 1 — Worker (chạy trước Server)
dotnet run --project Worker --no-build

# Terminal 2 — Server gRPC
dotnet run --project Server --no-build

# Terminal 3 — Client
dotnet run --project Client --no-build -- P101 25
```

*(Ghi chú: Bản gốc sử dụng thư mục `offline-feed` qua `NuGet.Config`; khi clone từ GitHub không kèm `offline-feed/`, có thể dùng nguồn NuGet mặc định `https://api.nuget.org/v3/index.json`.)*

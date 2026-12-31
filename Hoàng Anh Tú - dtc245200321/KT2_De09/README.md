# Bài kiểm tra số 2 - Hệ thống chuẩn bị phòng thi (gRPC + RabbitMQ)

## 1. Cấu trúc solution (`Test02Starter.slnx`)

- **Protos/exam_room.proto**: Hợp đồng gRPC định nghĩa dịch vụ `ExamRoomManager` và phương thức `PrepareExamRoom`.
- **Client**: Ứng dụng console gửi yêu cầu chuẩn bị phòng thi qua gRPC (HTTP/2, timeout 3 giây) và xử lý lỗi dữ liệu.
- **Server**: Dịch vụ gRPC (Kestrel chạy HTTP/2 trên cổng `5000`), kiểm tra dữ liệu đầu vào và đẩy yêu cầu vào hàng đợi RabbitMQ (`exam.rooms`).
- **Worker**: Ứng dụng console chạy độc lập, tự khai báo hàng đợi `exam.rooms`, nhận tin nhắn thủ công (tắt auto-ack) và bắt lỗi JSON (`requeue=false`).

## 2. Yêu cầu môi trường

- .NET 10 SDK
- Docker Desktop (để chạy RabbitMQ kèm giao diện web quản lý)

## 3. Hướng dẫn build và chạy

### Bước 1: Khởi chạy RabbitMQ bằng Docker

```powershell
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:management
```

- Truy cập giao diện quản lý: `http://localhost:15672` (tài khoản/mật khẩu: `guest` / `guest`).

### Bước 2: Build solution

Trong thư mục chứa `Test02Starter.slnx`:

```powershell
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

### Bước 3: Chạy 3 thành phần (3 cửa sổ Terminal riêng)

1. **Chạy Worker trước (đảm bảo có thể khởi động trước Server):**
   ```powershell
   dotnet run --project Worker
   ```
2. **Chạy Server:**
   ```powershell
   dotnet run --project Server
   ```
3. **Chạy Client:**
   ```powershell
   dotnet run --project Client
   ```

## 4. Minh chứng kiểm thử các yêu cầu

### Ảnh 1: Build thành công & cấu trúc solution (Yêu cầu 1, 2, 3)

![Cấu trúc solution Test02Starter](images/anh-1-cau-truc-solution.png)

_(Ghi chú: Ảnh hiện tại mới có cấu trúc thư mục `Client`/`Server`/`Worker`/`Protos`. Nếu cần đủ minh chứng, bổ sung thêm ảnh chụp kết quả `Build succeeded`.)_

### Ảnh 2: Worker khởi động độc lập trước Server (Yêu cầu 7)

![Worker khởi động độc lập và lắng nghe hàng đợi exam.rooms](images/anh-2-worker-khoi-dong.png)

_(Ghi chú: Ảnh hiện tại hiển thị Terminal Worker đang lắng nghe `exam.rooms` và log `[Lỗi JSON] ... Đã từ chối (requeue=false).` từ lần chạy trước. Nếu cần đủ minh chứng, bổ sung thêm ảnh tab Queues trên RabbitMQ hiển thị `Consumers: 1`, `Ack required: •`.)_

### Ảnh 3: Luồng chuẩn gRPC → RabbitMQ → Worker (Yêu cầu 3, 5, 6, 8)

![Luồng chuẩn gRPC, Server HTTP/2 và Worker xử lý A101/30](images/anh-3-luong-chuan-grpc-rabbitmq-worker.png)

### Ảnh 4: Kiểm tra lỗi dữ liệu đầu vào (Yêu cầu 4, 9)

![Kiểm tra lỗi dữ liệu đầu vào khi mã phòng rỗng và số bàn bằng 0](images/anh-4-kiem-tra-loi-du-lieu.png)

### Ảnh 5: Xử lý lỗi JSON & từ chối thủ công trên RabbitMQ (Yêu cầu 10)

![Worker bắt lỗi JSON sai cú pháp và từ chối thủ công với requeue=false](images/anh-5-xu-ly-loi-json.png)

_(Ghi chú: Ảnh hiển thị Worker bắt lỗi JSON sai cú pháp và từ chối với `requeue=false` liên tiếp 3 lần mà không bị sập. Nếu cần đủ minh chứng, bổ sung thêm ảnh chụp thao tác gửi `{sai json` trên giao diện RabbitMQ.)_

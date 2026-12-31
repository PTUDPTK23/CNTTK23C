# KT2 - De09 - Chuẩn bị phòng thi

- **Sinh viên:** Đồng Quốc Khánh
- **MSSV:** dtc245200637
- **Học phần:** Phát triển ứng dụng phân tán - CNTT K23C
- **Đề:** Bài kiểm tra số 2 - Mã đề 09 - Chuẩn bị phòng thi

## Cấu trúc

```
KT2_De09/
├── Client/                  # Ứng dụng console gọi gRPC (GrpcServices="Client")
├── Server/                  # Dịch vụ gRPC (GrpcServices="Server") + publish RabbitMQ
├── Worker/                  # Worker độc lập, consumer queue exam.rooms
├── Protos/exam_room.proto   # Hợp đồng dùng chung
├── Test02Starter.slnx       # Solution (mở bằng .NET 10 SDK)
├── Test02Starter.sln        # Solution định dạng cổ điển
├── NuGet.Config             # Trỏ tới offline-feed
├── offline-feed/            # Gói NuGet offline đi kèm starter
├── screenshots/             # Ảnh minh chứng 10 yêu cầu + mô tả
└── README.md
```

Không có `bin/`, `obj/`, `.vs/`, `demo.cmd`, `Demo/`.

## Công nghệ

| Thành phần | Gói / phiên bản |
|---|---|
| Server gRPC | `Grpc.AspNetCore 2.64.0` |
| Client gRPC | `Grpc.Net.Client 2.66.0`, `Google.Protobuf 3.28.2`, `Grpc.Tools 2.66.0` |
| RabbitMQ | `RabbitMQ.Client 7.1.2` (API async: `CreateConnectionAsync`, `CreateChannelAsync`, `BasicPublishAsync`, `BasicConsumeAsync`, `BasicAckAsync`, `BasicNackAsync`) |
| Nền tảng | .NET 10, RabbitMQ trên `localhost:5672` |

## Build

```
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

## Chạy thử

Mở 3 cửa sổ tại thư mục `KT2_De09`:

```
# 1. Worker (bật trước Server)
dotnet run --project Worker

# 2. Server gRPC (cổng 5001)
dotnet run --project Server

# 3. Client
dotnet run --project Client -- P101 24     # hợp lệ -> in mã phiếu
dotnet run --project Client                # nhập mã phòng, số bàn từ bàn phím
dotnet run --project Client -- P101 0      # số bàn < 1 -> InvalidArgument
dotnet run --project Client -- "" 24       # mã phòng rỗng -> InvalidArgument
```

- Thông điệp JSON trên `exam.rooms`: `{"TicketId":"...","RoomCode":"...","DeskCount":24}`.
- Queue `exam.rooms`: durable, không exclusive, không auto-delete. Publish qua default exchange `""`, routing key `exam.rooms`.
- Worker: `autoAck: false`, chỉ `ack` sau khi in xong; JSON sai cú pháp hoặc thiếu dữ liệu thì in cảnh báo và `nack` với `requeue: false`.
- Client: deadline 3 giây, phân biệt `DeadlineExceeded`, `InvalidArgument` và lỗi gRPC khác.
- Ảnh minh chứng và kết quả chạy: xem `screenshots/README.md`.

# PubSubDemo - Pub/Sub với RabbitMQ Topic

MSSV: `dtc245200383` (4 số cuối: `0383`)

## Yêu cầu

- .NET 10 SDK
- Docker Desktop có Compose; cổng `5672` và `15672` chưa được sử dụng

## Chạy RabbitMQ

Tại thư mục này, chạy:

```powershell
docker compose up -d
```

Mở `http://localhost:15672`, đăng nhập `guest` / `guest`.

## Build và chạy

```powershell
dotnet build PubSubDemo.slnx
```

Mở bốn cửa sổ PowerShell tại thư mục này và chạy lần lượt:

```powershell
dotnet run --project src/EventSubscriber -- "order.*"
dotnet run --project src/EventSubscriber -- "user.*"
dotnet run --project src/EventSubscriber -- "#"
dotnet run --project src/EventPublisher
```

Publisher phát 3 sự kiện order và 2 sự kiện user. Ba subscriber `order.*`, `user.*`, `#` lần lượt nhận 3, 2, 5 sự kiện. Queue của subscriber là exclusive và tự xóa khi subscriber dừng.

## Thử wildcard và chống trùng

Mở thêm subscriber rồi phát routing key có 3 cấp để kiểm tra `*` và `#`:

```powershell
dotnet run --project src/EventSubscriber -- "order.#"
dotnet run --project src/EventPublisher -- order.created.v2
```

`order.*` không nhận `order.created.v2`; `order.#` và `#` nhận.

Phát cùng một sự kiện hai lần để kiểm tra idempotency trong bộ nhớ:

```powershell
dotnet run --project src/EventPublisher -- dup
```

Bản đầu được xử lý; bản thứ hai in `Bo qua trung lap`. Từ điển chống trùng chỉ nằm trong tiến trình và mất khi subscriber dừng.

Ví dụ tương thích khi thêm trường mới:

```powershell
dotnet run --project src/EventPublisher -- v2
```

## Kết quả kiểm thử

Đã kiểm tra trên RabbitMQ cục bộ với MSSV `dtc245200383`:

- Publisher phát 5 sự kiện; các subscriber `order.*`, `user.*`, `#` nhận lần lượt 3, 2, 5 sự kiện.
- `order.created.v2` được `order.#` và `#` nhận, không khớp với `order.*`.
- Sự kiện phát hai lần có cùng `EventId`; subscriber xử lý bản đầu và in `Bo qua trung lap` cho bản sau.
- Build thành công, không có cảnh báo hay lỗi.

## Ảnh minh chứng

Thư mục `anh` đã tạo sẵn. `B1.png` và `B3.png` là ảnh chụp giao diện RabbitMQ cục bộ đã lưu tại đây. Ảnh từ browser không có taskbar/đồng hồ Windows; nếu giảng viên yêu cầu ảnh toàn màn hình, hãy chụp lại bằng `Win + Shift + S`. Còn thiếu `B2.png`, `PT1.png`, `PT4a.png` và `PT4b.png`.

- `B1.png`: RabbitMQ Overview, thấy broker theo MSSV.
- `B2.png`: bốn terminal gồm publisher và ba subscriber.
- `B3.png`: exchange `demo.events` và ba binding tạm.
- `PT1.png`: `order.*` không nhận `order.created.v2`, `order.#` nhận.
- `PT4a.png`: sự kiện trùng bị bỏ qua; `PT4b.png`: xử lý trùng hai lần khi tắt đoạn chống trùng.

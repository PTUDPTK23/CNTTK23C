# Bài 8 - Phần 2: OpsDemo

OpsDemo gồm hai dịch vụ .NET 10:

- `WebApi` chạy cổng 5000, nhận request từ máy khách.
- `BackendWorker` chạy cổng 5100, xử lý task nền và mô phỏng lỗi.

## Chạy bằng Docker Compose

```powershell
docker compose up -d --build
docker compose ps
```

Mở `requests.http` bằng REST Client để chạy 18 ca kiểm thử. Xem log:

```powershell
docker compose logs -f webapi
docker compose logs -f backendworker
```

## Chạy trực tiếp

Mở hai terminal tại thư mục `OpsDemo`:

```powershell
dotnet run --project src/BackendWorker
dotnet run --project src/WebApi
```

## Kết quả cần quan sát

- `/health` chỉ kiểm tra tiến trình còn trả lời.
- `/health/ready` kiểm tra thêm Backend có sẵn sàng.
- Retry dùng tối đa 4 lần, timeout từng lần 2 giây, exponential backoff và jitter.
- `Idempotency-Key` giúp gửi lại cùng yêu cầu mà không tạo task trùng.
- `docker compose stop backendworker` cho phép worker dừng êm và ghi log `Tam biet!`.

MSSV: `dtc245200383`.

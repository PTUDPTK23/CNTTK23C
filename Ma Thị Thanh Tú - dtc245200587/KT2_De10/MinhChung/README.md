# Minh chứng chạy thử — Bài kiểm tra thường xuyên số 2 (Đề 10)

- **Sinh viên:** Ma Thị Thanh Tú
- **MSSV:** `dtc245200587`
- **Đề bài:** Đề 10 — Hệ thống đặt giao nước văn phòng (gRPC + RabbitMQ hàng đợi `office.water`)

## Danh sách ảnh minh chứng

| STT | Tệp ảnh | Nội dung minh chứng |
|---|---|---|
| 01 | `01_dotnet_build.png` | Biên dịch (`dotnet build`) thành công cả 3 project `Client`, `Server`, `Worker` không lỗi. |
| 02 | `02_client_dat_nuoc_thanh_cong.png` | Client gọi gRPC `RequestWater` với dữ liệu hợp lệ (`"Nhà A1 - Phòng 201"`, `3` bình) và hiển thị mã phiếu `WTR-20261231-9406D3`. |
| 03 | `03_client_invalid_argument_vscode.jpg` | Ảnh toàn màn hình VS Code hiển thị cấu trúc solution (`Client`, `Server`, `Worker`, `Protos/water.proto`), chạy đặt nước thành công, kiểm thử dữ liệu không hợp lệ (`InvalidArgument`) và `dotnet build` thành công. |
| 04 | `04_worker_nhan_phieu_va_loi_json.png` | Worker lắng nghe hàng đợi `office.water`, nhận và in phiếu giao nước `WTR-20261231-9406D3`, đồng thời bắt lỗi thông điệp JSON sai cú pháp `{not-json`. |
| 05 | `05_server_va_client_kiem_thu.png` | Server gRPC chạy HTTP/2 trên `http://localhost:5000`; Client đặt nước thành công và kiểm thử cả 2 trường hợp `InvalidArgument` (địa điểm trống/khoảng trắng và số bình `< 1`). |
| 06 | `06_client_deadline_exceeded.png` | Kiểm thử cơ chế deadline 3 giây trên Client: khi dịch vụ phản hồi quá 3 giây, Client bắt `RpcException` với mã `DeadlineExceeded` và báo lỗi quá hạn. |
| 07 | `07_rabbitmq_queue_office_water.png` | Kiểm tra hàng đợi RabbitMQ `office.water` qua Management API: xác nhận `durable = True`, `auto_delete = False`, phiếu lưu bền trước khi Worker chạy và được `ack`/`nack` sạch (`messages_ready = 0`, `messages_unacknowledged = 0`) sau khi Worker xử lý. |
| 08 | `08_worker_xu_ly_json_loi_va_phieu_ke_tiep.png` | Kiểm thử Worker chạy độc lập với `autoAck = false`: nhận phiếu hợp lệ, từ chối thông điệp JSON sai cú pháp bằng `BasicNackAsync(..., requeue: false)` và tiếp tục nhận, xử lý bình thường phiếu hợp lệ kế tiếp. |

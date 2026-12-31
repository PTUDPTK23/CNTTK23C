# Bài kiểm tra số 2 – Đề 10: Giao nước uống (C#/.NET)

## Cấu trúc solution

| Đường dẫn | Vai trò |
| --- | --- |
| `Protos/water.proto` | Hợp đồng gRPC dùng chung cho Server và Client: RPC unary `RequestWater` (request: `location`, `bottles`; reply: `ticket`). Hai project trỏ tới file này bằng đường dẫn tương đối `..\Protos\water.proto`. |
| `Server/` | gRPC server (Kestrel HTTP/2 tại `http://localhost:5000`). Validate dữ liệu, sinh mã phiếu, gửi JSON lên RabbitMQ queue `office.water` qua default exchange với routing key `office.water`, đợi broker xác nhận (publisher confirm) rồi mới trả reply. |
| `Client/` | Console nhận địa điểm + số bình (tham số dòng lệnh hoặc gõ tay), gọi `RequestWater` với deadline 3 giây, in mã phiếu và phân biệt lỗi `DeadlineExceeded` / `InvalidArgument`. |
| `Worker/` | Tiến trình nền kết nối RabbitMQ, tự khai báo queue `office.water`, tiêu thụ với `autoAck = false`: phiếu hợp lệ in ra console rồi mới ack; JSON lỗi bị reject với `requeue = false` và worker chạy tiếp. |

- Queue `office.water` dùng chung tham số `durable = true, exclusive = false, autoDelete = false` ở cả Server và Worker nên bên nào khởi động trước cũng được. Worker tự thử kết nối lại mỗi 3 giây nếu RabbitMQ chưa sẵn sàng.
- Thông điệp JSON trên queue: `{"ticket":"W-...","location":"...","bottles":5}`.
- RabbitMQ mặc định: `localhost:5672`, tài khoản `guest` / `guest`.

## Build

Tại thư mục gốc solution (cạnh `Test02Starter.slnx`):

```
dotnet restore Test02Starter.slnx
dotnet build Test02Starter.slnx --no-restore
```

## Thứ tự chạy 3 project

Mở 3 terminal tại thư mục gốc solution, chạy theo thứ tự:

1. **Worker** (có thể chạy trước cả Server và RabbitMQ):
   ```
   dotnet run --project Worker
   ```
   Chờ thấy dòng `Worker đã kết nối RabbitMQ và đang chờ phiếu trên queue office.water...`

2. **Server**:
   ```
   dotnet run --project Server
   ```
   Server lắng nghe tại `http://localhost:5000` (HTTP/2, không TLS).

3. **Client**:
   ```
   dotnet run --project Client -- "Tòa nhà A - Khu học xá" 5
   ```
   Hoặc chạy `dotnet run --project Client` không kèm tham số rồi gõ địa điểm và số bình khi được hỏi.
   Có thể đổi địa chỉ server bằng biến môi trường `WATER_SERVER_URL` (mặc định `http://localhost:5000`).

Kết quả mong đợi: Client in `Mã phiếu: W-...`; Worker in đúng một dòng chứa mã phiếu đó, ví dụ:
`[Worker] Nhận phiếu: mã phiếu W-20261231153045-A1B2C3D4 | địa điểm giao: Tòa nhà A - Khu học xá | số bình: 5`

## Cách test 3 case

### 1. Gửi bình thường

```
dotnet run --project Client -- "Tòa nhà A - Khu học xá" 5
```

- Client: `Mã phiếu: W-...` (mã phiếu mới mỗi lần gọi).
- Worker: in một dòng `[Worker] Nhận phiếu: ...` với đúng mã phiếu, địa điểm, số bình vừa gửi.

### 2. Gửi sai dữ liệu (server trả `InvalidArgument`, không gửi gì lên RabbitMQ)

```
dotnet run --project Client -- "   " 5
dotnet run --project Client -- "Tòa nhà A" 0
```

- Địa điểm rỗng/chỉ có khoảng trắng: `Lỗi dữ liệu (InvalidArgument): Địa điểm giao không được để trống.`
- Số bình `< 1` (0, số âm, hoặc không phải số): `Lỗi dữ liệu (InvalidArgument): Số bình nước phải lớn hơn hoặc bằng 1.`
- Có thể test địa điểm rỗng bằng cách chạy `dotnet run --project Client` rồi nhấn Enter ngay ở câu hỏi địa điểm. (Windows PowerShell 5.1 không truyền được tham số rỗng `""` cho file exe, nên dùng `"   "` hoặc gõ tay; `cmd` thì `""` vẫn được.)
- Client thoát với mã lỗi 1; Worker không in thêm dòng nào; queue `office.water` vẫn rỗng.

### 3. Gửi JSON lỗi trực tiếp vào queue (worker reject, không kẹt queue)

Trong lúc Worker đang chạy, dùng một trong hai cách:

- **RabbitMQ Management UI** (`http://localhost:15672`, `guest` / `guest`): tab **Queues** → chọn `office.water` → mục **Publish message** → Payload: `{ "ticket": "BAD", ` (cố tình sai cú pháp JSON) → Properties: `content_type = application/json` → **Publish message**.
- **rabbitmqadmin** (chạy trong container/host có cài rabbitmqadmin):
  ```
  rabbitmqadmin publish exchange=amq.default routing_key=office.water payload=not-json
  ```

Kết quả mong đợi:

- Worker ghi cảnh báo dạng `Thông điệp JSON không hợp lệ (deliveryTag=...), reject với requeue=false: ...` và **không** in dòng `[Worker] Nhận phiếu` cho thông điệp lỗi.
- Thông điệp bị loại bỏ (không requeue) nên queue về 0 message, không bị kẹt; gửi tiếp một yêu cầu hợp lệ bằng Client vẫn được Worker xử lý bình thường.

### Ghi chú: lỗi hết hạn (DeadlineExceeded)

Client luôn đặt deadline 3 giây. Nếu server không phản hồi trong 3 giây (ví dụ RabbitMQ bị treo giữa chừng), Client in:
`Lỗi hết hạn chờ: server không phản hồi trong 3 giây (DeadlineExceeded).`
và thoát với mã lỗi 1. Lỗi này được phân biệt rõ với thông báo `Lỗi dữ liệu (InvalidArgument): ...`.

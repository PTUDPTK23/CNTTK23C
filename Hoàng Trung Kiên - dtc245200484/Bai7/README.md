# Bài 7 – RabbitMQ và kiến trúc hướng sự kiện

- Sinh viên: Hoàng Trung Kiên
- MSSV: dtc245200484
- Lớp: CNTT K23C

## 1. PubSubDemo

Em tạo solution `PubSubDemo` gồm 3 project:

- `EventContracts`: định nghĩa dữ liệu sự kiện và routing key.
- `EventPublisher`: phát sự kiện lên RabbitMQ.
- `EventSubscriber`: tạo queue, bind với exchange, nhận tin và gửi ACK.

Em dùng Topic Exchange để thử các binding pattern. Khi chạy hai
subscriber với `order.*` và `order.#`, mỗi subscriber có queue riêng
và nhận tin theo pattern đã đăng ký.

Em cũng thêm phần kiểm tra `EventId` để bỏ qua sự kiện đã xử lý và
thử phát sự kiện phiên bản 2.

### Cách chạy

Bật RabbitMQ trước. Tại thư mục `PubSubDemo`, mở từng terminal:

```powershell
dotnet build
dotnet run --project .\src\EventSubscriber -- "order.*"
```

Terminal khác:

```powershell
dotnet run --project .\src\EventSubscriber -- "order.#"
```

Terminal Publisher:

```powershell
dotnet run --project .\src\EventPublisher -- all
dotnet run --project .\src\EventPublisher -- dup
dotnet run --project .\src\EventPublisher -- v2
```

## 2. EventDrivenNotificationSystem

Em làm luồng nộp bài, chấm điểm và thông báo kết quả:

1. `Submission.Api` nhận bài nộp và đưa job vào queue.
2. `Grading.Worker` nhận job, tính điểm và phát sự kiện đã chấm.
3. `Notification.Api` nhận sự kiện và gửi thông báo qua SignalR.
4. `Submission.RealtimeClient` kết nối SignalR và chờ kết quả.

### Cách chạy

Tại thư mục `EventDrivenNotificationSystem`, build trước:

```powershell
dotnet build
```

Chạy mỗi lệnh trong một terminal riêng:

```powershell
dotnet run --project .\src\Submission.Api
dotnet run --project .\src\Grading.Worker
dotnet run --project .\src\Notification.Api
dotnet run --project .\src\Submission.RealtimeClient
```

Submission API dùng cổng 5200, Notification API dùng cổng 5300.
File `requests.http` dùng để kiểm thử API và gửi bài nộp.

## 3. Kết quả thực hành thêm

| Mục | Cách kiểm thử và kết quả |
| --- | --- |
| PT1 | Phát `order.created.v2`. Pattern `order.#` nhận được, còn `order.*` không nhận vì `*` chỉ khớp một phần của routing key. |
| PT2 | Dừng Notification API rồi gửi 9 bài nộp. Khi không có consumer, tin chờ trong queue. Bật lại API thì số tin Ready giảm khi được xử lý. |
| PT3 | Đổi tạm routing key thành `submission.grade`. Client nộp bài nhưng chờ hết thời gian mà không nhận thông báo. Sau đó khôi phục routing key ban đầu. |
| PT4 | Phát hai tin có cùng EventId. Khi bật kiểm tra trùng, subscriber bỏ qua tin thứ hai. Khi tắt, subscriber nhận cả hai lần. Sau đó bật lại kiểm tra trùng. |

## 4. Ảnh minh chứng

Ảnh lưu trong thư mục [anh](./anh/).

### Phần chính

- [Tạo solution và 3 project](./anh/Khoi%20tao%20solution%20PubSubDemo%20va%203%20project.png)
- [Hợp đồng sự kiện](./anh/Anh2_HopDongSuKien.png)
- [Khai báo exchange](./anh/Anh3_KhaiBaoExchange.png)
- [Kết nối RabbitMQ](./anh/Anh4_KetNoiRabbitMQ.png)
- [Phát 5 sự kiện](./anh/Anh5_Phat5SuKien.png)
- [Tạo queue và bind](./anh/Anh6_TaoQueueBind.png)
- [Hai binding](./anh/Anh7_HaiBinding.png)
- [Hai queue](./anh/Anh8_HaiQueue.png)
- [Nhận tin và ACK](./anh/Anh9_NhanTinAck.png)
- [Ba binding](./anh/Anh10_BaBinding.png)
- [Chống trùng](./anh/Anh11_B7_ChongTrung.png)
- [Sự kiện v2](./anh/Anh12_B7_V2.png)
- [EventDrivenNotificationSystem](./anh/Anh13_EventDrivenNotificationSystem.png)
- [Submission API](./anh/Anh15_SubmissionApi.png)

### Phần thực hành thêm

- [PT1](./anh/PT1.png): so sánh `order.*` và `order.#`.
- [PT2a](./anh/PT2a.png): queue khi Notification API dừng.
- [PT2b](./anh/PT2b.png): queue sau khi bật lại API.
- [PT3](./anh/PT3.png): client không nhận thông báo khi sai routing key.
- [PT4a](./anh/PT4a.png): subscriber bỏ qua tin trùng.
- [PT4b](./anh/PT4b.png): subscriber nhận hai lần khi tắt kiểm tra trùng.
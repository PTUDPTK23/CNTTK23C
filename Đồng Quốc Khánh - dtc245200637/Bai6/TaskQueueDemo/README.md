# TaskQueueDemo

## Mục tiêu

Minh họa các khái niệm RabbitMQ:

- Connection: phiên kết nối TCP tới RabbitMQ.
- Channel: kênh AMQP chạy trong connection.
- Queue: nơi lưu message.
- Producer: gửi message.
- Consumer: nhận và xử lý message.
- ACK/NACK, requeue và prefetch.

## Cấu trúc

- `src/Messaging.Contracts`: hợp đồng `TaskMessage` và tên queue.
- `src/MessageSender`: Console Producer.
- `src/TaskProcessor`: Worker Consumer.

## Chạy RabbitMQ

```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

AMQP dùng port `5672`; Management dùng port `15672`.

## Build

```powershell
dotnet restore TaskQueueDemo.slnx --source https://api.nuget.org/v3/index.json
dotnet build TaskQueueDemo.slnx --no-restore
```

## Gửi công việc

```powershell
dotnet run --project src\MessageSender -- 5
```

## Chạy Worker

```powershell
dotnet run --project src\TaskProcessor
```

Chạy một Worker thứ hai để thử competing consumers.

## ACK/NACK

- `BasicAckAsync`: xử lý thành công.
- `BasicNackAsync(..., requeue: true)`: lỗi tạm thời, trả message về queue.
- `BasicNackAsync(..., requeue: false)`: lỗi vĩnh viễn hoặc message không hợp lệ, loại bỏ.
- `Prefetch = 5`: Worker chỉ nhận tối đa 5 message chưa ACK.

Trong RabbitMQ Management, `Ready` là message đang chờ, `Unacked` là message đã giao nhưng chưa ACK.

Các tên TaskName đặc biệt phục vụ test:

- `retry:...`: NACK requeue=true.
- `invalid:...`: NACK requeue=false.

## Ảnh minh chứng

Chụp:

1. Docker container đang chạy.
2. Queue `demo.task.queue` sau khi Producer gửi 5 message.
3. Ready/Unacked khi Worker đang xử lý.
4. Ready/Unacked về 0 sau ACK.

## Kết quả kiểm thử thực tế

Đã build solution thành công và đã gửi 5 message bằng MessageSender. Worker đã nhận đủ TaskName 1-5 và ACK từng message thành công.

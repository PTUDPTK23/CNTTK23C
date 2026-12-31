# TaskQueueDemo

## Muc tieu
Minh hoa Producer, Queue, Worker Consumer, ACK/NACK, prefetch va lifecycle cua ket noi RabbitMQ.

## Cau truc
- `src/Messaging.Contracts`: `TaskMessage`, `QueueNames`.
- `src/MessageSender`: console Producer gui toi `demo.task.queue`.
- `src/TaskProcessor`: Worker Service Consumer.

## Chay
```powershell
docker run --name edusubmit-rabbitmq --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
dotnet build .\TaskQueueDemo.slnx
dotnet run --project .\src\MessageSender -- 5
dotnet run --project .\src\TaskProcessor
```

Chuỗi chay: Producer tao `IConnection`, `IChannel`, khai bao durable queue, serialize JSON va publish routing key bang ten queue tren default exchange.

## ACK va NACK
- ACK: RabbitMQ xoa thong diep sau khi xu ly thanh cong.
- NACK requeue=true: giao lai khi loi tam thoi.
- NACK requeue=false: bo thong diep loi vinh vien.
- `autoAck=false`: worker bat buoc ACK/NACK.
- Prefetch=1: moi channel chi nhan toi mot thong diep chua ACK, giam ap luc va phan phoi cong viec de hon.

`AutomaticRecoveryEnabled=true`, `NetworkRecoveryInterval=5 giay`; cac channel/connection duoc dong khi ung dung stop. Khong tao connection moi cho tung message.

## Anh minh chung
Chup RabbitMQ Management: Connections, Exchanges, Queue tab, Ready/Unacked va ket qua console cua Worker.

## Ket qua smoke test da chay
- Gui thanh cong 5 thong diep `demo.task.queue`.
- Worker nhan va ACK tat ca cac thong diep duoc gui trong phien test.

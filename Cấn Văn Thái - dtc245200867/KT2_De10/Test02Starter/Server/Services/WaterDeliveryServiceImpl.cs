using System.Text;
using System.Text.Json;
using Grpc.Core;
using OfficeWater;
using RabbitMQ.Client;

namespace Server.Services;

public sealed class WaterDeliveryServiceImpl(IConnection rabbitConnection)
    : WaterDeliveryService.WaterDeliveryServiceBase
{
    private const string QueueName = "office.water";

    public override async Task<RequestWaterReply> RequestWater(
        RequestWaterRequest request,
        ServerCallContext context)
    {
       // await Task.Delay(4000);
        // YC 4: Kiểm tra đầu vào trước khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Dia diem giao khong duoc de trong hoac chi chua khoang trang."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "So binh nuoc phai lon hon hoac bang 1."));
        }

        // YC 5: Sinh mã phiếu mới và tạo JSON nhất quán
        var ticketId = $"WATER-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var payload = new WaterOrderMessage(ticketId, request.Location.Trim(), request.Quantity);
        var json = JsonSerializer.Serialize(payload);
        var body = Encoding.UTF8.GetBytes(json);

        // YC 6: Khai báo hàng đợi office.water và gửi qua default exchange
        await using var channel = await rabbitConnection.CreateChannelAsync();
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var props = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = ticketId,
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body);

        Console.WriteLine($"[Server] Da gui {ticketId} | {payload.Location} | {payload.Quantity} binh");

        // Chỉ trả phản hồi sau khi await BasicPublishAsync hoàn tất
        return new RequestWaterReply { TicketId = ticketId };
    }
}

public sealed record WaterOrderMessage(string TicketId, string Location, int Quantity);
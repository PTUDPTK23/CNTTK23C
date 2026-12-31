using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterService.Protos;

namespace Server.Services;

public class WaterTicket
{
    public string TicketId { get; set; } = "";
    public string Location { get; set; } = "";
    public int BottleCount { get; set; }
}

public class WaterDeliveryService : WaterDelivery.WaterDeliveryBase
{
    private const string QueueName = "office.water";

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.BottleCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Dia diem giao khong duoc trong va so binh phai >= 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N")[..8].ToUpper();
        var ticket = new WaterTicket
        {
            TicketId = ticketId,
            Location = request.Location.Trim(),
            BottleCount = request.BottleCount
        };

        var json = JsonSerializer.Serialize(ticket);
        var body = Encoding.UTF8.GetBytes(json);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var props = new BasicProperties { Persistent = true };
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: context.CancellationToken);

        return new WaterReply { TicketId = ticketId };
    }
}

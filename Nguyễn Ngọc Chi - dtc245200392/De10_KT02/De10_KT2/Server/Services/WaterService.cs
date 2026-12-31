using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterDelivery.Grpc;

namespace Server.Services;

public record WaterOrderMessage(string TicketId, string Location, int Bottles);

public class WaterService : WaterDeliveryService.WaterDeliveryServiceBase
{
    private const string QueueName = "office.water";

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao không được trống và số bình phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var order = new WaterOrderMessage(ticketId, request.Location.Trim(), request.Bottles);
        var json = JsonSerializer.Serialize(order);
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

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            body: body,
            cancellationToken: context.CancellationToken);

        return new WaterReply { TicketId = ticketId };
    }
}

using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Water.Contracts;

namespace Water.Grpc.Services;

public sealed class WaterDeliveryService : WaterDelivery.WaterDeliveryBase
{
    private const string QueueName = "office.water";
    private readonly string _rabbitHost;

    public WaterDeliveryService(IConfiguration configuration)
    {
        _rabbitHost = configuration["RabbitMQ:Host"] ?? "localhost";
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.BottleCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Location must not be empty and bottle_count must be at least 1"));
        }

        var ticketCode = $"WTR-{Guid.NewGuid():N}";
        var body = JsonSerializer.SerializeToUtf8Bytes(new WaterTicket(
            ticketCode,
            request.Location.Trim(),
            request.BottleCount));

        var factory = new ConnectionFactory { HostName = _rabbitHost };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            body: body,
            cancellationToken: context.CancellationToken);

        return new WaterReply { TicketCode = ticketCode };
    }
}

public sealed record WaterTicket(string TicketCode, string Location, int BottleCount);

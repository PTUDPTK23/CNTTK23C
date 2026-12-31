using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterDelivery.Protos;

namespace Server.Services;

public sealed class WaterTicketMessage
{
    public string TicketCode { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public int Quantity { get; init; }
}

public sealed class WaterServiceImpl : WaterService.WaterServiceBase
{
    private const string QueueName = "office.water";
    private readonly IConnection _connection;

    public WaterServiceImpl(IConnection connection) => _connection = connection;

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.Quantity < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao trống/khoảng trắng hoặc số bình < 1."));
        }

        var ticketCode = $"WTR-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new WaterTicketMessage
        {
            TicketCode = ticketCode,
            Location = request.Location.Trim(),
            Quantity = request.Quantity
        }));

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: context.CancellationToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var props = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: context.CancellationToken);

        return new WaterReply { TicketCode = ticketCode };
    }
}
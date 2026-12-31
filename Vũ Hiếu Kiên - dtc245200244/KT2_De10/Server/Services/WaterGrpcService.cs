using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterDelivery.Grpc;

namespace Server.Services;

public sealed class WaterGrpcService : WaterService.WaterServiceBase
{
    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        // Kiem tra du lieu truoc khi gui thong diep
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Dia diem giao khong duoc de trong."));
        }

        if (request.Bottles < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "So binh phai lon hon 0."));
        }

        var ticketCode = $"W-{Guid.NewGuid():N}";
        var message = new
        {
            ticketCode,
            location = request.Location.Trim(),
            bottles = request.Bottles
        };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
        var factory = new ConnectionFactory { HostName = hostName };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: "office.water",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = ticketCode,
            Persistent = true
        };

        // Gui qua default exchange, routing key trung ten hang doi
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: "office.water",
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        return new WaterReply { TicketCode = ticketCode };
    }
}

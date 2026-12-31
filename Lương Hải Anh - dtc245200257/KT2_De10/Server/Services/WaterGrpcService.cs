using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Test02Starter.Contracts;

namespace Server.Services;

public class WaterGrpcService : WaterService.WaterServiceBase
{
    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Location must not be empty and bottles must be >= 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N")[..8];
        var payload = new
        {
            ticketId,
            location = request.Location,
            bottles = request.Bottles
        };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "office.water",
            durable: true,
            exclusive: false,
            autoDelete: false);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: "office.water",
            body: body);

        return new WaterReply { TicketId = ticketId };
    }
}
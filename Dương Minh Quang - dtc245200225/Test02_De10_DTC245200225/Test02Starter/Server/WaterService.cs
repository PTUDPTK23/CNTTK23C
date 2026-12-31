using Grpc.Core;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using System.Text.Json;

namespace OfficeWater;

public class WaterService : WaterDelivery.WaterDeliveryBase
{
    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Địa điểm giao không được trống."));

        if (request.BottleCount < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bình phải từ 1 trở lên."));

        var ticket = new WaterTicket(Guid.NewGuid().ToString("N"), request.Location.Trim(), request.BottleCount);
        var body = JsonSerializer.SerializeToUtf8Bytes(ticket);
        var factory = new ConnectionFactory { HostName = "localhost" };
        var ct = context.CancellationToken;

        try
        {
            await using var connection = await factory.CreateConnectionAsync(ct);
            var options = new CreateChannelOptions(
                publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
            await using var channel = await connection.CreateChannelAsync(options, ct);
            await channel.QueueDeclareAsync(WaterTicket.QueueName, durable: true,
                exclusive: false, autoDelete: false, arguments: null, cancellationToken: ct);

            await channel.BasicPublishAsync(exchange: "", routingKey: WaterTicket.QueueName,
                mandatory: true, basicProperties: new BasicProperties { ContentType = "application/json" },
                body: body, cancellationToken: ct);
        }
        catch (RabbitMQClientException)
        {
            throw new RpcException(new Status(StatusCode.Unavailable, "Không thể gửi phiếu tới RabbitMQ."));
        }

        return new WaterReply { TicketId = ticket.TicketId };
    }
}

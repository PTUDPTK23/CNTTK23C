using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterDelivery.Grpc;

namespace Server.Services;

public class WaterGrpcService : WaterService.WaterServiceBase
{
    private const string QueueName = "office.water";
    private readonly ConnectionFactory _connectionFactory;
    private readonly ILogger<WaterGrpcService> _logger;

    public WaterGrpcService(ConnectionFactory connectionFactory, ILogger<WaterGrpcService> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public override async Task<RequestWaterReply> RequestWater(RequestWaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.DeliveryLocation))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Địa điểm giao nước không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Bottles < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bình nước phải lớn hơn hoặc bằng 1."));
        }

        var orderId = Guid.NewGuid().ToString("N");
        var orderMessage = new WaterOrderMessage(orderId, request.DeliveryLocation, request.Bottles);
        var payload = JsonSerializer.SerializeToUtf8Bytes(orderMessage);

        await using var connection = await _connectionFactory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(options: null, cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: payload,
            cancellationToken: context.CancellationToken);

        _logger.LogInformation(
            "Đã gửi đơn giao nước {OrderId} (Địa điểm: {DeliveryLocation}, Số bình: {Bottles}) vào hàng đợi {QueueName}.",
            orderId, request.DeliveryLocation, request.Bottles, QueueName);

        return new RequestWaterReply
        {
            OrderId = orderId
        };
    }

    private sealed record WaterOrderMessage(string OrderId, string DeliveryLocation, int Bottles);
}

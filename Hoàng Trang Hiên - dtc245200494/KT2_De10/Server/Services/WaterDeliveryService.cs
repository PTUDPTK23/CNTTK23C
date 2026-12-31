using Grpc.Core;
using Server.Messaging;
using Server.Models;
using WaterDelivery;

namespace Server.Services;

public sealed class WaterDeliveryService : WaterService.WaterServiceBase
{
    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<WaterDeliveryService> _logger;

    public WaterDeliveryService(RabbitMqPublisher publisher, ILogger<WaterDeliveryService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<RequestWaterReply> RequestWater(
        RequestWaterRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bình phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString();
        var order = new WaterOrderMessage(ticketId, request.Location.Trim(), request.Bottles);

        await _publisher.PublishAsync(order, context.CancellationToken);

        _logger.LogInformation(
            "Đã gửi phiếu giao nước {TicketId} (Địa điểm: {Location}, Số bình: {Bottles}) lên hàng đợi {Queue}.",
            order.TicketId,
            order.Location,
            order.Bottles,
            RabbitMqPublisher.QueueName);

        return new RequestWaterReply
        {
            TicketId = ticketId
        };
    }
}

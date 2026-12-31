using Grpc.Core;
using Server.Models;
using WaterDelivery.Grpc;

namespace Server.Services;

public sealed class WaterDeliveryGrpcService(
    RabbitMqWaterPublisher publisher,
    ILogger<WaterDeliveryGrpcService> logger)
    : WaterDeliveryService.WaterDeliveryServiceBase
{
    public override async Task<RequestWaterReply> RequestWater(
        RequestWaterRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.DeliveryLocation))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Dia diem giao khong duoc de trong hoac chi chua khoang trang."));
        }

        if (request.BottleCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "So binh phai lon hon hoac bang 1."));
        }

        var normalizedLocation = request.DeliveryLocation.Trim();
        var ticketCode = $"WP-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var message = new WaterTicketMessage(
            TicketCode: ticketCode,
            DeliveryLocation: normalizedLocation,
            BottleCount: request.BottleCount);

        try
        {
            await publisher.PublishAsync(message, context.CancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Khong the gui phieu {TicketCode} len RabbitMQ.", ticketCode);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Khong the gui phieu toi RabbitMQ: {ex.Message}"));
        }

        logger.LogInformation(
            "Da tiep nhan va gui phieu {TicketCode}: dia diem '{Location}', so binh {BottleCount}.",
            ticketCode,
            normalizedLocation,
            request.BottleCount);

        return new RequestWaterReply
        {
            TicketCode = ticketCode
        };
    }
}

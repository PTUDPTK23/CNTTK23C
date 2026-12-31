using Grpc.Core;
using Server.Models;
using WaterDelivery;

namespace Server.Services;

/// <summary>Kế thừa lớp base do Grpc.Tools sinh ra từ Protos/water.proto.</summary>
public sealed class WaterGrpcService : WaterService.WaterServiceBase
{
    private readonly WaterPublisher _publisher;
    private readonly ILogger<WaterGrpcService> _logger;

    public WaterGrpcService(WaterPublisher publisher, ILogger<WaterGrpcService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        // Validate trước khi sinh phiếu và đẩy lên RabbitMQ.
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Địa điểm giao không được để trống."));
        }

        if (request.Bottles < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bình nước phải lớn hơn hoặc bằng 1."));
        }

        var ticket = $"W-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var order = new WaterOrder(ticket, request.Location.Trim(), request.Bottles);

        try
        {
            // PublishAsync chỉ hoàn tất khi broker đã xác nhận thông điệp (publisher confirm).
            await _publisher.PublishAsync(order, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Yêu cầu đã bị hủy trước khi gửi xong."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không gửi được phiếu {Ticket} lên RabbitMQ.", ticket);
            throw new RpcException(new Status(StatusCode.Unavailable, "Không thể gửi phiếu tới RabbitMQ."));
        }

        _logger.LogInformation(
            "Đã gửi phiếu {Ticket}: {Bottles} bình tới \"{Location}\".",
            order.Ticket,
            order.Bottles,
            order.Location);

        // Trả đúng mã phiếu đã ghi trong thông điệp JSON.
        return new WaterReply { Ticket = order.Ticket };
    }
}

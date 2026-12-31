using System.Text.Json;
using Grpc.Core;
using Server.Messaging;
using WaterDeliveryGrpc;

namespace Server.Services;

/// <summary>
/// Dịch vụ gRPC tiếp nhận yêu cầu giao nước, kiểm tra dữ liệu và đẩy phiếu vào RabbitMQ.
/// </summary>
public sealed class WaterDeliveryService : WaterDelivery.WaterDeliveryBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<WaterDeliveryService> _logger;

    public WaterDeliveryService(RabbitMqPublisher publisher, ILogger<WaterDeliveryService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao không được để trống và số bình phải lớn hơn hoặc bằng 1."));
        }

        var ticketCode = $"W-{Guid.NewGuid():N}";
        var location = request.Location.Trim();
        var ticket = new WaterTicket(ticketCode, location, request.Bottles);
        var json = JsonSerializer.Serialize(ticket, JsonOptions);

        try
        {
            await _publisher.PublishAsync(json, context.CancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Không thể gửi phiếu {TicketCode} lên RabbitMQ.", ticketCode);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                "Không thể gửi phiếu lên hàng đợi office.water."));
        }

        _logger.LogInformation(
            "Đã gửi phiếu {TicketCode} cho {Location} ({Bottles} bình).",
            ticketCode,
            location,
            request.Bottles);

        return new WaterReply { TicketCode = ticketCode };
    }

    private sealed record WaterTicket(string TicketCode, string Location, int Bottles);
}

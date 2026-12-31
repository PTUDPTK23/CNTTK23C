using System.Text.Encodings.Web;
using System.Text.Json;
using Grpc.Core;
using WaterDelivery;

namespace Server.Services;

// Câu 2: Lớp dịch vụ kế thừa lớp cơ sở sinh từ hợp đồng .proto
public class WaterDeliveryService : WaterService.WaterServiceBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly RabbitMqPublisher _publisher;

    public WaterDeliveryService(RabbitMqPublisher publisher)
    {
        _publisher = publisher;
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        // Câu 4: Kiểm tra địa điểm trống/khoảng trắng hoặc số bình < 1, trả lỗi InvalidArgument trước khi gửi
        if (string.IsNullOrWhiteSpace(request.Location) || request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao không được trống và số bình phải lớn hơn hoặc bằng 1."));
        }


        // Câu 5: Sinh mã phiếu mới và tạo thông điệp JSON chứa mã phiếu, địa điểm giao, số bình
        var ticketId = $"W-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var payload = new
        {
            TicketId = ticketId,
            Location = request.Location.Trim(),
            Bottles = request.Bottles
        };

        string jsonMessage = JsonSerializer.Serialize(payload, JsonOptions);


        // Câu 6: Gửi phiếu lên RabbitMQ và chỉ trả phản hồi gRPC sau khi thao tác gửi hoàn tất
        try
        {
            await _publisher.PublishWaterRequestAsync(jsonMessage, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(
                StatusCode.DeadlineExceeded,
                "Quá thời gian xử lý khi gửi thông điệp tới RabbitMQ."));
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi thông điệp tới RabbitMQ: {ex.Message}"));
        }

        Console.WriteLine($"[Server] Đã gửi phiếu lên hàng đợi: {jsonMessage}");


        // Câu 5: Dùng chính mã phiếu đã tạo trong phản hồi gRPC
        return new WaterReply { TicketId = ticketId };
    }
}

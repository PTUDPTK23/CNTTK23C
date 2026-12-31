using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterDelivery;

namespace Server;

public class WaterServiceImpl : WaterService.WaterServiceBase
{
    private const string QueueName = "office.water";

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu đầu vào trước khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.Location) || request.BottleCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao không được để trống và số bình phải >= 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo thông điệp JSON
        var ticketId = $"NW-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
        var payload = new
        {
            TicketId = ticketId,
            Location = request.Location.Trim(),
            BottleCount = request.BottleCount
        };
        var json = JsonSerializer.Serialize(payload);
        var body = Encoding.UTF8.GetBytes(json);

        // Yêu cầu 6: Khai báo hàng đợi office.water và gửi qua default exchange
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var props = new BasicProperties { Persistent = true };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body);

        Console.WriteLine($"[Server] Đã gửi phiếu {ticketId}: {request.Location} ({request.BottleCount} bình)");

        // Chỉ trả phản hồi sau khi BasicPublishAsync hoàn tất
        return new WaterReply { TicketId = ticketId };
    }
}
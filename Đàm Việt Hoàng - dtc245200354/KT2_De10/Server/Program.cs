using System.Text;
using System.Text.Json;
using Grpc.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using WaterDelivery;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, o => o.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<WaterServiceImpl>();
app.MapGet("/", () => "gRPC WaterDelivery Server is running on http://localhost:5000");

app.Run();

public sealed class WaterServiceImpl : WaterService.WaterServiceBase
{
    private const string QueueName = "office.water";
    private const string RabbitHost = "localhost";

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Địa điểm giao không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Quantity < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bình phải lớn hơn hoặc bằng 1."));
        }

        var location = request.Location.Trim();
        var ticketId = $"W-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var payload = new WaterOrderMessage(ticketId, location, request.Quantity);
        var json = JsonSerializer.Serialize(payload);
        var body = Encoding.UTF8.GetBytes(json);

        var factory = new ConnectionFactory { HostName = RabbitHost };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            body: body,
            cancellationToken: context.CancellationToken);

        Console.WriteLine($"[Server] Đã gửi phiếu {ticketId}: địa điểm='{location}', số bình={request.Quantity}");

        return new WaterReply { TicketId = ticketId };
    }
}

public sealed record WaterOrderMessage(string TicketId, string Location, int Quantity);

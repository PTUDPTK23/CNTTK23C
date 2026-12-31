using System.Text;
using System.Text.Json;
using Grpc.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using WaterService;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

var app = builder.Build();
app.MapGrpcService<WaterDeliveryService>();
app.MapGet("/", () => "Water gRPC Server running.");
app.Run();

public sealed class WaterDeliveryService : WaterDelivery.WaterDeliveryBase
{
    private const string QueueName = "office.water";

    public override async Task<WaterResponse> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Destination) || request.Quantity < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Dia diem khong hop le hoac so binh phai >= 1."));

        var ticketCode = $"TK-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
        var payload = JsonSerializer.Serialize(new { ticketCode, destination = request.Destination.Trim(), quantity = request.Quantity });

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false, arguments: null, cancellationToken: context.CancellationToken);
        var props = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(string.Empty, QueueName, mandatory: false, props, Encoding.UTF8.GetBytes(payload), context.CancellationToken);

        return new WaterResponse { TicketCode = ticketCode };
    }
}
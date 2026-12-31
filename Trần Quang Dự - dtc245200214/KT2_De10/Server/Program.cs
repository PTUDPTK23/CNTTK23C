
using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using WaterDelivery.Grpc;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var serverUrl = builder.Configuration["ServerUrl"] ?? "http://localhost:5005";
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(new Uri(serverUrl).Port, o =>
    {
        o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2;
    });
});

var app = builder.Build();
app.MapGrpcService<WaterServiceImpl>();
app.MapGet("/", () => "Water gRPC Server is running.");
app.Run();

public sealed class WaterServiceImpl : WaterService.WaterServiceBase
{
    private const string QueueName = "office.water";
    private readonly ILogger<WaterServiceImpl> _logger;

    public WaterServiceImpl(ILogger<WaterServiceImpl> logger)
    {
        _logger = logger;
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
    
        if (string.IsNullOrWhiteSpace(request.Location) || request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Location must not be empty/whitespace and bottles must be >= 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var payload = new WaterTicketMessage(
            TicketId: ticketId,
            Location: request.Location.Trim(),
            Bottles: request.Bottles
        );

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: context.CancellationToken);

        _logger.LogInformation(
            "Published ticket {TicketId} -> {Location} ({Bottles})",
            ticketId,
            payload.Location,
            payload.Bottles);

        return new WaterReply { TicketId = ticketId };
    }
}

public sealed record WaterTicketMessage(string TicketId, string Location, int Bottles);
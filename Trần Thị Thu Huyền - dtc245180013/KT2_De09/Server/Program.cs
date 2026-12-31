using System.Text;
using System.Text.Json;
using Grpc.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using Test02Starter.Contracts;

var builder = WebApplication.CreateBuilder(args);

if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) &&
    !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase)))
{
    builder.WebHost.UseUrls("http://localhost:5055");
}

builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(lo => lo.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGrpcService<TicketGrpcService>();

app.Run();

public sealed class RabbitMqPublisher : IAsyncDisposable
{
    private const string QueueName = "exam.rooms";
    private readonly ConnectionFactory _factory = new()
    {
        HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost",
        AutomaticRecoveryEnabled = true
    };
    private readonly SemaphoreSlim _connLock = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            _connection = await _factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _connLock.Release();
        }
    }

    public async Task PublishAsync(TicketMessage message, CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = message.TicketId,
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
        _connLock.Dispose();
    }
}

public class TicketGrpcService(RabbitMqPublisher publisher) : TicketService.TicketServiceBase
{
    public override async Task<TicketReply> PrepareExamRoom(TicketRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode) || request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "RoomCode không được để trống và DeskCount phải >= 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var payload = new TicketMessage(ticketId, request.RoomCode.Trim(), request.DeskCount);

        await publisher.PublishAsync(payload, context.CancellationToken);

        return new TicketReply { TicketId = ticketId };
    }
}

public record TicketMessage(string TicketId, string RoomCode, int DeskCount);

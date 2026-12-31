using System.Text;
using System.Text.Json;
using ExamRoomServer.Contracts;
using RabbitMQ.Client;

namespace ExamRoomServer.Messaging;

/// <summary>
/// Gửi phiếu chuẩn bị phòng thi qua RabbitMQ.
/// Khai báo hàng đợi durable "exam.rooms" và publish qua default exchange
/// với routing key đúng bằng tên hàng đợi.
/// </summary>
public sealed class ExamRoomPublisher : IAsyncDisposable
{
    public const string QueueName = "exam.rooms";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ILogger<ExamRoomPublisher> _logger;
    private IConnection? _connection;
    private IChannel? _channel;

    public ExamRoomPublisher(ILogger<ExamRoomPublisher> logger)
    {
        _logger = logger;
    }

    public async Task PublishTicketAsync(ExamRoomTicket ticket, CancellationToken cancellationToken)
    {
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(ticket));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = ticket.TicketCode,
            Persistent = true
        };

        // IChannel không an toàn khi dùng đồng thời từ nhiều lời gọi gRPC.
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetOrCreateChannelAsync(cancellationToken);

            await channel.BasicPublishAsync(
                exchange: string.Empty,      // default exchange
                routingKey: QueueName,       // định tuyến tới hàng đợi exam.rooms
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Đã gửi phiếu {TicketCode} cho phòng {RoomCode} ({TableCount} bàn) vào hàng đợi {Queue}.",
                ticket.TicketCode, ticket.RoomCode, ticket.TableCount, QueueName);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IChannel> GetOrCreateChannelAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
        {
            return _channel;
        }

        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        if (_connection is null || !_connection.IsOpen)
        {
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }

            var factory = new ConnectionFactory
            {
                HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost",
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
            };

            _connection = await factory.CreateConnectionAsync("ExamRoomServer", cancellationToken);
        }

        var channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);

        // Khai báo hàng đợi bền vững, cùng tham số với phía Worker.
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        _channel = channel;
        return channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _gate.Dispose();
    }
}

using System.Text.Json;
using ExamRoomService.Messages;
using RabbitMQ.Client;

namespace ExamRoomService.Services;

/// <summary>
/// Ket noi RabbitMQ va gui phieu len hang doi exam.rooms qua default exchange.
/// Ket noi duoc tao tai lan goi dau tien (lazy) va dung lai cho cac phieu sau.
/// </summary>
public sealed class ExamRoomTicketPublisher : IAsyncDisposable
{
    public const string QueueName = "exam.rooms";

    private readonly IConfiguration _configuration;
    private readonly ILogger<ExamRoomTicketPublisher> _logger;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;

    public ExamRoomTicketPublisher(
        IConfiguration configuration,
        ILogger<ExamRoomTicketPublisher> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task PublishAsync(ExamRoomTicketMessage ticket, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(ticket);
        var connection = await GetConnectionAsync(cancellationToken);

        // Bat publisher confirm de chi hoan tat sau khi broker xac nhan da nhan thong diep.
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);

        // Khai bao hang doi idempotent voi cung tham so o ca may chu va worker.
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = ticket.TicketId,
            Type = "exam-room-ticket",
            Persistent = true
        };

        // Default exchange la chuoi rong; routing key phai trung ten hang doi.
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        var existing = _connection;
        if (existing is { IsOpen: true })
        {
            return existing;
        }

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                try
                {
                    await _connection.DisposeAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Bo qua loi khi dong ket noi RabbitMQ cu.");
                }

                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = _configuration["RabbitMQ:HostName"] ?? "localhost",
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
            };

            _connection = await factory.CreateConnectionAsync("ExamRoomServer", cancellationToken);
            _logger.LogInformation("Da ket noi RabbitMQ tai {HostName}.", factory.HostName);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        var connection = _connection;
        _connection = null;

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }

        _connectionLock.Dispose();
    }
}

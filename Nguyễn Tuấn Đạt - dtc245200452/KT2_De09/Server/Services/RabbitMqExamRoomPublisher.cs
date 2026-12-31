using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace Server.Services;

public sealed record ExamRoomMessage(string TicketId, string RoomCode, int DeskCount);

public interface IExamRoomPublisher
{
    Task PublishAsync(ExamRoomMessage message, CancellationToken cancellationToken);
}

public sealed class RabbitMqExamRoomPublisher : IExamRoomPublisher, IAsyncDisposable
{
    public const string QueueName = "exam.rooms";

    private static readonly CreateChannelOptions ConfirmChannelOptions = new(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true);

    private readonly ConnectionFactory _factory;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;
    private bool _disposed;

    public RabbitMqExamRoomPublisher(IConfiguration configuration)
    {
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        _factory = new ConnectionFactory
        {
            HostName = hostName
        };
    }

    public async Task PublishAsync(ExamRoomMessage message, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await _syncLock.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var channel = await EnsureChannelAsync(cancellationToken);
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: QueueName,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task<IChannel> EnsureChannelAsync(CancellationToken cancellationToken)
    {
        if (_connection is not { IsOpen: true })
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            _connection = await _factory.CreateConnectionAsync(cancellationToken);
        }

        if (_channel is not { IsOpen: true })
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            _channel = await _connection.CreateChannelAsync(ConfirmChannelOptions, cancellationToken);
            await _channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: cancellationToken);
        }

        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await _syncLock.WaitAsync();
        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }
        }
        finally
        {
            _syncLock.Release();
            _syncLock.Dispose();
        }
    }
}

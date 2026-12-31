using System.Text;
using RabbitMQ.Client;

namespace ExamRoom.Server;

/// <summary>
/// Yêu cầu 6: khai báo queue "exam.rooms" và publish JSON qua default exchange.
/// Dùng API async của RabbitMQ.Client 7.1.2.
/// </summary>
public sealed class RabbitPublisher : IAsyncDisposable
{
    public const string QueueName = "exam.rooms";
    public const string HostName = "localhost";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        await _lock.WaitAsync(ct);
        try
        {
            if (_channel is { IsOpen: true })
                return _channel;

            var factory = new ConnectionFactory { HostName = HostName };
            _connection = await factory.CreateConnectionAsync(ct);
            _channel = await _connection.CreateChannelAsync(cancellationToken: ct);

            // Thuộc tính queue giống worker: durable = true, không exclusive, không auto-delete.
            await _channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: ct);

            return _channel;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task PublishAsync(string json, CancellationToken ct)
    {
        var channel = await GetChannelAsync(ct);
        var body = Encoding.UTF8.GetBytes(json);
        var props = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
        };

        // Default exchange "" với routing key = tên queue.
        // Chỉ trả về sau khi RabbitMQ.Client ghi xong thông điệp lên kết nối.
        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: true,
            basicProperties: props,
            body: body,
            cancellationToken: ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _lock.Dispose();
    }
}

using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace Server;

public sealed class WaterPublisher : IAsyncDisposable
{
    public const string QueueName = "office.water";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is not null)
        {
            return _channel;
        }

        await _gate.WaitAsync(ct);
        try
        {
            if (_channel is null)
            {
                var factory = new ConnectionFactory { HostName = "localhost" };
                _connection = await factory.CreateConnectionAsync(ct);
                _channel = await _connection.CreateChannelAsync(
                    new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                    ct);
                await _channel.QueueDeclareAsync(
                    queue: QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: ct);
            }

            return _channel;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PublishAsync(WaterReceipt receipt, CancellationToken ct)
    {
        var channel = await GetChannelAsync(ct);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receipt));
        var props = new BasicProperties { ContentType = "application/json", DeliveryMode = DeliveryModes.Persistent };

        // Default exchange: routing key must equal the queue name.
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: ct);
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

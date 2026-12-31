using System.Text.Json;
using RabbitMQ.Client;
using Server.Models;

namespace Server.Services;

/// <summary>
/// Kết nối RabbitMQ, khai báo queue office.water và gửi phiếu qua default exchange.
/// Channel được bật publisher confirm để BasicPublishAsync chỉ trả về sau khi broker xác nhận.
/// </summary>
public sealed class WaterPublisher : IAsyncDisposable
{
    public const string QueueName = "office.water";
    public const string DefaultExchange = "";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ILogger<WaterPublisher> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public WaterPublisher(ILogger<WaterPublisher> logger)
    {
        _logger = logger;
    }

    public async Task PublishAsync(WaterOrder order, CancellationToken cancellationToken)
    {
        // JSON dạng: {"ticket":"...","location":"...","bottles":5}
        var body = JsonSerializer.SerializeToUtf8Bytes(order, JsonOptions);

        // IChannel không an toàn khi publish đồng thời nên tuần tự hóa bằng SemaphoreSlim.
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetOrCreateChannelAsync(cancellationToken);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                ContentEncoding = "utf-8",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = order.Ticket,
                Type = "water-order",
            };

            // Default exchange định tuyến theo tên queue, nên routing key chính là "office.water".
            await channel.BasicPublishAsync(
                exchange: DefaultExchange,
                routingKey: QueueName,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IChannel> GetOrCreateChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await CloseBrokerAsync();

        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        // Giữ đúng tham số khai báo với Worker để bên nào khởi động trước cũng được.
        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        _logger.LogInformation("Đã kết nối RabbitMQ và khai báo queue {Queue}.", QueueName);
        return _channel;
    }

    private async Task CloseBrokerAsync()
    {
        if (_channel is not null)
        {
            try
            {
                await _channel.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Bỏ qua lỗi khi đóng channel RabbitMQ cũ.");
            }

            _channel = null;
        }

        if (_connection is not null)
        {
            try
            {
                await _connection.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Bỏ qua lỗi khi đóng connection RabbitMQ cũ.");
            }

            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await CloseBrokerAsync();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}

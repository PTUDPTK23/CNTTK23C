using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

/// <summary>
/// Tiến trình nền kết nối RabbitMQ, khai báo queue office.water và tiêu thụ phiếu giao nước.
/// Worker có thể khởi động trước Server vì tự khai báo queue với cùng tham số.
/// </summary>
public sealed class WaterConsumerService : BackgroundService
{
    public const string QueueName = "office.water";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(3);

    private readonly ILogger<WaterConsumerService> _logger;

    public WaterConsumerService(ILogger<WaterConsumerService> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                // Khai báo queue với đúng tham số như Server để bật bên nào trước cũng được.
                await channel.QueueDeclareAsync(
                    queue: QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                // Mỗi lúc chỉ giao 1 thông điệp chưa được ack cho worker.
                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, ea) => HandleMessageAsync(channel, ea);

                // autoAck: false - chỉ ack sau khi phiếu đã được in ra console.
                await channel.BasicConsumeAsync(
                    queue: QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("Worker đã kết nối RabbitMQ và đang chờ phiếu trên queue {Queue}...", QueueName);

                // Chờ đến khi ứng dụng dừng hoặc kết nối bị đóng để kết nối lại.
                var connectionClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                connection.ConnectionShutdownAsync += (_, _) =>
                {
                    connectionClosed.TrySetResult();
                    return Task.CompletedTask;
                };

                var stopRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                using (stoppingToken.Register(() => stopRequested.TrySetResult()))
                {
                    await Task.WhenAny(connectionClosed.Task, stopRequested.Task);
                }

                if (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                _logger.LogWarning("Kết nối RabbitMQ bị đóng, đang kết nối lại...");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "Không kết nối được RabbitMQ ({Error}), thử lại sau {Seconds} giây...",
                    ex.Message,
                    ReconnectDelay.TotalSeconds);

                try
                {
                    await Task.Delay(ReconnectDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs ea)
    {
        WaterOrder order;
        try
        {
            order = ParseOrder(ea.Body.Span);
        }
        catch (JsonException ex)
        {
            // JSON lỗi cú pháp (hoặc thiếu trường bắt buộc): reject với requeue=false
            // để thông điệp không quay lại queue và worker tiếp tục nhận phiếu kế tiếp.
            _logger.LogWarning(
                "Thông điệp JSON không hợp lệ (deliveryTag={DeliveryTag}), reject với requeue=false: {Error}",
                ea.DeliveryTag,
                ex.Message);
            await RejectAsync(channel, ea.DeliveryTag);
            return;
        }

        try
        {
            // In xong một dòng cho mỗi phiếu rồi mới ack.
            Console.WriteLine(
                $"[Worker] Nhận phiếu: mã phiếu {order.Ticket} | địa điểm giao: {order.Location} | số bình: {order.Bottles}");
            await Console.Out.FlushAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không in được phiếu {Ticket}, reject với requeue=false.", order.Ticket);
            await RejectAsync(channel, ea.DeliveryTag);
            return;
        }

        try
        {
            await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
        }
        catch (Exception ex)
        {
            // Không ack được (ví dụ mất kết nối): broker sẽ giao lại thông điệp chưa được ack.
            _logger.LogError(ex, "Không ack được phiếu {Ticket} (deliveryTag={DeliveryTag}).", order.Ticket, ea.DeliveryTag);
        }
    }

    private static WaterOrder ParseOrder(ReadOnlySpan<byte> body)
    {
        var order = JsonSerializer.Deserialize<WaterOrder>(body, JsonOptions);
        if (order is null || string.IsNullOrWhiteSpace(order.Ticket) || string.IsNullOrWhiteSpace(order.Location))
        {
            throw new JsonException("Thiếu trường bắt buộc (ticket, location).");
        }

        return order;
    }

    private async Task RejectAsync(IChannel channel, ulong deliveryTag)
    {
        try
        {
            await channel.BasicRejectAsync(deliveryTag: deliveryTag, requeue: false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không reject được thông điệp (deliveryTag={DeliveryTag}).", deliveryTag);
        }
    }
}

using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class WaterOrderWorker : BackgroundService
{
    private const string QueueName = "office.water";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string _hostName;
    private readonly ILogger<WaterOrderWorker> _logger;

    public WaterOrderWorker(IConfiguration configuration, ILogger<WaterOrderWorker> logger)
    {
        _hostName = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var order = JsonSerializer.Deserialize<WaterOrderMessage>(json, JsonOptions);

                if (order is null
                    || string.IsNullOrWhiteSpace(order.TicketId)
                    || string.IsNullOrWhiteSpace(order.Location)
                    || order.Bottles < 1)
                {
                    throw new JsonException("Nội dung JSON thiếu hoặc chứa trường dữ liệu không hợp lệ.");
                }

                Console.WriteLine(
                    $"[Worker] Mã phiếu: {order.TicketId} | Địa điểm giao: {order.Location} | Số bình: {order.Bottles}");

                await channel.BasicAckAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine(
                    $"[Worker] Lỗi JSON sai cú pháp, từ chối thông điệp (requeue=false): {ex.Message}");

                await channel.BasicRejectAsync(
                    deliveryTag: ea.DeliveryTag,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Worker đang dừng.
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không mong đợi khi xử lý thông điệp {DeliveryTag}.", ea.DeliveryTag);
                await channel.BasicRejectAsync(
                    deliveryTag: ea.DeliveryTag,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"[Worker] Đang lắng nghe hàng đợi '{QueueName}' trên RabbitMQ ({_hostName})...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Kết thúc bình thường khi dừng dịch vụ.
        }
    }
}

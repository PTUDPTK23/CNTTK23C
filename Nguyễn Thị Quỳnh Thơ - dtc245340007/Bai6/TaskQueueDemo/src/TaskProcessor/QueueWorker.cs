using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker : BackgroundService
{
    private readonly IConnection _connection;
    private readonly IConfiguration _configuration;
    private readonly ILogger<QueueWorker> _logger;
    private static readonly ConcurrentDictionary<string, int> RetryCounts = new();

    public QueueWorker(
        IConnection connection,
        IConfiguration configuration,
        ILogger<QueueWorker> logger)
    {
        _connection = connection;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = _configuration["Worker:Name"] ?? "W1";
        var delaySeconds = _configuration.GetValue<int?>("Worker:DelaySeconds") ?? 2;
        var prefetchCount = (ushort)Math.Clamp(
            _configuration.GetValue<int?>("Worker:PrefetchCount") ?? 1,
            1,
            ushort.MaxValue);

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var deliveryTag = ea.DeliveryTag;
            var rawJson = Encoding.UTF8.GetString(ea.Body.Span);

            TaskMessage? task = null;
            var parseSucceeded = false;

            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(rawJson);
                parseSucceeded = task is not null;
            }
            catch (JsonException)
            {
                parseSucceeded = false;
            }

            if (!parseSucceeded || task is null)
            {
                _logger.LogWarning(
                    "[{Worker}] Thong diep hong, tu choi (nack, requeue=false): {Raw}",
                    workerName,
                    rawJson);

                await channel.BasicNackAsync(
                    deliveryTag: deliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            // Gia lap loi tam thoi cho thong diep co ten chua "tam-thoi" o lan dau tien
            var isTransientTest = task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase);
            if (isTransientTest && RetryCounts.TryAdd(task.TaskId, 1))
            {
                _logger.LogWarning(
                    "[{Worker}] {TaskId} loi tam thoi -> nack, requeue=true (tra lai hang doi)",
                    workerName,
                    task.TaskId);

                await channel.BasicNackAsync(
                    deliveryTag: deliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
                return;
            }

            var retrySuffix = isTransientTest ? " (GIAO LAI)" : string.Empty;
            _logger.LogInformation(
                "[{Worker}] Nhan {TaskId}: {TaskName}{Retry} -> dang xu ly {Delay}s...",
                workerName,
                task.TaskId,
                task.TaskName,
                retrySuffix,
                delaySeconds);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);

                await channel.BasicAckAsync(
                    deliveryTag: deliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);

                _logger.LogInformation(
                    "[{Worker}] Xong {TaskId} -> ack.",
                    workerName,
                    task.TaskId);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Host dang dung, khong ack vi viec chua xong
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "[{Worker}] Loi tam thoi khi xu ly {TaskId} -> nack, requeue=true",
                    workerName,
                    task.TaskId);

                await channel.BasicNackAsync(
                    deliveryTag: deliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "[{Worker}] Dang lang nghe hang doi '{Queue}' (prefetch={Prefetch})...",
            workerName,
            QueueNames.TaskQueue,
            prefetchCount);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("[{Worker}] Dang dong kenh va dung worker...", workerName);
        }
    }
}
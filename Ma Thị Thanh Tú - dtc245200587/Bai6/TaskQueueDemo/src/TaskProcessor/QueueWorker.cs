using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    IConfiguration configuration,
    ILogger<QueueWorker> logger) : BackgroundService
{
    private int _done;
    private int _nacks;
    private readonly HashSet<string> _failedOnceIds = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var name = configuration["Worker:Name"] ?? $"W{Environment.ProcessId % 100}";
        var delaySeconds = configuration.GetValue<int>("Worker:DelaySeconds", 2);
        var prefetchCount = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);

        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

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
            var tag = ea.DeliveryTag;
            var rawText = Encoding.UTF8.GetString(ea.Body.Span);

            try
            {
                var task = JsonSerializer.Deserialize<TaskMessage>(rawText);

                if (task is null)
                {
                    Interlocked.Increment(ref _nacks);
                    logger.LogWarning("[{W}] Thong diep hong, tu choi (nack, requeue=false): {Raw}", name, rawText);
                    await channel.BasicNackAsync(tag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                var isTransientFailure =
                    task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) &&
                    !ea.Redelivered &&
                    _failedOnceIds.Add(task.TaskId);

                if (isTransientFailure)
                {
                    Interlocked.Increment(ref _nacks);
                    logger.LogWarning("[{W}] {Id} loi tam thoi -> nack, requeue=true (tra lai hang doi)", name, task.TaskId);
                    await channel.BasicNackAsync(tag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                    return;
                }

                var delay = task.Priority >= 3 ? 1 : delaySeconds;
                var prefix = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
                logger.LogInformation("[{W}] Nhan {Id} (uu tien {P}): {Name}{Prefix} -> dang xu ly {D}s...",
                    name, task.TaskId, task.Priority, task.TaskName, prefix, delay);

                await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);

                await channel.BasicAckAsync(tag, multiple: false, cancellationToken: stoppingToken);
                var done = Interlocked.Increment(ref _done);
                logger.LogInformation("[{W}] Xong {Id} -> ack. Tong da xu ly: {Done}", name, task.TaskId, done);
            }
            catch (JsonException)
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning("[{W}] Thong diep hong, tu choi (nack, requeue=false): {Raw}", name, rawText);
                await channel.BasicNackAsync(tag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Đang dừng worker bằng Ctrl+C
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _nacks);
                logger.LogError("[{W}] Loi tam thoi ({Msg}) -> nack, requeue=true", name, ex.Message);
                await channel.BasicNackAsync(tag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Bắt khi Ctrl+C để in thống kê
        }
        finally
        {
            logger.LogInformation("[{W}] Dung worker: {Done} viec xong, {Nack} lan nack", name, _done, _nacks);
        }
    }
}
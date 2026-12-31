using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public class QueueWorker(IConnection connection, IConfiguration config, ILogger<QueueWorker> logger) : BackgroundService
{
    private int _processedCount;
    private int _nackCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = config["Worker:Name"] ?? "W1";
        var defaultDelay = config.GetValue("Worker:DelaySeconds", 2);
        var prefetch = (ushort)config.GetValue("Worker:PrefetchCount", 1);

        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: prefetch, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task = null;

            try { task = JsonSerializer.Deserialize<TaskMessage>(json); }
            catch (JsonException) { }

            if (task is null)
            {
                Interlocked.Increment(ref _nackCount);
                logger.LogWarning("[{Worker}] Thong diep hong, tu choi (nack, requeue:false): {Json}", workerName, json);
                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            try
            {
                var delaySec = task.Priority == 3 ? 1 : defaultDelay;
                logger.LogInformation("[{Worker}] Nhan {TaskId} (uu tien {Priority}): {TaskName} -> dang xu ly {Delay}s...",
                    workerName, task.TaskId, task.Priority, task.TaskName, delaySec);

                await Task.Delay(delaySec * 1000, stoppingToken);

                await channel.BasicAckAsync(ea.DeliveryTag, false, cancellationToken: stoppingToken);
                var total = Interlocked.Increment(ref _processedCount);
                logger.LogInformation("[{Worker}] Xong {TaskId} -> ack. Tong da xu ly: {Total}", workerName, task.TaskId, total);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Interlocked.Increment(ref _nackCount);
                logger.LogError(ex, "[{Worker}] {TaskId} loi tam thoi -> nack, requeue:true", workerName, task.TaskId);
                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(queue: QueueNames.TaskQueue, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        logger.LogInformation("[{Worker}] Dang lang nghe '{Queue}' (prefetch={Prefetch})...", workerName, QueueNames.TaskQueue, prefetch);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("[{Worker}] Dung. Tong da lam: {Done}, Tong nack: {Nack}", workerName, _processedCount, _nackCount);
        }
    }
}
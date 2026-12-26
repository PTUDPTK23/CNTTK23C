using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    IConfiguration configuration,
    ILogger<QueueWorker> logger) : BackgroundService
{
    private readonly HashSet<ulong> _retriedTags = [];
    private int _done;
    private int _nacks;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = configuration["Worker:Name"] ?? "W1";
        var delaySeconds = int.TryParse(configuration["Worker:DelaySeconds"], out var d) ? d : 2;
        var prefetchCount = ushort.TryParse(configuration["Worker:PrefetchCount"], out var p) ? p : (ushort)1;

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
            var rawText = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task = null;

            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(rawText);
            }
            catch (JsonException)
            {
                task = null;
            }

            if (task is null)
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning("[{Worker}] Thong diep hong, tu choi (nack, requeue=false): {Raw}", workerName, rawText);
                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            var isTransient = task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase);
            if (isTransient && _retriedTags.Add(ea.DeliveryTag))
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning("[{Worker}] {TaskId} loi tam thoi -> nack, requeue=true (tra lai hang doi)", workerName, task.TaskId);
                await channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
                return;
            }

            var delay = task.Priority >= 3 ? 1 : delaySeconds;
            logger.LogInformation("[{Worker}] Nhan {TaskId} (uu tien {Priority}): {TaskName} -> xu ly {Delay}s...", workerName, task.TaskId, task.Priority, task.TaskName, delay);

            await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);

            await channel.BasicAckAsync(
                deliveryTag: ea.DeliveryTag,
                multiple: false,
                cancellationToken: stoppingToken);

            Interlocked.Increment(ref _done);
            logger.LogInformation("[{Worker}] Xong {TaskId} -> ack. (da xong: {Done})", workerName, task.TaskId, _done);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("[{Worker}] Dang lang nghe '{Queue}' (prefetch={Prefetch}, delayMacDinh={Delay}s)...", workerName, QueueNames.TaskQueue, prefetchCount, delaySeconds);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("[{Worker}] Dung worker: {Done} viec xong, {Nack} lan nack", workerName, _done, _nacks);
        }
    }
}
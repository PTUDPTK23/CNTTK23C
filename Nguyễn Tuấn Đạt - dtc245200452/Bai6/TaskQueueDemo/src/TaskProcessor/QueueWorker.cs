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
    private readonly string _name = configuration["Worker:Name"] ?? "W1";
    private readonly int _delaySeconds = configuration.GetValue<int?>("Worker:DelaySeconds") ?? 2;
    private readonly ushort _prefetchCount = configuration.GetValue<ushort?>("Worker:PrefetchCount") ?? 1;
    private int _done;
    private int _nacks;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        if (_prefetchCount > 0)
        {
            await channel.BasicQosAsync(
                prefetchSize: 0,
                prefetchCount: _prefetchCount,
                global: false,
                cancellationToken: stoppingToken);
        }

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task = null;

            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(json);
            }
            catch (JsonException)
            {
                // Keep task null so malformed JSON is nacked without requeue.
            }

            if (task is null)
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning(
                    "[{W}] Thong diep hong, tu choi (nack, requeue=false): {Payload}",
                    _name,
                    json);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            if (!ea.Redelivered && task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Increment(ref _nacks);
                logger.LogWarning(
                    "[{W}] {Id} loi tam thoi -> nack, requeue=true (tra lai hang doi)",
                    _name,
                    task.TaskId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                return;
            }

            var delay = task.Priority >= 3 ? 1 : _delaySeconds;
            var redeliveredNote = ea.Redelivered ? " (GIAO LAI)" : string.Empty;

            logger.LogInformation(
                "[{W}] Nhan {Id}: {Name} (uu tien {P}){Redelivered} -> dang xu ly {Delay}s...",
                _name,
                task.TaskId,
                task.TaskName,
                task.Priority,
                redeliveredNote,
                delay);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Leave message unacked when shutting down mid-processing so broker requeues it.
                return;
            }

            var done = Interlocked.Increment(ref _done);
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            logger.LogInformation(
                "[{W}] Xong {Id} -> ack. Tong da xu ly: {Done}",
                _name,
                task.TaskId,
                done);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "[{W}] Dang lang nghe hang doi '{Queue}' (prefetch={Prefetch}, delay={Delay}s).",
            _name,
            QueueNames.TaskQueue,
            _prefetchCount,
            _delaySeconds);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            logger.LogInformation(
                "[{W}] Dung worker: {Done} viec xong, {Nack} lan nack",
                _name,
                Volatile.Read(ref _done),
                Volatile.Read(ref _nacks));
        }
    }
}

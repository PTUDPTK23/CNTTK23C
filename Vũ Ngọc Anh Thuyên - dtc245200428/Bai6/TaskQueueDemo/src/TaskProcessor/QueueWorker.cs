using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker : BackgroundService
{
    private readonly IConnection _connection;
    private readonly ILogger<QueueWorker> _logger;
    private readonly string _workerName;
    private readonly int _delaySeconds;
    private readonly ushort _prefetchCount;

    private int _done;
    private int _nacks;

    public QueueWorker(
        IConnection connection,
        IConfiguration configuration,
        ILogger<QueueWorker> logger)
    {
        _connection = connection;
        _logger = logger;
        _workerName = configuration["Worker:Name"] ?? "W1";
        _delaySeconds = Math.Max(0, configuration.GetValue<int?>("Worker:DelaySeconds") ?? 2);
        var configuredPrefetch = configuration.GetValue<int?>("Worker:PrefetchCount") ?? 1;
        _prefetchCount = (ushort)Math.Clamp(configuredPrefetch, 1, ushort.MaxValue);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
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
            prefetchCount: _prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawJson = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task;

            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(rawJson);
            }
            catch (JsonException)
            {
                Interlocked.Increment(ref _nacks);
                _logger.LogWarning(
                    "[{Worker}] Thong diep hong (JSON loi), tu choi -> NACK (requeue=false): {Payload}",
                    _workerName, rawJson);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            if (task is null || string.IsNullOrWhiteSpace(task.TaskId))
            {
                Interlocked.Increment(ref _nacks);
                _logger.LogWarning(
                    "[{Worker}] Thong diep rong/thieu TaskId, tu choi -> NACK (requeue=false): {Payload}",
                    _workerName, rawJson);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            var delaySeconds = task.Priority >= 3 ? 1 : _delaySeconds;
            var redeliveredFlag = ea.Redelivered ? " (GIAO LAI)" : string.Empty;

            _logger.LogInformation(
                "[{Worker}] Nhan {TaskId}: {TaskName} (uu tien {Priority}){Redelivered} -> dang xu ly {Delay}s...",
                _workerName, task.TaskId, task.TaskName, task.Priority, redeliveredFlag, delaySeconds);

            try
            {
                if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
                {
                    Interlocked.Increment(ref _nacks);
                    _logger.LogWarning(
                        "[{Worker}] {TaskId} gap loi tam thoi lan dau -> NACK (requeue=true, tra lai hang doi)",
                        _workerName, task.TaskId);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                    return;
                }

                var sw = Stopwatch.StartNew();
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                sw.Stop();

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
                var totalDone = Interlocked.Increment(ref _done);

                _logger.LogInformation(
                    "[{Worker}] Xong {TaskId} (uu tien {Priority}){Redelivered} sau {ElapsedMs}ms -> ACK. Tong da xu ly: {Done}",
                    _workerName, task.TaskId, task.Priority, redeliveredFlag, sw.ElapsedMilliseconds, totalDone);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "[{Worker}] Dang dung giua chung khi xu ly {TaskId} -> khong ACK de broker giao lai.",
                    _workerName, task.TaskId);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _nacks);
                var shouldRequeue = !ea.Redelivered;
                _logger.LogError(
                    ex,
                    "[{Worker}] Loi khi xu ly {TaskId} (redelivered={Redelivered}) -> NACK (requeue={Requeue})",
                    _workerName, task.TaskId, ea.Redelivered, shouldRequeue);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: shouldRequeue);
            }
        };

        var consumerTag = await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "[{Worker}] Dang lang nghe hang doi '{Queue}' (prefetch={Prefetch}, delay={Delay}s). Nhan Ctrl+C de dung.",
            _workerName, QueueNames.TaskQueue, _prefetchCount, _delaySeconds);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Graceful Ctrl+C shutdown
        }
        finally
        {
            try
            {
                if (channel.IsOpen)
                {
                    await channel.BasicCancelAsync(consumerTag);
                }
            }
            catch
            {
                // Ignore cancellation errors during shutdown
            }

            _logger.LogInformation(
                "[{Worker}] Dung worker: {Done} viec xong, {Nacks} lan NACK.",
                _workerName, Volatile.Read(ref _done), Volatile.Read(ref _nacks));
        }
    }
}

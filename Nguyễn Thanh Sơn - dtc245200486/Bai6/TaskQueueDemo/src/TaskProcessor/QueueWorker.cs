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
    private readonly int _delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
    private readonly ushort _prefetchCount = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);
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

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: _prefetchCount, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task;
            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(json);
            }
            catch (JsonException)
            {
                task = null;
            }

            // 1. Thong diep hong -> tu choi, khong dua lai hang doi
            if (task is null)
            {
                _nacks++;
                logger.LogWarning("[{W}] Thong diep hong, tu choi (nack, requeue=false): {Raw}", _name, json);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            // 2. Gia lap loi tam thoi o lan giao dau tien -> nack, requeue=true
            if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
            {
                _nacks++;
                logger.LogWarning("[{W}] {Id} loi tam thoi -> nack, requeue=true (tra lai hang doi)", _name, task.TaskId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                return;
            }

            // 3. Xu ly binh thuong -> ack sau khi xong
            var delay = task.Priority >= 3 ? 1 : _delaySeconds;
            var redeliverTag = ea.Redelivered ? " (GIAO LAI)" : "";
            logger.LogInformation("[{W}] Nhan {Id}: {Name} (uu tien {P}){Redeliv} -> dang xu ly {D}s...",
                _name, task.TaskId, task.TaskName, task.Priority, redeliverTag, delay);

            await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);

            _done++;
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            logger.LogInformation("[{W}] Xong {Id} -> ack. Tong da xu ly: {Done}", _name, task.TaskId, _done);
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
        }

        logger.LogInformation("[{W}] Dung worker: {Done} viec xong, {Nack} lan nack", _name, _done, _nacks);
    }
}

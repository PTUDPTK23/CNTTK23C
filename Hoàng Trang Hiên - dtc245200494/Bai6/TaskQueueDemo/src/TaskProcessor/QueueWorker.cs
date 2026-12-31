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

        // Prefetch (slide 39): đặt NGAY sau QueueDeclare, trước BasicConsume
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: _prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);

            // Tình huống 3: JSON hỏng / không đọc được -> nack, requeue: false (bỏ)
            TaskMessage? task;
            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(json);
            }
            catch (JsonException)
            {
                task = null;
            }

            if (task is null)
            {
                logger.LogWarning("[{W}] Thong diep hong, tu choi (nack, requeue=false): {Json}", _name, json);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            try
            {
                // Tình huống 2: Giả lập lỗi tạm thời ở lần giao đầu -> nack, requeue: true (trả lại hàng đợi)
                if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
                {
                    logger.LogWarning("[{W}] {Id} loi tam thoi -> nack, requeue=true (tra lai hang doi)", _name, task.TaskId);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                    return;
                }

                // Tình huống 1: Xử lý bình thường -> xong mới ack
                var redelivered = ea.Redelivered ? " (GIAO LAI)" : "";
                logger.LogInformation("[{W}] Nhan {Id}: {Name}{Redelivered} -> dang xu ly {Delay}s...",
                    _name, task.TaskId, task.TaskName, redelivered, _delaySeconds);

                await Task.Delay(TimeSpan.FromSeconds(_delaySeconds));

                var total = Interlocked.Increment(ref _done);
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
                logger.LogInformation("[{W}] Xong {Id} -> ack. Tong da xu ly: {Total}", _name, task.TaskId, total);
            }
            catch (Exception ex)
            {
                // Lỗi tạm thời phát sinh khi xử lý -> trả lại hàng đợi
                logger.LogError(ex, "[{W}] Loi khi xu ly {Id} -> nack, requeue=true", _name, task.TaskId);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("[{W}] Dang lang nghe '{Queue}' (prefetch={Prefetch})...",
            _name, QueueNames.TaskQueue, _prefetchCount);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
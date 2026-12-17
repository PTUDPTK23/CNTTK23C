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
    private readonly ushort _prefetch = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);
    private int _done;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: _prefetch, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            TaskMessage? task;

            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(json);
            }
            catch
            {
                logger.LogWarning("[{W}] Thong diep hong, tu choi (nack, requeue=false): {Json}", _name, json);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            if (task is null)
            {
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            var redelivered = ea.Redelivered ? " (GIAO LAI)" : "";
            logger.LogInformation("[{W}] Nhan {Id}: {Name}{Redelivered} -> dang xu ly {Delay}s...",
                _name, task.TaskId, task.TaskName, redelivered, _delaySeconds);

            await Task.Delay(TimeSpan.FromSeconds(_delaySeconds), stoppingToken);

            var total = Interlocked.Increment(ref _done);
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            logger.LogInformation("[{W}] Xong {Id} -> ack. Tong da xu ly: {Total}", _name, task.TaskId, total);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}


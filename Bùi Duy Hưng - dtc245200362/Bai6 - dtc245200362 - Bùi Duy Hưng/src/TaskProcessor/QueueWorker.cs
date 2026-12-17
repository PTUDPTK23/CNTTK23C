using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    ILogger<QueueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken); // (1)

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken); // (2)

        var consumer = new AsyncEventingBasicConsumer(channel); // (3)
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            var task = JsonSerializer.Deserialize<TaskMessage>(json);

            if (task is null)
            {
                logger.LogWarning("Thong diep hong, tu choi (nack, requeue=false): {Json}", json);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            logger.LogInformation("Nhan {TaskId}: {TaskName} -> dang xu ly...", task.TaskId, task.TaskName);
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            logger.LogInformation("Xong {TaskId} -> ack.", task.TaskId);

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken); // (4)

        logger.LogInformation("QueueWorker dang lang nghe hang doi '{Queue}'. Nhan Ctrl+C de dung.", QueueNames.TaskQueue);
        await Task.Delay(Timeout.Infinite, stoppingToken); // (5)
    }
}
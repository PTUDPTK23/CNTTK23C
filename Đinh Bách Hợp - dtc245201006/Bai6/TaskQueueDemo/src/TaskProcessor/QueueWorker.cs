using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(IConnection connection, ILogger<QueueWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var channel = await connection.CreateChannelAsync();                    // (1)
        await channel.QueueDeclareAsync(QueueNames.TaskQueue, durable: true,
            exclusive: false, autoDelete: false);                               // (2)

        var consumer = new AsyncEventingBasicConsumer(channel);                 // (3)
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            var task = JsonSerializer.Deserialize<TaskMessage>(json);
            if (task is null) return;   // JSON hong: se xu ly o buoc 7

            logger.LogInformation("Nhan {Id}: {Name} -> dang xu ly 2s...",
                task.TaskId, task.TaskName);
            await Task.Delay(TimeSpan.FromSeconds(2));

            // ... xu ly, roi ack/nack (buoc 7)
        };

        await channel.BasicConsumeAsync(QueueNames.TaskQueue,
            autoAck: false, consumer: consumer);                                // (4)

        await Task.Delay(Timeout.Infinite, stoppingToken);                      // (5)
    }
}
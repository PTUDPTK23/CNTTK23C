using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);

var workerName = Environment.GetEnvironmentVariable("WORKER_NAME")
    ?? (args.Length > 0 ? args[0] : "W1");
var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";

builder.Services.AddSingleton(new WorkerOptions(workerName, hostName));
builder.Services.AddHostedService<TaskQueueWorker>();

var host = builder.Build();
await host.RunAsync();

internal sealed record WorkerOptions(string WorkerName, string HostName);

internal sealed class TaskQueueWorker(
    WorkerOptions options,
    ILogger<TaskQueueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = options.HostName
        };

        await using var connection = await factory.CreateConnectionAsync($"TaskProcessor-{options.WorkerName}", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // Giới hạn mỗi worker chỉ nhận tối đa 1 tin chưa ACK tại một thời điểm
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawBody = Encoding.UTF8.GetString(ea.Body.Span);

            try
            {
                var task = JsonSerializer.Deserialize<TaskMessage>(rawBody);
                if (task is null || string.IsNullOrWhiteSpace(task.TaskId))
                {
                    logger.LogWarning("[{Worker}] Tin khong hop le, NACK (requeue: false): {Body}", options.WorkerName, rawBody);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                // Mô phỏng lỗi tạm thời nếu tên công việc chứa "loi" (không phân biệt hoa thường)
                if (task.TaskName.Contains("loi", StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogWarning("[{Worker}] Gap loi tam thoi khi xu ly {TaskId} ({TaskName}), NACK (requeue: true)",
                        options.WorkerName, task.TaskId, task.TaskName);
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                    return;
                }

                logger.LogInformation("[{Worker}] Dang xu ly {TaskId}: {TaskName} (Priority={Priority})",
                    options.WorkerName, task.TaskId, task.TaskName, task.Priority);

                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                logger.LogInformation("[{Worker}] Hoan tat & ACK {TaskId}", options.WorkerName, task.TaskId);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "[{Worker}] JSON hong, NACK (requeue: false): {Body}", options.WorkerName, rawBody);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Đang tắt ứng dụng
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[{Worker}] Loi bat ngo, NACK (requeue: true)", options.WorkerName);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("[{Worker}] Da san sang lang nghe '{Queue}' tai {Host}...",
            options.WorkerName, QueueNames.TaskQueue, options.HostName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
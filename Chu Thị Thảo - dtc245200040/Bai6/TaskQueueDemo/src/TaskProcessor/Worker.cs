
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public class Worker(
    ILogger<Worker> logger,
    IConfiguration configuration) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        var workerName = configuration["RabbitMQ:WorkerName"] ?? "Worker-1";

        var delaySeconds = int.TryParse(
            configuration["RabbitMQ:DelaySeconds"], out var delay)
            ? delay : 2;

        var prefetchCount = ushort.TryParse(
            configuration["RabbitMQ:PrefetchCount"], out var prefetch)
            ? prefetch : (ushort)1;

        var factory = new ConnectionFactory
        {
            HostName = hostName,
            UserName = "guest",
            Password = "guest"
        };

        logger.LogInformation(
            "{WorkerName} dang ket noi RabbitMQ tai {HostName}",
            workerName, hostName);

        await using var connection =
            await factory.CreateConnectionAsync(stoppingToken);

        await using var channel =
            await connection.CreateChannelAsync(
                cancellationToken: stoppingToken);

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

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            try
            {
                var message = JsonSerializer.Deserialize<TaskMessage>(
                    eventArgs.Body.Span);

                if (message is null)
                {
                    throw new JsonException("Message khong hop le.");
                }

                logger.LogInformation(
                    "{WorkerName} nhan Task: {TaskId} - {TaskName}, Priority: {Priority}",
                    workerName,
                    message.TaskId,
                    message.TaskName,
                    message.Priority);

                // Loi gia lap de kiem tra requeue
                if (message.TaskName.Contains(
                    "REQUEUE-TEST",
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Loi tam thoi de kiem tra requeue.");
                }

                var actualDelaySeconds = message.Priority == 3
                    ? 1
                    : delaySeconds;

                logger.LogInformation(
                    "{WorkerName}: Xu ly Task {TaskId} voi Priority {Priority}, Delay {DelaySeconds}s",
                    workerName,
                    message.TaskId,
                    message.Priority,
                    actualDelaySeconds);

                await Task.Delay(
                    TimeSpan.FromSeconds(actualDelaySeconds),
                    stoppingToken);

                logger.LogInformation(
                    "{WorkerName} da xu ly xong Task: {TaskId}",
                    workerName,
                    message.TaskId);

                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                logger.LogError(
                    ex, "{WorkerName}: Message JSON khong hop le",
                    workerName);

                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation(
                    "{WorkerName} dang dung.",
                    workerName);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex, "{WorkerName}: Loi khi xu ly message",
                    workerName);

                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "{WorkerName} dang lang nghe Queue {QueueName}. Prefetch: {Prefetch}",
            workerName,
            QueueNames.TaskQueue,
            prefetchCount);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("{WorkerName} da dung.", workerName);
        }
    }
}

using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class Worker(
    IConfiguration configuration,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        var workerName = configuration["Worker:Name"] ?? "W1";
        var delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
        var prefetchCount = configuration.GetValue("Worker:PrefetchCount", (ushort)1);

        if (delaySeconds < 0)
        {
            throw new InvalidOperationException("Worker:DelaySeconds cannot be negative.");
        }

        if (prefetchCount == 0)
        {
            throw new InvalidOperationException("Worker:PrefetchCount must be greater than zero.");
        }

        var factory = new ConnectionFactory { HostName = hostName };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(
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
            TaskMessage message;

            try
            {
                message = JsonSerializer.Deserialize<TaskMessage>(eventArgs.Body.Span)
                    ?? throw new JsonException("Message body was JSON null.");

                if (string.IsNullOrWhiteSpace(message.TaskId)
                    || string.IsNullOrWhiteSpace(message.TaskName))
                {
                    throw new JsonException("TaskId and TaskName are required.");
                }
            }
            catch (JsonException exception)
            {
                logger.LogWarning(
                    exception,
                    "Worker {WorkerName} rejected invalid JSON message {MessageId}.",
                    workerName,
                    eventArgs.BasicProperties.MessageId);
                await channel.BasicNackAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            try
            {
                logger.LogInformation(
                    "Worker {WorkerName} started task {TaskId}: {TaskName} (priority {Priority}).",
                    workerName,
                    message.TaskId,
                    message.TaskName,
                    message.Priority);

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);

                logger.LogInformation(
                    "Worker {WorkerName} completed task {TaskId}: {TaskName}.",
                    workerName,
                    message.TaskId,
                    message.TaskName);

                await channel.BasicAckAsync(
                    deliveryTag: eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Leave the delivery unacknowledged so RabbitMQ can redeliver it.
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Worker {WorkerName} failed task {TaskId}; requeueing it.",
                    workerName,
                    message.TaskId);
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
            "Worker {WorkerName} listening on {Queue} at RabbitMQ host {HostName}.",
            workerName,
            QueueNames.TaskQueue,
            hostName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

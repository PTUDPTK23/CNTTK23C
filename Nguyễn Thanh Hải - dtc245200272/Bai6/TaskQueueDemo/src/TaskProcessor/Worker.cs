using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    IOptions<WorkerOptions> workerOptions,
    ILogger<QueueWorker> logger) : BackgroundService
{
    private int _completedCount;
    private int _nackCount;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = workerOptions.Value;
        var prefetchCount = (ushort)Math.Clamp(options.PrefetchCount, 1, ushort.MaxValue);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, prefetchCount, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            TaskMessage? message;
            try
            {
                var json = Encoding.UTF8.GetString(delivery.Body.Span);
                message = JsonSerializer.Deserialize<TaskMessage>(json);
                if (message is null || string.IsNullOrWhiteSpace(message.TaskId) ||
                    string.IsNullOrWhiteSpace(message.TaskName))
                {
                    throw new JsonException("Task message is missing required fields.");
                }
            }
            catch (JsonException exception)
            {
                logger.LogWarning(exception, "Invalid JSON message; rejecting without requeue.");
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
                Interlocked.Increment(ref _nackCount);
                return;
            }

            try
            {
                logger.LogInformation(
                    "Worker {WorkerName} processing {TaskName} ({TaskId}), priority {Priority}",
                    options.Name,
                    message.TaskName,
                    message.TaskId,
                    message.Priority);
                var delaySeconds = message.Priority >= 3 ? 1 : Math.Max(0, options.DelaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
                Interlocked.Increment(ref _completedCount);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
                Interlocked.Increment(ref _nackCount);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Temporary failure processing task {TaskId}.", message.TaskId);
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
                Interlocked.Increment(ref _nackCount);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            Console.WriteLine(
                $"Worker {options.Name} stopped. Completed: {_completedCount}; Nack: {_nackCount}.");
        }
    }
}

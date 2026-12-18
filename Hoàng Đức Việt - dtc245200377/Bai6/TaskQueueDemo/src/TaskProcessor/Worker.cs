using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public class Worker(
    ILogger<Worker> logger,
    IConnection connection,
    IConfiguration configuration) : BackgroundService
{
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerName = configuration["Worker:Name"] ?? "Worker-1";
        var delaySeconds = configuration.GetValue<int?>("Worker:DelaySeconds") ?? 2;
        var prefetchCount = configuration.GetValue<ushort?>("Worker:PrefetchCount") ?? 1;

        _channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "[{WorkerName}] San sang lang nghe hang doi '{Queue}' (DelaySeconds={DelaySeconds}, PrefetchCount={PrefetchCount})",
            workerName,
            QueueNames.TaskQueue,
            delaySeconds,
            prefetchCount);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

            TaskMessage? task;
            try
            {
                task = JsonSerializer.Deserialize<TaskMessage>(rawJson);
                if (task is null || string.IsNullOrWhiteSpace(task.TaskId))
                {
                    throw new JsonException("TaskMessage khong hop le hoac thieu TaskId.");
                }
            }
            catch (JsonException ex)
            {
                logger.LogError(
                    "[{WorkerName}] JSON hong (DeliveryTag={Tag}): {Error} -> BasicNackAsync(requeue: false)",
                    workerName,
                    ea.DeliveryTag,
                    ex.Message);

                await _channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            try
            {
                logger.LogInformation(
                    "[{WorkerName}] Nhan viec {TaskId} ({TaskName}) | Priority={Priority} | Redelivered={Redelivered}",
                    workerName,
                    task.TaskId,
                    task.TaskName,
                    task.Priority,
                    ea.Redelivered);

                if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
                {
                    throw new InvalidOperationException($"Loi tam thoi khi xu ly {task.TaskId} ({task.TaskName}).");
                }

                if (delaySeconds > 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                }

                await _channel.BasicAckAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);

                logger.LogInformation(
                    "[{WorkerName}] Da xu ly xong {TaskId} ({TaskName}) -> BasicAckAsync",
                    workerName,
                    task.TaskId,
                    task.TaskName);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    "[{WorkerName}] Loi tam thoi voi {TaskId}: {Error} -> BasicNackAsync(requeue: true)",
                    workerName,
                    task.TaskId,
                    ex.Message);

                await _channel.BasicNackAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await _channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken);
            await _channel.DisposeAsync();
        }

        await base.StopAsync(cancellationToken);
    }
}

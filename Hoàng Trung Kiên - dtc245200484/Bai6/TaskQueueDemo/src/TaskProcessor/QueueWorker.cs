
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(
    IConnection connection,
    IConfiguration configuration) : BackgroundService
{
    private static readonly ConcurrentDictionary<string, bool>
        RetriedTasks = new();

    private int _done;
    private int _nacks;

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var workerName = configuration["Worker:Name"] ?? "W1";

        var delaySeconds = configuration.GetValue<int>(
            "Worker:DelaySeconds", 2);

        var prefetchCount = configuration.GetValue<ushort>(
            "Worker:PrefetchCount", 1);

        await using var channel =
            await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: prefetchCount,
            global: false);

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

            if (task is null)
            {
                Console.WriteLine(
                    $"[{workerName}] Thong diep hong, tu choi (nack, requeue=false): {json}");

                Interlocked.Increment(ref _nacks);

                await channel.BasicNackAsync(
                    ea.DeliveryTag,
                    multiple: false,
                    requeue: false);

                return;
            }

            if (task.TaskName.Contains(
                    "tam-thoi", StringComparison.OrdinalIgnoreCase)
                && RetriedTasks.TryAdd(task.TaskId, true))
            {
                Console.WriteLine(
                    $"[{workerName}] {task.TaskId} loi tam thoi -> nack, requeue=true");

                Interlocked.Increment(ref _nacks);

                await channel.BasicNackAsync(
                    ea.DeliveryTag,
                    multiple: false,
                    requeue: true);

                return;
            }

            var actualDelay = task.Priority >= 3 ? 1 : delaySeconds;

            Console.WriteLine(
                $"[{workerName}] Nhan {task.TaskId} (uu tien {task.Priority}): {task.TaskName} -> dang xu ly {actualDelay}s...");

            await Task.Delay(
                TimeSpan.FromSeconds(actualDelay),
                stoppingToken);

            Console.WriteLine(
                $"[{workerName}] Xong {task.TaskId} -> ack.");

            await channel.BasicAckAsync(
                ea.DeliveryTag,
                multiple: false);

            Interlocked.Increment(ref _done);
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer);

        Console.WriteLine(
            $"[{workerName}] Worker dang lang nghe hang doi {QueueNames.TaskQueue}...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Worker dung bang Ctrl+C.
        }
        finally
        {
            Console.WriteLine(
                $"[{workerName}] Dung worker: {Volatile.Read(ref _done)} viec xong, {Volatile.Read(ref _nacks)} lan nack.");
        }
    }
}

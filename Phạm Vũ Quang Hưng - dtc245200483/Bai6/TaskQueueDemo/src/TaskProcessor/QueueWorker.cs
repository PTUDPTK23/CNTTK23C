using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public class QueueWorker(IConnection connection, IConfiguration configuration) : BackgroundService
{
    private readonly string _name = configuration["Worker:Name"] ?? "W1";
    private readonly int _delaySeconds = int.TryParse(configuration["Worker:DelaySeconds"], out var d) ? d : 2;
    private readonly ushort _prefetchCount = ushort.TryParse(configuration["Worker:PrefetchCount"], out var p) ? p : (ushort)1;
    private int _done;
    private int _nacks;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: _prefetchCount,
            global: false,
            cancellationToken: stoppingToken);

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
                Interlocked.Increment(ref _nacks);
                Console.WriteLine($"[{_name}] Thong diep hong, tu choi (nack, requeue=false): {json}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            if (task is null)
            {
                Interlocked.Increment(ref _nacks);
                Console.WriteLine($"[{_name}] Thong diep rong, tu choi (nack, requeue=false): {json}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            try
            {
                if (task.TaskName.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
                {
                    throw new InvalidOperationException("Loi tam thoi khi xu ly cong viec.");
                }

                var delay = task.Priority >= 3 ? 1 : _delaySeconds;
                var redeliveredTag = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
                Console.WriteLine($"[{_name}] Nhan {task.TaskId}: {task.TaskName} (uu tien {task.Priority}){redeliveredTag} -> dang xu ly {delay}s...");

                await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);

                var done = Interlocked.Increment(ref _done);
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                Console.WriteLine($"[{_name}] Xong {task.TaskId} -> ack. Tong da xu ly: {done}");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Host dang dung: khong ack de broker tu giao lai khi kenh dong
            }
            catch
            {
                Interlocked.Increment(ref _nacks);
                Console.WriteLine($"[{_name}] {task.TaskId} loi tam thoi -> nack, requeue=true (tra lai hang doi)");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueNames.TaskQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"[{_name}] Dang lang nghe hang doi '{QueueNames.TaskQueue}' (prefetch={_prefetchCount}, delay={_delaySeconds}s)...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dung gon khi nhan Ctrl+C
        }

        Console.WriteLine($"[{_name}] Dung worker: {_done} viec xong, {_nacks} lan nack");
    }
}

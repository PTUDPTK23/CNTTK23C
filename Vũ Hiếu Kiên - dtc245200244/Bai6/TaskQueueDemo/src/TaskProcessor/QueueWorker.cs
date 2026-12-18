using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

public sealed class QueueWorker(IConnection connection, IConfiguration configuration) : BackgroundService
{
    private string _name = "W1";
    private int _delaySeconds = 2;
    private int _prefetchCount = 1;
    private int _done;
    private int _nacks;
    private int _inFlight;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _name = configuration["Worker:Name"] ?? "W1";
        _delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
        _prefetchCount = configuration.GetValue("Worker:PrefetchCount", 1);

        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueNames.TaskQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // Mỗi worker chỉ cầm tối đa prefetchCount việc chưa ack -> chia việc công bằng.
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: (ushort)Math.Clamp(_prefetchCount, 0, ushort.MaxValue),
            global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            Interlocked.Increment(ref _inFlight);
            try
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

                // Trường hợp 3: không đọc được -> nack, requeue=false (bỏ, không đoán).
                if (task is null)
                {
                    Interlocked.Increment(ref _nacks);
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] Thong diep hong, tu choi (nack, requeue=false): {json}");
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                var redelivered = ea.Redelivered ? " (GIAO LAI)" : string.Empty;

                // Trường hợp 2: lỗi tạm -> nack, requeue=true (trả lại hàng đợi).
                // Việc có tên "tam-thoi" lỗi ở lần giao đầu, lần giao lại thì xử lý bình thường.
                if (task.TaskName.StartsWith("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
                {
                    Interlocked.Increment(ref _nacks);
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] {task.TaskId} loi tam thoi -> nack, requeue=true (tra lai hang doi)");
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                    return;
                }

                // Luyện tập PI 6.2: ưu tiên 3 làm 1 giây thay vì 2 giây.
                var delay = task.Priority >= 3 ? 1 : _delaySeconds;
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] Nhan {task.TaskId} (uu tien {task.Priority}){redelivered}: {task.TaskName} -> dang xu ly {delay}s...");

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // Dừng giữa chừng trước khi ack: nhường lại thông điệp cho worker khác.
                    Interlocked.Increment(ref _nacks);
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] Dung giua chung viec {task.TaskId} -> nack, requeue=true (nhuong cho worker khac)");
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
                    return;
                }

                // Trường hợp 1: xong -> ack (broker xóa thông điệp).
                var total = Interlocked.Increment(ref _done);
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] Xong {task.TaskId} -> ack. Tong da xu ly: {total}");
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        };

        var consumerTag = await channel.BasicConsumeAsync(queue: QueueNames.TaskQueue,
            autoAck: false, consumer: consumer, cancellationToken: stoppingToken);

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] Dang lang nghe '{QueueNames.TaskQueue}' (prefetch={_prefetchCount}, delay={_delaySeconds}s). Nhan Ctrl+C de dung.");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Host dừng bình thường.
        }

        // Ngừng nhận việc mới, chờ handler đang dở kịp nack trước khi tổng kết và đóng kênh.
        try
        {
            await channel.BasicCancelAsync(consumerTag, cancellationToken: CancellationToken.None);
        }
        catch
        {
            // Kênh có thể đã đóng nếu kết nối rớt.
        }

        for (var i = 0; i < 40 && Volatile.Read(ref _inFlight) > 0; i++)
        {
            await Task.Delay(50);
        }

        // Câu 3 (mở rộng): tổng kết khi worker dừng.
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{_name}] Dung worker: {Volatile.Read(ref _done)} viec xong, {Volatile.Read(ref _nacks)} lan nack");
    }
}

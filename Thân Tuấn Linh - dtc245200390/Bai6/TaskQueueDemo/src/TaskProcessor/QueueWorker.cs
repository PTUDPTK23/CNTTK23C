using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TaskProcessor;

/// <summary>
/// Consumer chạy nền trong Worker Service (Mã nguồn 6.5, 6.6, 6.9).
/// Dùng notify: đăng ký ReceivedAsync, RabbitMQ chủ động đẩy thông điệp tới.
/// autoAck:false + chỉ BasicAckAsync sau khi xử lý xong => at-least-once.
/// </summary>
public sealed class QueueWorker : BackgroundService
{
    private static readonly object ConsoleLock = new();

    private readonly IConnection _connection;
    private readonly IConfiguration _configuration;
    private readonly string _name;
    private readonly int _delaySeconds;
    private readonly ushort _prefetchCount;

    private int _done;
    private int _nacks;

    public QueueWorker(IConnection connection, IConfiguration configuration)
    {
        _connection = connection;
        _configuration = configuration;
        _name = configuration["Worker:Name"] ?? "W1";
        _delaySeconds = configuration.GetValue("Worker:DelaySeconds", 2);
        _prefetchCount = configuration.GetValue<ushort>("Worker:PrefetchCount", 1);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Mỗi worker một kênh logic riêng trên connection dùng chung.
            await using var channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

            // Khai báo hàng đợi bền vững, cùng tham số với MessageSender (Mã nguồn 6.2).
            await channel.QueueDeclareAsync(
                queue: QueueNames.TaskQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            // Prefetch: mỗi worker chỉ cầm tối đa N phiếu chưa xong -> chia việc theo tốc độ thật.
            // Đặt NGAY sau QueueDeclare, trước BasicConsume.
            await channel.BasicQosAsync(
                prefetchSize: 0,
                prefetchCount: _prefetchCount,
                global: false,
                cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);

            // notify: RabbitMQ gọi hàm này mỗi khi có thông điệp được giao.
            consumer.ReceivedAsync += async (_, ea) =>
            {
                await HandleMessageAsync(channel, ea, stoppingToken);
            };

            // autoAck:false — tắt tự xác nhận, chìa khóa của độ tin cậy.
            await channel.BasicConsumeAsync(
                queue: QueueNames.TaskQueue,
                autoAck: false,
                consumer: consumer,
                cancellationToken: stoppingToken);

            Log($"[{_name}] Dang cho viec tren '{QueueNames.TaskQueue}' (prefetch={_prefetchCount}, delay={_delaySeconds}s)...");
            Log($"[{_name}] Nhan Ctrl+C de dung worker.");

            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Dừng bình thường theo tín hiệu Ctrl+C.
        }
        finally
        {
            Log($"[{_name}] Dung worker: {Volatile.Read(ref _done)} viec xong, {Volatile.Read(ref _nacks)} lan nack");
        }
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        var receivedTag = ea.DeliveryTag;
        var redelivered = ea.Redelivered;
        var raw = Encoding.UTF8.GetString(ea.Body.Span);

        // JSON hỏng hoặc null -> từ chối, KHÔNG đoán (nack, requeue=false).
        TaskMessage? task;
        try
        {
            task = JsonSerializer.Deserialize<TaskMessage>(raw);
        }
        catch (JsonException)
        {
            task = null;
        }

        if (task is null)
        {
            Interlocked.Increment(ref _nacks);
            Log($"[{_name}] Thong diep hong, tu choi (nack, requeue=false): {raw}");
            await SafeNackAsync(channel, receivedTag, requeue: false);
            return;
        }

        var suffix = redelivered ? " (GIAO LAI)" : string.Empty;
        // Luyện tập PI 6.2: mức ưu tiên 3 làm 1 giây thay vì 2.
        var delaySeconds = task.Priority >= 3 ? 1 : _delaySeconds;

        Log($"[{_name}] Nhan {task.TaskId}: {task.TaskName} (uu tien {task.Priority}){suffix} -> dang xu ly {delaySeconds}s...");

        // Giả lập lỗi tạm thời: lần giao ĐẦU của việc tên "tam-thoi*" bị nack requeue=true.
        // Lần giao lại (Redelivered = true) sẽ xử lý bình thường để minh họa "GIAO LAI".
        if (task.TaskName.StartsWith("tam-thoi", StringComparison.OrdinalIgnoreCase) && !redelivered)
        {
            Interlocked.Increment(ref _nacks);
            Log($"[{_name}] {task.TaskId} loi tam thoi -> nack, requeue=true (tra lai hang doi)");
            await SafeNackAsync(channel, receivedTag, requeue: true);
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Đang xử lý thì worker bị dừng: KHÔNG ack -> đóng kênh, broker giao lại cho worker khác.
            Log($"[{_name}] Dung giua chung {task.TaskId} (chua ack) -> thong diep quay lai hang doi");
            return;
        }

        var done = Interlocked.Increment(ref _done);
        Log($"[{_name}] Xong {task.TaskId} -> ack. Tong da xu ly: {done}");

        try
        {
            await channel.BasicAckAsync(receivedTag, multiple: false, cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            Log($"[{_name}] Khong ack duoc {task.TaskId}: {ex.Message}");
        }
    }

    private async Task SafeNackAsync(IChannel channel, ulong deliveryTag, bool requeue)
    {
        try
        {
            await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: requeue, cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            Log($"[{_name}] Khong nack duoc tag {deliveryTag}: {ex.Message}");
        }
    }

    private static void Log(string line)
    {
        lock (ConsoleLock)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {line}");
        }
    }
}

using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Notification.Worker — BT4: dịch vụ thông báo.
//   dotnet run --project src/Notification.Worker                 -> chế độ "cùng hàng đợi" (tái hiện BT4)
//   dotnet run --project src/Notification.Worker -- fanout       -> chế độ đề xuất: hàng đợi riêng gắn fanout exchange
//
// Chế độ same-queue: nghe CÙNG 'edusubmit.grading.jobs' với Grading.Worker => hai bên CHIA NHAU thông điệp.
//   Thông điệp Notification lấy mất không được chấm -> bài kẹt Processing mãi (kết quả BT4).
// Chế độ fanout: Grading.Worker phát SubmissionGraded vào exchange fanout; Notification có hàng đợi riêng
//   => vừa chấm đủ bài, vừa nhận đủ sự kiện (đề xuất sửa BT4, tiền đề Bài 7).

var mode = (args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("NOTIFICATION_MODE") ?? "same-queue")
    .TrimStart('-')
    .ToLowerInvariant();
var isFanout = mode is "fanout" or "events" or "event";

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "Notification";

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync($"{workerName}-{(isFanout ? "fanout" : "same-queue")}");
await using var channel = await connection.CreateChannelAsync();

var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stopping.Cancel();
};

var received = 0;
var consumer = new AsyncEventingBasicConsumer(channel);

if (!isFanout)
{
    // ---- Chế độ BT4: nghe chung hàng đợi chấm bài (competing consumer) ----
    await channel.QueueDeclareAsync(
        queue: MessagingNames.GradingQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null);

    consumer.ReceivedAsync += async (_, ea) =>
    {
        var body = Encoding.UTF8.GetString(ea.Body.Span);
        GradingJobMessage? job = null;
        try
        {
            job = JsonSerializer.Deserialize<GradingJobMessage>(body);
        }
        catch (JsonException)
        {
            // thông điệp hỏng -> bỏ
        }

        if (job is null)
        {
            Console.WriteLine($"[{Now()}] [Notification] Thong diep hong -> nack, requeue=false: {body}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        var n = Interlocked.Increment(ref received);
        Console.WriteLine($"[{Now()}] [Notification] Ghi nhat ky: submission {job.SubmissionId} cua {job.StudentId} (uu tien {job.Priority}) (tong {n})");
        // Chỉ ghi nhật ký rồi ack — KHÔNG chấm bài. Bài này sẽ không bao giờ được chấm!
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    };

    await channel.BasicConsumeAsync(
        queue: MessagingNames.GradingQueue,
        autoAck: false,
        consumer: consumer);

    Console.WriteLine($"[Notification] CHE DO BT4 (cung hang doi '{MessagingNames.GradingQueue}').");
    Console.WriteLine("[Notification] Dang chia viec voi Grading.Worker - bai nao minh lay se khong duoc cham.");
    Console.WriteLine("[Notification] Nhan Ctrl+C de dung.");
}
else
{
    // ---- Chế độ đề xuất (Bài 7): fanout exchange + hàng đợi riêng ----
    await channel.ExchangeDeclareAsync(
        exchange: MessagingNames.EventsExchange,
        type: ExchangeType.Fanout,
        durable: true,
        autoDelete: false,
        arguments: null);

    await channel.QueueDeclareAsync(
        queue: MessagingNames.NotificationQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null);

    await channel.QueueBindAsync(
        queue: MessagingNames.NotificationQueue,
        exchange: MessagingNames.EventsExchange,
        routingKey: string.Empty);

    consumer.ReceivedAsync += async (_, ea) =>
    {
        var body = Encoding.UTF8.GetString(ea.Body.Span);
        SubmissionGradedEvent? evt = null;
        try
        {
            evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(body);
        }
        catch (JsonException)
        {
            // bỏ qua sự kiện hỏng
        }

        if (evt is null)
        {
            Console.WriteLine($"[{Now()}] [Notification] Su kien hong -> nack, requeue=false: {body}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        var n = Interlocked.Increment(ref received);
        Console.WriteLine($"[{Now()}] [Notification] Su kien SubmissionGraded: submission {evt.SubmissionId} score={evt.Score} boi {evt.GradedBy} (SV {evt.StudentId}) (tong {n})");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    };

    await channel.BasicConsumeAsync(
        queue: MessagingNames.NotificationQueue,
        autoAck: false,
        consumer: consumer);

    Console.WriteLine($"[Notification] CHE DO FANOUT: hang doi rieng '{MessagingNames.NotificationQueue}' gan exchange '{MessagingNames.EventsExchange}'.");
    Console.WriteLine("[Notification] Moi su kien SubmissionGraded deu duoc nhan, Grading.Worker van cham du bai.");
    Console.WriteLine("[Notification] Nhan Ctrl+C de dung.");
}

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, stopping.Token);
}
catch (OperationCanceledException)
{
}

Console.WriteLine($"[Notification] Dung worker: da nhan {Volatile.Read(ref received)} thong diep/su kien.");

static string Now() => DateTime.Now.ToString("HH:mm:ss");

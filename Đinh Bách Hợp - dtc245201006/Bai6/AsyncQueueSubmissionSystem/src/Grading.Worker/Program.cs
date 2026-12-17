using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Tham so dong lenh tuy chon (chay sau dau --):
//   args[0]: ten worker (mac dinh "W1")
//   args[1]: thoi gian cham gia lap theo giay (mac dinh 3)
var workerName = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? args[0].Trim() : "W1";
var delaySeconds = args.Length > 1 && int.TryParse(args[1], out var parsed) && parsed >= 0 ? parsed : 3;
var rabbitHost = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitHost,
    AutomaticRecoveryEnabled = true
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Khai bao trung khop tham so voi Submission.Api (durable: true) de tranh 406 PRECONDITION_FAILED
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Moi worker chi giu toi da 1 bai chua ack -> chia deu viec khi chay nhieu worker
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var processedCount = 0;
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
    GradingJobMessage? job;

    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    }
    catch (JsonException)
    {
        job = null;
    }

    if (job is null || job.SubmissionId <= 0 || string.IsNullOrWhiteSpace(job.AnswerText))
    {
        Console.WriteLine($"[{workerName}] Thong diep hong -> nack (requeue=false): {json}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (job.AnswerText.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) && !ea.Redelivered)
    {
        Console.WriteLine($"[{workerName}] Bai #{job.SubmissionId} loi tam thoi -> nack (requeue=true)");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        return;
    }

    var redeliveredTag = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
    Console.WriteLine(
        $"[{workerName}] Nhan bai #{job.SubmissionId} (SV: {job.StudentId}, BT: {job.AssignmentId}){redeliveredTag} -> dang cham {delaySeconds}s...");

    try
    {
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token);
    }
    catch (OperationCanceledException)
    {
        // Bi ngat Ctrl+C khi dang cham: khong ack de broker tra bai ve Ready khi dong kenh
        Console.WriteLine($"[{workerName}] Dung dot ngot khi dang cham bai #{job.SubmissionId}, khong ack.");
        return;
    }

    var score = Math.Clamp(5.0 + (job.AnswerText.Length % 6), 5.0, 10.0);
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    var total = Interlocked.Increment(ref processedCount);

    Console.WriteLine($"[{workerName}] Xong bai #{job.SubmissionId} -> diem {score:0.0} -> ack. Tong da cham: {total}");
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[{workerName}] Dang lang nghe '{MessagingNames.GradingQueue}' tai {rabbitHost} (delay={delaySeconds}s). Nhan Ctrl+C de dung...");

try
{
    await Task.Delay(Timeout.Infinite, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{workerName}] Da dung worker. Tong so bai da cham: {processedCount}");
}
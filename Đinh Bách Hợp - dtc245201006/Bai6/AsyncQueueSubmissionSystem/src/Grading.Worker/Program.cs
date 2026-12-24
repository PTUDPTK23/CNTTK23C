using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Ho tro ca doi so dong lenh (args) lan bien moi truong (WORKER_NAME, GRADING_DELAY_SECONDS)
var workerName = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
    ? args[0].Trim()
    : Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";

var delaySeconds = args.Length > 1 && int.TryParse(args[1], out var argDelay) && argDelay >= 0
    ? argDelay
    : int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var envDelay) && envDelay >= 0
        ? envDelay
        : 2;

var phaThu = Environment.GetEnvironmentVariable("PHA_THU") == "1";

var rabbitHost = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
    ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitHost,
    AutomaticRecoveryEnabled = true
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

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
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    GradingJobMessage? job;

    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    }
    catch (JsonException)
    {
        job = null;
    }

    if (job is null || job.SubmissionId <= 0 || (!phaThu && string.IsNullOrWhiteSpace(job.AnswerText)))
    {
        Console.WriteLine($"[{workerName}] Thong diep hong -> nack (requeue=false): {json}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (job.AnswerText?.Contains("tam-thoi", StringComparison.OrdinalIgnoreCase) == true && !ea.Redelivered)
    {
        Console.WriteLine($"[{workerName}] Bai #{job.SubmissionId} (priority={job.Priority}) loi tam thoi -> nack (requeue=true)");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        return;
    }

    var redeliveredTag = ea.Redelivered ? " GIAO LAI" : string.Empty;
    Console.WriteLine(
        $"[{workerName}] Nhan #{job.SubmissionId} (SV={job.StudentId}, BT={job.AssignmentId}, priority={job.Priority}){redeliveredTag}, cham {delaySeconds}s...");

    try
    {
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token);
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"[{workerName}] Dung dot ngot khi dang cham bai #{job.SubmissionId}, khong ack.");
        return;
    }

    int score;
    try
    {
        score = Grade(job.AnswerText!);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[{workerName}] LOI khi cham #{job.SubmissionId}: {ex.GetType().Name}: {ex.Message} -> KHONG ack (thong diep ket o Unacked)");
        return;
    }

    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    var total = Interlocked.Increment(ref processedCount);

    Console.WriteLine(
        $"[{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority} (tong {total})");
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[{workerName}] Grading.Worker dang lang nghe '{MessagingNames.GradingQueue}' tai {rabbitHost} (delay={delaySeconds}s). Nhan Ctrl+C de dung...");
if (phaThu)
{
    Console.WriteLine($"[{workerName}] [CHE DO PHA THU] PHA_THU=1: bo kiem tra answerText (tai hien loi ban goc)");
}

try
{
    await Task.Delay(Timeout.Infinite, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{workerName}] Da dung worker. Tong so bai da cham: {processedCount}");
}

static int Grade(string answerText) => answerText.Length switch
{
    >= 80 => 10,
    >= 40 => 8,
    >= 12 => 6,
    _ => 3
};
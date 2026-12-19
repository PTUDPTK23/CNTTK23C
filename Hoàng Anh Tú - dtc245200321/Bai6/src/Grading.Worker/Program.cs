using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitHost = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? $"W{Environment.ProcessId}";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var configuredDelay)
    ? Math.Clamp(configuredDelay, 1, 120) : 2;

var factory = new ConnectionFactory { HostName = rabbitHost };
await using var connection = await factory.CreateConnectionAsync(workerName);
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true, exclusive: false,
    autoDelete: false, arguments: null);

var done = 0;
var nacks = 0;
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var body = Encoding.UTF8.GetString(ea.Body.Span);
    GradingJobMessage? job;
    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(body);
    }
    catch (JsonException)
    {
        Interlocked.Increment(ref nacks);
        Console.WriteLine($"[{workerName}] JSON hong -> nack requeue=false");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (job is null || string.IsNullOrWhiteSpace(job.StudentId) || string.IsNullOrWhiteSpace(job.AnswerText))
    {
        Interlocked.Increment(ref nacks);
        Console.WriteLine($"[{workerName}] Job khong hop le -> nack requeue=false");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var redelivered = ea.Redelivered ? " GIAO LAI" : string.Empty;
    Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] [{workerName}] Nhan #{job.SubmissionId} (priority={job.Priority}){redelivered}, cham {delaySeconds}s...");
    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
    var score = Grade(job.AnswerText);
    var completed = Interlocked.Increment(ref done);
    Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] [{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority} (tong {completed})");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{workerName} dang lang nghe hang doi {MessagingNames.GradingQueue}. Delay={delaySeconds}s; nhan Ctrl+C de dung.");

var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    stopped.TrySetResult();
};
await stopped.Task;
Console.WriteLine($"[{workerName}] Dung worker: {done} viec xong, {nacks} lan nack");

static int Grade(string answer) => answer.Length >= 80 ? 10 : answer.Length >= 40 ? 8 : answer.Length >= 12 ? 6 : 3;

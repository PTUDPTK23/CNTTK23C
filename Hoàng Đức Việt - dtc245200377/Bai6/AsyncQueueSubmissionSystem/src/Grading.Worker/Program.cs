using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME")
    ?? (args.Length > 0 ? args[0] : "GradingWorker-1");
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var parsedDelay)
    ? parsedDelay
    : 2;

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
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

Console.WriteLine($"[{workerName}] San sang lang nghe '{MessagingNames.GradingQueue}' (Host={hostName}, Delay={delaySeconds}s)...");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

    GradingJobMessage? job;
    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(rawJson);
        if (job is null || job.SubmissionId <= 0)
        {
            throw new JsonException("GradingJobMessage khong hop le.");
        }
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[{workerName}] JSON hong (DeliveryTag={ea.DeliveryTag}): {ex.Message} -> BasicNackAsync(requeue: false)");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var redeliveredFlag = ea.Redelivered ? " [GIAO LAI]" : string.Empty;
    Console.WriteLine($"[{workerName}] Bat dau cham submission {job.SubmissionId} (student={job.StudentId}, priority={job.Priority}){redeliveredFlag}...");

    if (delaySeconds > 0)
    {
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
    }

    var len = job.AnswerText?.Length ?? 0;
    var score = len >= 80 ? 10 : len >= 40 ? 8 : len >= 12 ? 6 : 3;

    Console.WriteLine($"[{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority}{redeliveredFlag}");

    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

using var stopCts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stopCts.Cancel();
};

try
{
    await Task.Delay(Timeout.Infinite, stopCts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{workerName}] Dang dung...");
}

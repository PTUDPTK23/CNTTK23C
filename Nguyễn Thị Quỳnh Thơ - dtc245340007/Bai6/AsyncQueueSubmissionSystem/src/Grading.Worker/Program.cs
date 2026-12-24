using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var parsedDelay) && parsedDelay > 0
    ? parsedDelay
    : 5;

var factory = new ConnectionFactory { HostName = rabbitMqHostName };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(
    prefetchSize: 0,
    prefetchCount: 1,
    global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    GradingJobMessage? job = null;
    try
    {
        var raw = Encoding.UTF8.GetString(ea.Body.Span);
        job = JsonSerializer.Deserialize<GradingJobMessage>(raw);
    }
    catch (JsonException)
    {
        job = null;
    }

    if (job is null)
    {
        Console.WriteLine($"[{workerName}] [LOI] Thong diep JSON khong hop le -> nack (requeue=false).");
        await channel.BasicNackAsync(
            deliveryTag: ea.DeliveryTag,
            multiple: false,
            requeue: false);
        return;
    }

    if (string.IsNullOrWhiteSpace(job.AnswerText))
    {
        Console.WriteLine(
            $"[{workerName}] [LOI] Submission {job.SubmissionId} thieu answerText -> khong ack (Unacked = 1).");
        return;
    }

    var redeliveredTag = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
    Console.WriteLine(
        $"[{workerName}] Dang cham submission {job.SubmissionId}{redeliveredTag} (student={job.StudentId}, priority={job.Priority})...");

    var score = Grade(job.AnswerText);
    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));

    Console.WriteLine(
        $"[{workerName}] Da cham submission {job.SubmissionId}{redeliveredTag}: score={score}, student={job.StudentId}, priority={job.Priority}");

    await channel.BasicAckAsync(
        deliveryTag: ea.DeliveryTag,
        multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[{workerName}] Grading.Worker dang lang nghe hang doi {MessagingNames.GradingQueue}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

await Task.Delay(Timeout.InfiniteTimeSpan);

static int Grade(string? answerText)
{
    var length = answerText?.Length ?? 0;
    if (length >= 80) return 10;
    if (length >= 40) return 8;
    if (length >= 12) return 6;
    return 3;
}
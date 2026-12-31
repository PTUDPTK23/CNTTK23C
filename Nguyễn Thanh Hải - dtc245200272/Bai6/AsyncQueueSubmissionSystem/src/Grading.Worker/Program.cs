using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName =
    Environment.GetEnvironmentVariable("RabbitMq_HostName") ??
    Environment.GetEnvironmentVariable("RabbitMQ:HostName") ??
    Environment.GetEnvironmentVariable("RabbitMQ__HostName") ??
    "localhost";
var workerName =
    Environment.GetEnvironmentVariable("WORKER_NAME") ??
    Environment.GetEnvironmentVariable("Worker:Name") ??
    Environment.GetEnvironmentVariable("Worker__Name") ??
    "grading-worker";
var delaySeconds = ReadDelaySeconds();

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    GradingJobMessage? message;
    try
    {
        var json = Encoding.UTF8.GetString(delivery.Body.Span);
        message = JsonSerializer.Deserialize<GradingJobMessage>(json);
        if (message is null || string.IsNullOrWhiteSpace(message.StudentId) ||
            string.IsNullOrWhiteSpace(message.AnswerText))
        {
            throw new JsonException("Grading job is missing required fields.");
        }
    }
    catch (JsonException exception)
    {
        Console.Error.WriteLine($"Invalid grading message: {exception.Message}");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    try
    {
        var score = message.AnswerText.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };

        await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
        Console.WriteLine(
            $"Da cham submission {message.SubmissionId}: diem {score}/10, worker {workerName}.");
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine(
            $"Worker {workerName} failed submission {message.SubmissionId}: {exception.Message}");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
    }
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);
Console.WriteLine($"Worker {workerName} listening on {MessagingNames.GradingQueue}.");
await Task.Delay(Timeout.InfiniteTimeSpan);

static int ReadDelaySeconds()
{
    var configuredDelay =
        Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS") ??
        Environment.GetEnvironmentVariable("Worker:DelaySeconds") ??
        Environment.GetEnvironmentVariable("Worker__DelaySeconds");

    return int.TryParse(configuredDelay, out var delay) ? Math.Max(0, delay) : 2;
}

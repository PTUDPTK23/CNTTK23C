using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("Grading.Worker");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var tag = ea.DeliveryTag;

    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        var job = JsonSerializer.Deserialize<GradingJobMessage>(json);

        if (job is null)
        {
            await channel.BasicNackAsync(tag, multiple: false, requeue: false);
            return;
        }

        var score = Grade(job.AnswerText);
        await Task.Delay(TimeSpan.FromSeconds(2));

        Console.WriteLine($"Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}");
        await channel.BasicAckAsync(tag, multiple: false);
    }
    catch (JsonException)
    {
        await channel.BasicNackAsync(tag, multiple: false, requeue: false);
    }
    catch
    {
        await channel.BasicNackAsync(tag, multiple: false, requeue: true);
    }
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Grading.Worker dang lang nghe hang doi {MessagingNames.GradingQueue}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");
await Task.Delay(Timeout.Infinite);

static int Grade(string? answerText)
{
    var length = answerText?.Length ?? 0;
    if (length >= 80) return 10;
    if (length >= 40) return 8;
    if (length >= 12) return 6;
    return 3;
}
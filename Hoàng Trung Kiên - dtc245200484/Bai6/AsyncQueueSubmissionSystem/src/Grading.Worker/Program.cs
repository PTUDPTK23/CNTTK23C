using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName =
    Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName
};

await using var connection =
    await factory.CreateConnectionAsync();

await using var channel =
    await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

static int Grade(string answerText)
{
    if (answerText.Length >= 80) return 10;
    if (answerText.Length >= 40) return 8;
    if (answerText.Length >= 12) return 6;
    return 3;
}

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

    if (job is null)
    {
        await channel.BasicNackAsync(
            ea.DeliveryTag,
            multiple: false,
            requeue: false);

        return;
    }

    var score = Grade(job.AnswerText);

    Console.WriteLine(
        $"Nhan submission {job.SubmissionId}, student={job.StudentId}...");

    await Task.Delay(TimeSpan.FromSeconds(2));

    Console.WriteLine(
        $"Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}");

    await channel.BasicAckAsync(
        ea.DeliveryTag,
        multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine(
    $"Grading.Worker dang lang nghe hang doi {MessagingNames.GradingQueue}.");

Console.WriteLine("Nhan Ctrl+C de dung worker.");

await Task.Delay(Timeout.InfiniteTimeSpan);
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = rabbitMqHostName };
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
    GradingJobMessage? job = null;
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    }
    catch (JsonException) { }

    if (job is null)
    {
        Console.WriteLine("Thong diep hong -> nack, requeue: false");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var score = Grade(job.AnswerText);
    await Task.Delay(TimeSpan.FromSeconds(2)); // giả lập chấm 2 giây

    Console.WriteLine($"Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false); // chấm XONG mới ack
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Grading.Worker dang lang nghe hang doi {MessagingNames.GradingQueue}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

var tcs = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    tcs.TrySetResult();
};
await tcs.Task;

static int Grade(string? answerText)
{
    var len = answerText?.Trim().Length ?? 0;
    if (len >= 80) return 10;
    if (len >= 40) return 8;
    if (len >= 12) return 6;
    return 3;
}
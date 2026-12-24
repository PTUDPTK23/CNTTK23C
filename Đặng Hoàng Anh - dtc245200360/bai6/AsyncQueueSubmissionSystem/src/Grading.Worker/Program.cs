using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var name = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var d) ? d : 2;

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync($"Grading.Worker {name}");
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true,
    exclusive: false, autoDelete: false, arguments: null);
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    GradingJobMessage? job = null;
    try { job = JsonSerializer.Deserialize<GradingJobMessage>(Encoding.UTF8.GetString(ea.Body.Span)); }
    catch (JsonException) { }

    if (job is null || string.IsNullOrWhiteSpace(job.AnswerText))
    {
        Console.WriteLine($"[{name}] Thong diep hong -> nack, requeue=false");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var again = ea.Redelivered ? " GIAO LAI" : "";
    Console.WriteLine($"[{name}] Nhan #{job.SubmissionId} (priority={job.Priority}){again}, cham {delaySeconds}s...");
    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));

    var score = Grade(job.AnswerText);
    Console.WriteLine($"[{name}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority}");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"[{name}] Grading.Worker dang lang nghe hang doi {MessagingNames.GradingQueue}. Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

static int Grade(string answer) => answer.Length switch
{
    >= 80 => 10,
    >= 40 => 8,
    >= 12 => 6,
    _ => 3
};

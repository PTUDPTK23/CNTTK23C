using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "192.168.119.128";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var d) ? d : 2;

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: EduSubmitQueues.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

Console.WriteLine($"[{workerName}] Grading.Worker dang lang nghe '{EduSubmitQueues.GradingQueue}' tai {rabbitMqHostName}...");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    var job = JsonSerializer.Deserialize<GradingJobMessage>(json);

    if (job is null)
    {
        Console.WriteLine($"[{workerName}] Thong diep rong/hong -> nack (requeue=false)");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var redelivered = ea.Redelivered ? " GIAO LAI" : "";
    Console.WriteLine($"[{workerName}] Nhan #{job.SubmissionId}{redelivered}, cham {delaySeconds}s...");

    // PT1: co y khong dung ?. va khong nuot loi truoc ack
    // Neu thieu answerText (null) se nem NullReferenceException -> message ket Unacked = 1
    var score = Grade(job.AnswerText);
    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));

    Console.WriteLine($"[{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, assignment={job.AssignmentId}");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: EduSubmitQueues.GradingQueue,
    autoAck: false,
    consumer: consumer);

await Task.Delay(Timeout.InfiniteTimeSpan);

static int Grade(string answerText)
{
    var len = answerText.Trim().Length;
    if (len >= 80) return 10;
    if (len >= 40) return 8;
    if (len >= 12) return 6;
    return 3;
}

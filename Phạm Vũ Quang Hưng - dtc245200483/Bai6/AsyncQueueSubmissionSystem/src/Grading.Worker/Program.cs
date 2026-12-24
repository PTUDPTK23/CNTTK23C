using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var d) ? d : 2;
var processedCount = 0;

var factory = new ConnectionFactory { HostName = rabbitMqHostName };
await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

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
        Console.WriteLine($"[{workerName}] Thong diep JSON hong, tu choi (requeue=false): {json}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (job is null)
    {
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var redeliveredTag = ea.Redelivered ? " (GIAO LAI)" : string.Empty;
    Console.WriteLine($"[{workerName}] Nhan #{job.SubmissionId} (priority={job.Priority}){redeliveredTag}, cham {delaySeconds}s...");
    try
    {
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token);
    }
    catch (OperationCanceledException) when (cts.IsCancellationRequested)
    {
        return;
    }

    var score = Grade(job.AnswerText);
    var total = Interlocked.Increment(ref processedCount);
    Console.WriteLine($"[{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority}{redeliveredTag} (tong {total})");

    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Grading.Worker [{workerName}] dang lang nghe hang doi '{MessagingNames.GradingQueue}' tai {rabbitMqHostName}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    // Thoat gon khi Ctrl+C
}

static int Grade(string? answerText)
{
    var length = (answerText ?? string.Empty).Trim().Length;
    return length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
}

using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var d) ? d : 2;
var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL");

using var httpClient = string.IsNullOrWhiteSpace(apiBaseUrl)
    ? null
    : new HttpClient { BaseAddress = new Uri(apiBaseUrl) };

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Prefetch = 1 de nhieu worker chia viec cong bang (BT2)
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var totalGraded = 0;
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    var rawJson = Encoding.UTF8.GetString(ea.Body.Span);
    GradingJobMessage? job;

    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(rawJson);
    }
    catch (JsonException)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Thong diep JSON hong -> nack (requeue=false).");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (job is null || string.IsNullOrWhiteSpace(job.AnswerText))
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Thong diep thieu du lieu -> nack (requeue=false).");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var redeliveredNote = ea.Redelivered ? " GIAO LAI," : string.Empty;
    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Nhan #{job.SubmissionId} (priority={job.Priority}){redeliveredNote} cham {delaySeconds}s...");

    // Gia lap thoi gian cham bai
    await Task.Delay(TimeSpan.FromSeconds(delaySeconds));

    var score = Grade(job.AnswerText);

    // Neu cau hinh API_BASE_URL, bao ket qua nguoc ve Submission.Api
    if (httpClient is not null)
    {
        try
        {
            var resp = await httpClient.PutAsJsonAsync(
                $"/api/submissions/{job.SubmissionId}/result",
                new GradingResultRequest(score, workerName));
            resp.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Loi bao ket qua API cho #{job.SubmissionId}: {ex.Message} -> nack (requeue=true)");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
            return;
        }
    }

    var count = Interlocked.Increment(ref totalGraded);
    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority} (tong {count})");

    // Chi ACK sau khi da cham xong
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Grading.Worker [{workerName}] dang lang nghe hang doi {MessagingNames.GradingQueue}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{workerName}] Da dung. Tong so bai da cham: {totalGraded}.");
}

static int Grade(string answerText)
{
    var length = answerText.Trim().Length;
    return length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
}

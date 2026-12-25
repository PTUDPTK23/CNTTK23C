using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitHost = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitHost,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EduSubmitTopology.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

await channel.QueueDeclareAsync(
    queue: EduSubmitTopology.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.QueueBindAsync(
    queue: EduSubmitTopology.GradingQueue,
    exchange: EduSubmitTopology.Exchange,
    routingKey: EduSubmitTopology.SubmissionSubmitted,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang lang nghe queue={EduSubmitTopology.GradingQueue} (key={EduSubmitTopology.SubmissionSubmitted})");

var processedIds = new ConcurrentDictionary<string, byte>();
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var evt = JsonSerializer.Deserialize<SubmissionSubmittedEvent>(json);

    if (evt is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (!processedIds.TryAdd(evt.EventId, 0))
    {
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Bo qua trung lap: {evt.EventId}");
        await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
        return;
    }

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Dang cham bai {evt.SubmissionId} ({evt.FileName}) cua {evt.StudentId}...");
    await Task.Delay(TimeSpan.FromSeconds(2));

    var score = Math.Round(Random.Shared.NextDouble() * 4.0 + 6.0, 1);
    var feedback = score >= 8.0 ? "Lam tot!" : "Dat yeu cau, can cai thien them.";

    var gradedEvent = new SubmissionGradedEvent(
        EventId: $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}",
        SubmissionId: evt.SubmissionId,
        StudentId: evt.StudentId,
        AssignmentId: evt.AssignmentId,
        Score: score,
        Feedback: feedback,
        GradedAt: DateTimeOffset.UtcNow);

    var outBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
    var outProps = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = gradedEvent.EventId,
        Type = EduSubmitTopology.SubmissionGraded,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: EduSubmitTopology.Exchange,
        routingKey: EduSubmitTopology.SubmissionGraded,
        mandatory: false,
        basicProperties: outProps,
        body: outBody);

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Cham xong {evt.SubmissionId}: {score} diem -> da phat {gradedEvent.EventId} ({EduSubmitTopology.SubmissionGraded})");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: EduSubmitTopology.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);
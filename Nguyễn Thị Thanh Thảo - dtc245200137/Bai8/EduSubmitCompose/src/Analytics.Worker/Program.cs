// ===== Bài 8 – BT4: Analytics.Worker – dịch vụ thống kê độc lập subscribe sự kiện submission.graded =====
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string AnalyticsQueue = "edusubmit.analytics.submission-graded";
var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};

IConnection? connection = null;
var maxAttempts = 5;
for (var attempt = 1; attempt <= maxAttempts; attempt++)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
        break;
    }
    catch (Exception ex) when (attempt < maxAttempts)
    {
        var delayMs = (int)(Math.Pow(2, attempt - 1) * 1000) + Random.Shared.Next(0, 500);
        Console.WriteLine($"{StudentInfo.Tag} [Analytics] Ket noi RabbitMQ that bai lan {attempt}/{maxAttempts}: {ex.GetType().Name}. Thu lai sau {delayMs} ms...");
        await Task.Delay(delayMs);
    }
}

await using var activeConnection = connection ?? await factory.CreateConnectionAsync();
await using var channel = await activeConnection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

await channel.QueueDeclareAsync(
    queue: AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.QueueBindAsync(
    queue: AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey);

var scores = new ConcurrentBag<int>();
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
    if (gradedEvent is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    scores.Add(gradedEvent.Score);
    var count = scores.Count;
    var avg = scores.Average();
    Console.WriteLine($"{StudentInfo.Tag} [Analytics] Nhan submission {gradedEvent.SubmissionId} score={gradedEvent.Score} | Tong bai={count}, Diem TB={avg:F2}");
    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionEventsExchange} -> {AnalyticsQueue}");
await Task.Delay(Timeout.InfiniteTimeSpan);

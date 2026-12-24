// ===== Bài 7 – Phần 5 (BT1): Analytics.Worker = DỊCH VỤ THỨ 3 độc lập =====
// Lắng nghe cả submission.received và submission.graded bằng pattern "submission.*"
// mà KHÔNG phải sửa Grading.Worker hay Notification.Api.
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: "submission.*",
    arguments: null);

var totalReceived = 0;
var totalGraded = 0;
var totalScore = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var key = eventArgs.RoutingKey;

    if (key == MessagingNames.SubmissionReceivedRoutingKey)
    {
        var evt = JsonSerializer.Deserialize<SubmissionReceivedEvent>(json);
        if (evt is not null)
        {
            var r = Interlocked.Increment(ref totalReceived);
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] [{key}] submission={evt.SubmissionId}, student={evt.StudentId} | Thong ke: da nhan={r}, da cham={totalGraded}");
        }
    }
    else if (key == MessagingNames.SubmissionGradedRoutingKey)
    {
        var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
        if (evt is not null)
        {
            var g = Interlocked.Increment(ref totalGraded);
            var sum = Interlocked.Add(ref totalScore, evt.Score);
            var avg = sum * 1.0 / g;
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] [{key}] submission={evt.SubmissionId}, score={evt.Score} | Thong ke: da nhan={totalReceived}, da cham={g}, diem TB={avg:F2}");
        }
    }

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe pattern 'submission.*' tren {MessagingNames.SubmissionEventsExchange}.");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

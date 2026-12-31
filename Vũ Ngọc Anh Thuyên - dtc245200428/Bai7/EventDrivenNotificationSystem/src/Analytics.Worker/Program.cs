// ===== BT1 (cong diem): Analytics.Worker - dich vu thu ba nghe submission.received + submission.graded =====
// Khong sua Grading.Worker va Notification.Api.
// Chay: dotnet run --project src/Analytics.Worker
using System.Text;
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

// Khai bao exchange su kien chung
await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

// Hang doi BEN RIENG cua Analytics.Worker
await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Bind hai routing key: submission.received va submission.graded
foreach (var key in new[] { MessagingNames.SubmissionReceivedRoutingKey, MessagingNames.SubmissionGradedRoutingKey })
{
    await channel.QueueBindAsync(
        queue: MessagingNames.AnalyticsQueue,
        exchange: MessagingNames.SubmissionEventsExchange,
        routingKey: key);
}

var receivedCount = 0;
var gradedCount = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);

    if (eventArgs.RoutingKey == MessagingNames.SubmissionReceivedRoutingKey)
    {
        Interlocked.Increment(ref receivedCount);
    }
    else if (eventArgs.RoutingKey == MessagingNames.SubmissionGradedRoutingKey)
    {
        Interlocked.Increment(ref gradedCount);
    }

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {eventArgs.RoutingKey}  {json}");
    Console.WriteLine($"{StudentInfo.Tag}     Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionReceivedRoutingKey} + {MessagingNames.SubmissionGradedRoutingKey}");
await Task.Delay(Timeout.InfiniteTimeSpan);

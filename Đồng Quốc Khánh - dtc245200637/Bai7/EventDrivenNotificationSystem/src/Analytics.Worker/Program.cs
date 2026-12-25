// ===== Bai 7 - BT1: Analytics.Worker - subscriber thu ba =====
// Nghe ca submission.received (tu Submission.Api) va submission.graded (tu Grading.Worker)
// qua hang doi RIENG, khong sua Grading.Worker hay Notification.Api.
// Chay: dotnet run --project src/Analytics.Worker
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

// Bind hai lan: nhan su kien "da nop bai" va "da cham xong"
foreach (var key in new[]
{
    MessagingNames.SubmissionReceivedRoutingKey,
    MessagingNames.SubmissionGradedRoutingKey
})
{
    await channel.QueueBindAsync(
        queue: MessagingNames.AnalyticsQueue,
        exchange: MessagingNames.SubmissionEventsExchange,
        routingKey: key,
        arguments: null);
}

var receivedCount = 0;
var gradedCount = 0;
var gate = new object();

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);

    if (eventArgs.RoutingKey == MessagingNames.SubmissionReceivedRoutingKey)
    {
        var receivedEvent = JsonSerializer.Deserialize<SubmissionReceivedEvent>(json);
        if (receivedEvent is null)
        {
            await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        lock (gate)
        {
            receivedCount++;
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {eventArgs.RoutingKey}  {json}");
            Console.WriteLine($"{StudentInfo.Tag}     Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");
        }
    }
    else if (eventArgs.RoutingKey == MessagingNames.SubmissionGradedRoutingKey)
    {
        var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
        if (gradedEvent is null)
        {
            await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        lock (gate)
        {
            gradedCount++;
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {eventArgs.RoutingKey}  {json}");
            Console.WriteLine($"{StudentInfo.Tag}     Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");
        }
    }

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionReceivedRoutingKey} + {MessagingNames.SubmissionGradedRoutingKey}");
Console.WriteLine($"{StudentInfo.Tag} Queue: {MessagingNames.AnalyticsQueue}");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

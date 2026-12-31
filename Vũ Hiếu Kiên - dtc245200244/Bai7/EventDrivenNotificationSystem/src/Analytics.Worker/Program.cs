// ===== Bài 7 – BT1: Analytics.Worker = dịch vụ thứ ba đếm bài đã nhận và bài đã chấm =====
// KHÔNG sửa Grading.Worker / Notification.Api: Analytics.Worker tự có exchange, hàng đợi riêng,
// bind hai routing key submission.received + submission.graded rồi đếm theo eventArgs.RoutingKey.
// Chạy: dotnet run --project src/Analytics.Worker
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

// Cùng topic exchange với API và Grading.Worker
await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

// Hàng đợi bền RIÊNG của Analytics.Worker
await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Bind hai lần: submission.received và submission.graded
await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionReceivedRoutingKey,
    arguments: null);

await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey,
    arguments: null);

var receivedCount = 0;
var gradedCount = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var routingKey = eventArgs.RoutingKey;

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {routingKey,-20} {json}");

    if (routingKey == MessagingNames.SubmissionReceivedRoutingKey)
    {
        if (JsonSerializer.Deserialize<SubmissionReceivedEvent>(json) is not null)
            receivedCount++;
    }
    else if (routingKey == MessagingNames.SubmissionGradedRoutingKey)
    {
        if (JsonSerializer.Deserialize<SubmissionGradedEvent>(json) is not null)
            gradedCount++;
    }

    Console.WriteLine($"{StudentInfo.Tag}     Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe submission.received + submission.graded");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

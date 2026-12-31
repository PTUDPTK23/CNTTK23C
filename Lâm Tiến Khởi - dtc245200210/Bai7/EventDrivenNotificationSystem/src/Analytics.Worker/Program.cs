// ===== BT1 (cộng điểm): Analytics.Worker – dịch vụ thứ ba đếm số bài đã nhận và đã chấm =====
// Không sửa Grading.Worker và Notification.Api: dịch vụ này tự tạo queue bền riêng và bind
// hai routing key submission.received + submission.graded trên exchange edusubmit.submission.events.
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

// Cùng exchange sự kiện với Grading.Worker và Notification.Api
await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

// Hàng đợi RIÊNG, BỀN của Analytics.Worker
await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Bind hai lần: nhận cả sự kiện "đã nhận bài" và "đã chấm xong"
await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionReceivedRoutingKey);

await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey);

var receivedCount = 0;
var gradedCount = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var routingKey = eventArgs.RoutingKey;

    switch (routingKey)
    {
        case MessagingNames.SubmissionReceivedRoutingKey:
        {
            var receivedEvent = JsonSerializer.Deserialize<SubmissionReceivedEvent>(json);
            if (receivedEvent is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            var receivedTotal = Interlocked.Increment(ref receivedCount);
            var gradedTotal = Volatile.Read(ref gradedCount);
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] submission.received  {json}");
            Console.WriteLine(
                $"{StudentInfo.Tag}     Thong ke: da nhan {receivedTotal} bai, da cham {gradedTotal} bai");
            break;
        }
        case MessagingNames.SubmissionGradedRoutingKey:
        {
            var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            if (gradedEvent is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            var receivedTotal = Volatile.Read(ref receivedCount);
            var gradedTotal = Interlocked.Increment(ref gradedCount);
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] submission.graded    {json}");
            Console.WriteLine(
                $"{StudentInfo.Tag}     Thong ke: da nhan {receivedTotal} bai, da cham {gradedTotal} bai");
            break;
        }
        default:
            Console.WriteLine($"{StudentInfo.Tag} Bo qua routing key la: {routingKey}");
            break;
    }

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionReceivedRoutingKey} + {MessagingNames.SubmissionGradedRoutingKey}");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung Analytics.Worker.");
await Task.Delay(Timeout.InfiniteTimeSpan);

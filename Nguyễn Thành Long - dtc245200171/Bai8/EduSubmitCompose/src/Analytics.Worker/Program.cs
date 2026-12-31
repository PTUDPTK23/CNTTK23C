// ===== Bai 7 - BT1: Analytics.Worker - subscriber thu ba nghe submission.received + submission.graded =====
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

await using var connection = await ConnectWithRetryAsync(factory);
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

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {eventArgs.RoutingKey} {json}");
    Console.WriteLine($"{StudentInfo.Tag} Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionReceivedRoutingKey} + {MessagingNames.SubmissionGradedRoutingKey}");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory)
{
    int[] baseDelaysSec = [1, 2, 4, 8];
    for (var attempt = 0; ; attempt++)
    {
        try
        {
            return await factory.CreateConnectionAsync();
        }
        catch (Exception ex) when (attempt < baseDelaysSec.Length)
        {
            var jitterMs = Random.Shared.Next(0, 500);
            var delayMs = baseDelaysSec[attempt] * 1000 + jitterMs;
            Console.WriteLine($"{StudentInfo.Tag} Chua ket noi duoc RabbitMQ ({ex.GetType().Name}). Thu lai lan {attempt + 1} sau {delayMs} ms...");
            await Task.Delay(delayMs);
        }
    }
}

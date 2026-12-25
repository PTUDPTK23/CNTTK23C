using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

// Hang doi ben rieng cua Analytics.Worker
await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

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

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

int receivedCount = 0;
int gradedCount = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        var options = new JsonSerializerOptions { WriteIndented = true };

        if (ea.RoutingKey == MessagingNames.SubmissionReceivedRoutingKey)
        {
            var evt = JsonSerializer.Deserialize<SubmissionReceivedEvent>(json);
            receivedCount++;
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss.fff}] {ea.RoutingKey}");
            Console.WriteLine(JsonSerializer.Serialize(evt, options));
        }
        else if (ea.RoutingKey == MessagingNames.SubmissionGradedRoutingKey)
        {
            var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            gradedCount++;
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss.fff}] {ea.RoutingKey}");
            Console.WriteLine(JsonSerializer.Serialize(evt, options));
        }

        Console.WriteLine($"{StudentInfo.Tag} Thong ke: da nhan {receivedCount} bai, da cham {gradedCount} bai");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{StudentInfo.Tag} Loi Analytics: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
    }
};

await channel.BasicConsumeAsync(queue: MessagingNames.AnalyticsQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe submission.received + submission.graded...");
await Task.Delay(Timeout.InfiniteTimeSpan);

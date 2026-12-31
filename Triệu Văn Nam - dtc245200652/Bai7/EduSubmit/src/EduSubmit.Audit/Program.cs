using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var processedIds = new ConcurrentDictionary<string, byte>();
var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(MessagingNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
await channel.QueueDeclareAsync(MessagingNames.AuditQueue, durable: true, exclusive: false, autoDelete: false);
await channel.QueueBindAsync(MessagingNames.AuditQueue, MessagingNames.Exchange, "#");
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, args) =>
{
    var json = Encoding.UTF8.GetString(args.Body.ToArray());
    var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
    var eventId = args.BasicProperties?.MessageId ?? evt?.EventId ?? Guid.NewGuid().ToString("N");

    if (!processedIds.TryAdd(eventId, 1))
    {
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] [Audit] Bo qua trung lap: {eventId}");
        await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
        return;
    }

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] [Audit] Ghi log {eventId} key={args.RoutingKey} ({evt?.SubmissionId} -> {evt?.Verdict} {evt?.Score})");
    await channel.BasicAckAsync(args.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(MessagingNames.AuditQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Audit dang nghe queue {MessagingNames.AuditQueue}. Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.Infinite);

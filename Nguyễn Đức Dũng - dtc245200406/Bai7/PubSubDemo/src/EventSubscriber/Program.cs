using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var bindingPattern = args.Length > 0 ? args[0] : "order.*";
// Ten hang doi suy tu mau: order.* -> demo.subscriber.order.star
var queueName = $"demo.subscriber.{bindingPattern.Replace("*", "star").Replace("#", "hash")}";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"EventSubscriber-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Ba buoc khai bao truoc khi nhan: exchange -> hang doi rieng -> binding
await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: true,
    autoDelete: true,
    arguments: null);

await channel.QueueBindAsync(
    queue: queueName,
    exchange: EventNames.Exchange,
    routingKey: bindingPattern,   // MAU, khong phai khoa cu the
    arguments: null);

Console.WriteLine($"{StudentInfo.Tag} Subscriber dang lang nghe: {queueName}, pattern={bindingPattern}");

var processedIds = new ConcurrentDictionary<string, byte>();

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        var evt = JsonSerializer.Deserialize<DemoEvent>(json);
        if (evt is null)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        // Chong xu ly trung: chi xu ly moi EventId mot lan
        if (!processedIds.TryAdd(evt.EventId, 0))
        {
            Console.WriteLine($"{StudentInfo.Tag} Bo qua trung lap: {evt.EventId}");
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);   // van ack
            return;
        }

        Console.WriteLine($"{StudentInfo.Tag} Nhan: {evt.EventId} [{ea.RoutingKey}] v{evt.Version} -{evt.Message}");
        await Task.Delay(500);   // gia lap xu ly
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{StudentInfo.Tag} Loi xu ly: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
    }
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);
await Task.Delay(Timeout.InfiniteTimeSpan);

using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";
var bindingPattern = args.Length > 0 ? args[0] : "order.*";
var simulateDuplicate = args.Length > 1 && args[1].Equals("dup", StringComparison.OrdinalIgnoreCase);

var factory = new ConnectionFactory
{
    HostName = hostName,
    ClientProvidedName = $"EventSubscriber-{bindingPattern}-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

var queueName = $"demo.subscriber.{bindingPattern.Replace("*", "star").Replace("#", "hash")}";
await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: true,
    autoDelete: true,
    arguments: null);

await channel.QueueBindAsync(
    queue: queueName,
    exchange: EventNames.Exchange,
    routingKey: bindingPattern,
    arguments: null);

var processedIds = new ConcurrentDictionary<string, byte>();
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    var evt = JsonSerializer.Deserialize<DemoEvent>(json);
    var eventId = ea.BasicProperties.MessageId ?? evt?.EventId ?? "(no-id)";

    if (!processedIds.TryAdd(eventId, 0))
    {
        Console.WriteLine($"{StudentInfo.Tag} [BO QUA TRUNG] {eventId} key={ea.RoutingKey}");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
    }

    Console.WriteLine($"{StudentInfo.Tag} [Nhan {bindingPattern}] {eventId} key={ea.RoutingKey} msg={evt?.Message}");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);

    if (simulateDuplicate)
    {
        await channel.BasicPublishAsync(
            exchange: EventNames.Exchange,
            routingKey: ea.RoutingKey,
            mandatory: false,
            basicProperties: new BasicProperties
            {
                ContentType = "application/json",
                MessageId = eventId,
                Type = ea.RoutingKey,
                Persistent = true
            },
            body: ea.Body);
    }
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Dang nghe pattern={bindingPattern} (queue={queueName}). Nhan Enter de thoat...");
Console.ReadLine();

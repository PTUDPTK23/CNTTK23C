using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var bindingPattern = args.FirstOrDefault() ?? "order.*";
if (string.IsNullOrWhiteSpace(bindingPattern))
{
    throw new ArgumentException("A topic binding pattern is required.", nameof(args));
}

var queueSuffix = bindingPattern.Replace("*", "star").Replace("#", "hash");
var queueName = $"demo.subscriber.{queueSuffix}";
var processedIds = new ConcurrentDictionary<string, byte>();
var factory = new ConnectionFactory
{
    HostName = "localhost",
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"EventSubscriber {bindingPattern} - {StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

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
    routingKey: bindingPattern,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    var json = Encoding.UTF8.GetString(delivery.Body.Span);
    DemoEvent? evt;
    try
    {
        evt = JsonSerializer.Deserialize<DemoEvent>(json);
    }
    catch (JsonException exception)
    {
        Console.Error.WriteLine($"{StudentInfo.Tag} JSON khong hop le: {exception.Message}");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (evt is null)
    {
        Console.Error.WriteLine($"{StudentInfo.Tag} Bo qua su kien rong.");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (!processedIds.TryAdd(evt.EventId, 0))
    {
        Console.WriteLine($"{StudentInfo.Tag} Bo qua trung lap: {evt.EventId}");
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
        return;
    }

    Console.WriteLine(
        $"{StudentInfo.Tag} Nhan: {evt.EventId} [{delivery.RoutingKey}] v{evt.Version} - {evt.Message}");
    await Task.Delay(500);
    await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);
Console.WriteLine(
    $"{StudentInfo.Tag} Subscriber dang lang nghe: queue={queueName}, pattern={bindingPattern}");
await Task.Delay(Timeout.InfiniteTimeSpan);

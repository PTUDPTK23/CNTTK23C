using System.Collections.Concurrent;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var pattern = args.FirstOrDefault() ?? "order.*";
var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost",
    ClientProvidedName = $"EventSubscriber-{pattern}-{StudentInfo.Mssv}"
};
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, true, false);

var queue = "demo.subscriber." + pattern.Replace("*", "star").Replace("#", "hash");
try
{
    await channel.QueueDeclareAsync(queue, durable: false, exclusive: true, autoDelete: true);
}
catch (RabbitMQ.Client.Exceptions.OperationInterruptedException ex) when (ex.ShutdownReason?.ReplyCode == 405)
{
    Console.Error.WriteLine($"{StudentInfo.Tag} {ex.Message}");
    Environment.ExitCode = 1;
    return;
}
await channel.QueueBindAsync(queue, EventNames.Exchange, pattern);
Console.WriteLine($"{StudentInfo.Tag} {EventNames.Exchange} -> {queue} ({pattern})");

var dedup = !args.Contains("--no-dedup");
var processedIds = new ConcurrentDictionary<string, byte>();
Console.WriteLine($"TryAdd = {dedup}");
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    DemoEvent? evt;
    try { evt = JsonSerializer.Deserialize<DemoEvent>(delivery.Body.Span); }
    catch (JsonException) { evt = null; }
    if (evt is null || string.IsNullOrWhiteSpace(evt.EventId))
    {
        await channel.BasicNackAsync(delivery.DeliveryTag, false, requeue: false);
        return;
    }
    var prefix = $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}]";
    if (dedup && !processedIds.TryAdd(evt.EventId, 0))
        Console.WriteLine($"{prefix} Bo qua trung lap: {evt.EventId}");
    else
        Console.WriteLine($"{prefix} Nhan: {evt.EventId} [{delivery.RoutingKey}] v{evt.Version} - {evt.Message}");
    await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
};
await channel.BasicConsumeAsync(queue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Dang nghe {pattern}");
await Task.Delay(Timeout.Infinite);

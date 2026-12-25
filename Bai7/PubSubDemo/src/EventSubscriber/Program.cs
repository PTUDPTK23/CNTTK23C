using System.Collections.Concurrent;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Docker:
// docker run --name edusubmit-rabbitmq --hostname rmq-dtc245120051 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
//
// Cach chay:
//   dotnet run -- "order.*"                -> lang nghe tat ca su kien don hang
//   dotnet run -- "order.#" --no-dedup     -> PT4b: tat chong trung lap
//
// Slide 35 (PT4b): de thuc nghiem su kien trung lap, co the comment dong const duoi
// day hoac comment khoi TryAdd ben trong ReceivedAsync (hoac truyen "--no-dedup").
const bool EnableDeduplication = true;

var bindingPattern = args.Length > 0 ? args[0] : "order.*";
var noDedup = args.Length > 1 && args[1] == "--no-dedup";
var useDedup = EnableDeduplication && !noDedup;

var queueName = $"demo.subscriber.{bindingPattern.Replace("*", "star").Replace("#", "hash")}";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"EventSubscriber-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Declare topic exchange o ca 2 phia (idempotent)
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

static string Log(string message) =>
    $"{StudentInfo.Tag} [{DateTimeOffset.Now:HH:mm:ss}] {message}";

Console.WriteLine(Log($"Dang nghe pattern={bindingPattern} queue={queueName}"));

var processedIds = new ConcurrentDictionary<string, byte>();
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    DemoEvent? evt;
    try
    {
        // DemoEventV2 co them "Priority" se duoc deserialize bo qua (forward compatibility)
        evt = JsonSerializer.Deserialize<DemoEvent>(ea.Body.Span);
    }
    catch (JsonException)
    {
        evt = null;
    }

    if (evt is null)
    {
        Console.WriteLine(Log($"Bo qua su kien khong hop le | key={ea.RoutingKey}"));
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    // Slide 35 (PT4b): comment khoi TryAdd nay de tat chong trung lap (hoac chay --no-dedup).
    if (useDedup && !processedIds.TryAdd(evt.EventId, 0))
    {
        Console.WriteLine(Log($"Bo qua trung lap: {evt.EventId} | key={ea.RoutingKey}"));
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        return;
    }

    Console.WriteLine(Log($"Nhan: {evt.EventId} {evt.Version} -{evt.Message} | key={ea.RoutingKey}"));

    await Task.Delay(500); // mo phong xu ly nghiep vu

    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine(Log("Da nhan Ctrl+C, dang thoat..."));
}

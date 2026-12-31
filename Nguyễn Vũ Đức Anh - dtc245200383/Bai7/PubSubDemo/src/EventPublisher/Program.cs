using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"EventPublisher - {StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

var mode = args.FirstOrDefault();

if (mode == "dup")
{
    var eventId = CreateEventId();
    var evt = CreateEvent(eventId, RoutingKeys.OrderPaid, "Thanh toan don hang (lan 1)");
    await PublishAsync(channel, evt.EventType, evt);
    await PublishAsync(channel, evt.EventType, evt);
}
else if (mode == "v2")
{
    var eventId = CreateEventId();
    var evt = new
    {
        EventId = eventId,
        EventType = RoutingKeys.OrderCreated,
        Message = "Don hang moi (phien ban 2.0)",
        Version = "2.0",
        Timestamp = DateTimeOffset.UtcNow,
        Priority = "High"
    };
    await PublishAsync(channel, RoutingKeys.OrderCreated, evt, eventId, "2.0");
}
else if (mode is not null)
{
    var count = args.Length > 1 && int.TryParse(args[1], out var parsedCount)
        ? parsedCount
        : 1;
    if (count < 1)
    {
        throw new ArgumentOutOfRangeException(nameof(args), "Count must be greater than zero.");
    }

    for (var i = 0; i < count; i++)
    {
        var evt = CreateEvent(CreateEventId(), mode, $"Su kien {mode}");
        await PublishAsync(channel, mode, evt);
    }
}
else
{
    var events = new[]
    {
        CreateEvent(CreateEventId(), RoutingKeys.OrderCreated, "Su kien order.created"),
        CreateEvent(CreateEventId(), RoutingKeys.OrderPaid, "Su kien order.paid"),
        CreateEvent(CreateEventId(), RoutingKeys.OrderShipped, "Su kien order.shipped"),
        CreateEvent(CreateEventId(), RoutingKeys.UserRegistered, "Su kien user.registered"),
        CreateEvent(CreateEventId(), RoutingKeys.UserUpdated, "Su kien user.updated")
    };

    foreach (var evt in events)
    {
        await PublishAsync(channel, evt.EventType, evt);
    }
}

static DemoEvent CreateEvent(string eventId, string routingKey, string message) =>
    new(eventId, routingKey, message, "1.0", DateTimeOffset.UtcNow);

static string CreateEventId() => $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15];

static async Task PublishAsync<T>(
    IChannel channel,
    string routingKey,
    T evt,
    string? eventId = null,
    string? version = null)
{
    var resolvedEventId = eventId ?? (evt is DemoEvent demoEvent
        ? demoEvent.EventId
        : throw new InvalidOperationException("An event ID is required."));
    var resolvedVersion = version ?? (evt is DemoEvent demo
        ? demo.Version
        : "2.0");
    var body = JsonSerializer.SerializeToUtf8Bytes(evt);
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = resolvedEventId,
        Type = routingKey,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: EventNames.Exchange,
        routingKey: routingKey,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine(
        $"{StudentInfo.Tag} Da phat {resolvedEventId} key={routingKey} v{resolvedVersion} ({body.Length} byte)");
}

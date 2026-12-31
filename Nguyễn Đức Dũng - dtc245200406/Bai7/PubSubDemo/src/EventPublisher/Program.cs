using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

string NewEventId() => $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15];

async Task PublishAsync(string routingKey, string eventId, string eventType, object payload)
{
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = eventId,
        Type = eventType,
        Persistent = true
    };
    await channel.BasicPublishAsync(
        exchange: EventNames.Exchange,
        routingKey: routingKey,
        mandatory: false,
        basicProperties: properties,
        body: body);
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da phat {eventId} key={routingKey} ({body.Length} byte)");
}

string? first = args.Length > 0 ? args[0] : null;

if (first is null)
{
    // Mac dinh: phat 5 su kien (3 order.* + 2 user.*) mot lan
    string[] keys =
    {
        RoutingKeys.OrderCreated, RoutingKeys.OrderPaid, RoutingKeys.OrderShipped,
        RoutingKeys.UserRegistered, RoutingKeys.UserUpdated
    };
    foreach (var key in keys)
    {
        var id = NewEventId();
        var evt = new DemoEvent(id, key, $"Su kien {key}", "1.0", DateTimeOffset.UtcNow);
        await PublishAsync(key, id, key, evt);
        await Task.Delay(100);
    }
}
else if (first == "--v2")
{
    // Ban 2.0: them truong Priority, routing key giu nguyen order.created (tuong thich tien)
    var id = NewEventId();
    var payload = new
    {
        EventId = id,
        EventType = RoutingKeys.OrderCreated,
        Message = "Don hang moi (phien ban 2.0)",
        Version = "2.0",
        Timestamp = DateTimeOffset.UtcNow,
        Priority = "High"
    };
    await PublishAsync(RoutingKeys.OrderCreated, id, RoutingKeys.OrderCreated, payload);
}
else if (first == "--dup")
{
    // Phat cung mot EventId hai lan de thu chong trung lap o subscriber (PT4)
    var id = NewEventId();
    var evt = new DemoEvent(id, RoutingKeys.OrderPaid, "Thanh toan don hang (lan 1)", "1.0", DateTimeOffset.UtcNow);
    await PublishAsync(RoutingKeys.OrderPaid, id, RoutingKeys.OrderPaid, evt);
    await Task.Delay(100);
    await PublishAsync(RoutingKeys.OrderPaid, id, RoutingKeys.OrderPaid, evt);
}
else
{
    // Phat mot routing key cu the: --order.created.v2  hay  --order.created 3
    string routingKey = first.TrimStart('-');
    int count = 1;
    if (args.Length > 1 && int.TryParse(args[1], out var parsed)) count = parsed;
    for (int i = 1; i <= count; i++)
    {
        var id = NewEventId();
        var evt = new DemoEvent(id, routingKey, $"Su kien {routingKey} #{i}", "1.0", DateTimeOffset.UtcNow);
        await PublishAsync(routingKey, id, routingKey, evt);
        await Task.Delay(100);
    }
}

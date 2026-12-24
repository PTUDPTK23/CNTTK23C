using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

// Docker:
// docker run --name edusubmit-rabbitmq --hostname rmq-dtc245120051 --rm -p 5672:5672 -p 15672:15672 rabbitmq:3-management
//
// Cach chay:
//   dotnet run                         -> phat 5 su kien mac dinh (v1.0)
//   dotnet run -- --v2                 -> phat DemoEventV2 (Version 2.0, Priority High)
//   dotnet run -- --dup                -> phat 2 su kien cung EventId (thu nghiem PT4b)
//   dotnet run -- order.created.v2 3   -> phat 3 su kien theo routing key tuy y

var factory = new ConnectionFactory
{
    HostName = "localhost",
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}"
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

static string Log(string message) =>
    $"{StudentInfo.Tag} [{DateTimeOffset.Now:HH:mm:ss}] {message}";

static string NewEventId() =>
    $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";

async Task<string> PublishAsync<T>(string key, T evt, string eventId, string eventType)
{
    var json = JsonSerializer.Serialize(evt);
    var body = Encoding.UTF8.GetBytes(json);

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = eventId,
        Type = eventType,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: EventNames.Exchange,
        routingKey: key,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine(Log($"Da phat {eventId} key={key} ({body.Length} byte)"));
    return json;
}

Console.WriteLine(Log($"Nha xuat ban san sang | exchange={EventNames.Exchange}"));

if (args.Length == 1 && args[0] == "--v2")
{
    // PT3: subscriber cu (order.*) van nhan va bo qua truong Priority khong quen biet
    var evt = new DemoEventV2(
        NewEventId(),
        RoutingKeys.OrderCreated,
        "Su kien order.created (v2.0)",
        "2.0",
        DateTimeOffset.UtcNow,
        "High");

    var json = await PublishAsync(RoutingKeys.OrderCreated, evt, evt.EventId, evt.EventType);
    Console.WriteLine(Log($"JSON body: {json}"));
}
else if (args.Length == 1 && args[0] == "--dup")
{
    // PT4b: cung EventId, noi dung khac nhau de kiem tra chong trung lap o subscriber
    var sameId = NewEventId();
    var first = new DemoEvent(
        sameId,
        RoutingKeys.OrderPaid,
        "Thanh toan don hang (lan 1)",
        "1.0",
        DateTimeOffset.UtcNow);
    var second = new DemoEvent(
        sameId,
        RoutingKeys.OrderPaid,
        "Thanh toan don hang (lan 2)",
        "1.0",
        DateTimeOffset.UtcNow);

    await PublishAsync(RoutingKeys.OrderPaid, first, sameId, first.EventType);
    await PublishAsync(RoutingKeys.OrderPaid, second, sameId, second.EventType);
}
else if (args.Length == 0)
{
    string[] keys =
    {
        RoutingKeys.OrderCreated,
        RoutingKeys.OrderPaid,
        RoutingKeys.OrderShipped,
        RoutingKeys.UserRegistered,
        RoutingKeys.UserUpdated
    };

    foreach (var key in keys)
    {
        var evt = new DemoEvent(
            NewEventId(),
            key,
            $"Su kien {key}",
            "1.0",
            DateTimeOffset.UtcNow);

        await PublishAsync(key, evt, evt.EventId, evt.EventType);
        await Task.Delay(200);
    }
}
else
{
    // <routingKey> [count], vi du: order.created.v2 3
    var key = args[0];
    var count = args.Length > 1 && int.TryParse(args[1], out var n) && n > 0 ? n : 1;
    var version = key.EndsWith(".v2", StringComparison.OrdinalIgnoreCase) ? "2.0" : "1.0";

    for (var i = 1; i <= count; i++)
    {
        var evt = new DemoEvent(
            NewEventId(),
            key,
            $"Su kien {key}",
            version,
            DateTimeOffset.UtcNow);

        await PublishAsync(key, evt, evt.EventId, evt.EventType);
    }
}

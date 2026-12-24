// Bước 4: phát 5 sự kiện, mỗi routing key một sự kiện
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var mode = args.Length > 0 ? args[0] : "all";
var count = args.Length > 1 && int.TryParse(args[1], out var n) ? n : 1;
var factory = new ConnectionFactory
{
    HostName = hostName,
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

string NextId() => $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";

switch (mode)
{
    case "all":
        foreach (var key in RoutingKeys.All)
            await PublishAsync(key, NextId(), $"Su kien {key}", "1.0");
        break;

    case "dup":
        var id = NextId();
        await PublishAsync(RoutingKeys.OrderPaid, id, "Thanh toan don hang (lan 1)", "1.0");
        await PublishAsync(RoutingKeys.OrderPaid, id, "Thanh toan don hang (lan 2 - TRUNG)", "1.0");
        break;

    case "v2":
        var v2Id = NextId();
        var v2 = new
        {
            EventId = v2Id,
            EventType = RoutingKeys.OrderCreated,
            Message = "Don hang moi (phien ban 2.0, co Priority)",
            Version = "2.0",
            Timestamp = DateTimeOffset.UtcNow,
            Priority = "High"
        };
        await channel.BasicPublishAsync(
            exchange: EventNames.Exchange,
            routingKey: RoutingKeys.OrderCreated,
            mandatory: false,
            basicProperties: new BasicProperties { ContentType = "application/json", MessageId = v2Id, Persistent = true },
            body: Encoding.UTF8.GetBytes(JsonSerializer.Serialize(v2)));
        Console.WriteLine($"{StudentInfo.Tag} Da phat {v2Id} v2.0");
        break;

    default:
        for (var i = 0; i < count; i++)
            await PublishAsync(mode, NextId(), $"Su kien {mode} #{i + 1}", "1.0");
        break;
}

Console.WriteLine($"{StudentInfo.Tag} Xong. Publisher khong biet ai da nhan - do la viec cua exchange.");

async Task PublishAsync(string routingKey, string eventId, string message, string version)
{
    var evt = new DemoEvent(eventId, routingKey, message, version, DateTimeOffset.UtcNow);
    var json = JsonSerializer.Serialize(evt);
    var body = Encoding.UTF8.GetBytes(json);

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = eventId,
        Type = routingKey,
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
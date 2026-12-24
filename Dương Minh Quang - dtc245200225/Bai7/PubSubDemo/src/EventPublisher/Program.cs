using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost",
    ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}"
};
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.ExchangeDeclareAsync(EventNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
Console.WriteLine($"{StudentInfo.Tag} Da khai bao exchange {EventNames.Exchange} (topic)");
var mode = args.FirstOrDefault() ?? "all";
switch (mode)
{
    case "all":
        foreach (var key in RoutingKeys.All) await Publish(key, NextId(), $"Su kien {key}");
        break;
    case "dup":
        var id = NextId();
        await Publish(RoutingKeys.OrderPaid, id, "Thanh toan lan 1");
        await Publish(RoutingKeys.OrderPaid, id, "Thanh toan lan 2 - TRUNG");
        break;
    case "v2":
        await Publish(RoutingKeys.OrderCreated, NextId(), "Don hang co Priority", v2: true);
        break;
    default:
        var count = args.Length > 1 ? int.Parse(args[1]) : 1;
        for (int i = 1; i <= count; i++) await Publish(mode, NextId(), $"Su kien {mode} #{i}");
        break;
}
string NextId() => $"EVT-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";

async Task Publish(string key, string id, string message, bool v2 = false)
{
    var time = DateTimeOffset.UtcNow;
    var body = v2
        ? JsonSerializer.SerializeToUtf8Bytes(new { EventId = id, EventType = key,
            Message = message, Version = "2.0", Timestamp = time, Priority = "High" })
        : JsonSerializer.SerializeToUtf8Bytes(new DemoEvent(id, key, message, "1.0", time));
    var props = new BasicProperties
    {
        ContentType = "application/json", MessageId = id, Type = key, Persistent = true
    };
    await channel.BasicPublishAsync(EventNames.Exchange, key, false, props, body);
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da phat {id} key={key}");
}

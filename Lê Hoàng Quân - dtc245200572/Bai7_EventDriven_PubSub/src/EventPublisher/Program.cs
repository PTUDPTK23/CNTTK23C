
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Khai báo Topic Exchange
await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);
if (args.Length > 0 && args[0] == "dup")
{
    var eventId = Guid.NewGuid().ToString();

    var demoEvent = new DemoEvent(
        EventId: eventId,
        EventType: RoutingKeys.OrderCreated,
        Message: "Test duplicate event",
        Version: "1.0",
        Timestamp: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(demoEvent));

    for (var i = 0; i < 2; i++)
    {
        await channel.BasicPublishAsync(
            exchange: EventNames.Exchange,
            routingKey: RoutingKeys.OrderCreated,
            body: body);

        Console.WriteLine(
            $"{StudentInfo.Tag} Đã gửi sự kiện: {eventId}");
    }

    return;
}
Console.WriteLine($"{StudentInfo.Tag} Publisher đã kết nối RabbitMQ.");
Console.WriteLine("Nhập routing key (mặc định: order.created).");
Console.WriteLine("Nhấn Enter để gửi sự kiện.");

while (true)
{
    Console.Write("\nRouting key: ");
    var routingKey = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(routingKey))
        routingKey = RoutingKeys.OrderCreated;

    Console.Write("Nội dung sự kiện: ");
    var message = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(message))
        message = "Demo event";

    var demoEvent = new DemoEvent(
    EventId: Guid.NewGuid().ToString(),
    EventType: routingKey,
    Message: message,
    Version: "2.0",
    Timestamp: DateTimeOffset.UtcNow)
{
    Priority = "High"
};

    var body = Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(demoEvent));

    await channel.BasicPublishAsync(
        exchange: EventNames.Exchange,
        routingKey: routingKey,
        body: body);

    Console.WriteLine($"{StudentInfo.Tag} Đã gửi: {routingKey}");
}

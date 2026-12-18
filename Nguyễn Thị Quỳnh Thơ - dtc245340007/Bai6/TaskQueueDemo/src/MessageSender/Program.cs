using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var mode = args.FirstOrDefault()?.ToLowerInvariant();

if (mode == "hong")
{
    var brokenBody = Encoding.UTF8.GetBytes("{ day-khong-phai-json");
    var brokenProps = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = $"TASK-ERR-{Random.Shared.Next(1000, 9999)}",
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: brokenProps,
        body: brokenBody);

    Console.WriteLine("[x] Da gui thong diep hong (JSON khong hop le)");
    return;
}

var isTransient = mode is "tam-thoi" or "transient";
var taskBaseName = isTransient ? "tam-thoi" : "Cham bai";
var count = isTransient ? 1 : 5;

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskBaseName} {i}",
        Priority: 1,
        CreatedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine($"[x] Da gui {message.TaskId}: {message.TaskName}");
}
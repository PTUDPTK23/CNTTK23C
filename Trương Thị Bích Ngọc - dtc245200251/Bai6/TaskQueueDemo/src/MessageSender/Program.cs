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

if (args.Length > 0 && args[0].Equals("hong", StringComparison.OrdinalIgnoreCase))
{
    const string brokenJson = "{ day-khong-phai-json";
    var brokenBody = Encoding.UTF8.GetBytes(brokenJson);
    var brokenProps = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = "TASK-BROKEN",
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: brokenProps,
        body: brokenBody);

    Console.WriteLine($"[Sent-Broken] {brokenJson}");
    return;
}

var count = 5;
var taskName = "Cham bai";

if (args.Length >= 2 && int.TryParse(args[0], out var parsedCount))
{
    count = parsedCount;
    taskName = string.Join(" ", args.Skip(1));
}
else if (args.Length == 1 && int.TryParse(args[0], out var onlyCount))
{
    count = onlyCount;
}
else if (args.Length >= 1)
{
    taskName = string.Join(" ", args);
}

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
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

    Console.WriteLine($"[Sent] {message.TaskId}: {message.TaskName} ({body.Length} byte)");
}

Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}.");
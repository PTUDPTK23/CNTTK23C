using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var count = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 5;
var taskName = args.Length > 1 ? args[1] : "Cham bai";
var priority = args.Length > 2 && int.TryParse(args[2], out var p) ? Math.Clamp(p, 1, 3) : 1;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

if (args.Length > 0 && args[0] == "hong")
{
    var badBody = Encoding.UTF8.GetBytes("{ day-khong-phai-json");
    await channel.BasicPublishAsync(string.Empty, QueueNames.TaskQueue, false, new BasicProperties { Persistent = true }, badBody);
    Console.WriteLine("Da gui 1 thong diep hong (JSON sai).");
    return;
}

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: priority,
        CreatedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };

    await channel.BasicPublishAsync(string.Empty, QueueNames.TaskQueue, false, properties, body);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} (uu tien {priority})");
}
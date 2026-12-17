using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

// Cach dung: [so luong | hong] [ten viec] [uu tien 1-3]
var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(queue: QueueNames.TaskQueue, durable: true,
    exclusive: false, autoDelete: false, arguments: null);

async Task SendAsync(byte[] body, string id)
{
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = id,
        Persistent = true
    };
    await channel.BasicPublishAsync(exchange: string.Empty, routingKey: QueueNames.TaskQueue,
        mandatory: false, basicProperties: properties, body: body);
}

if (args.Length > 0 && args[0] == "hong")
{
    await SendAsync(Encoding.UTF8.GetBytes("{ day-khong-phai-json"), "HONG");
    Console.WriteLine("Da gui 1 thong diep hong.");
    return;
}

var count = args.Length > 0 && int.TryParse(args[0], out var n) ? n : 1;
var taskName = args.Length > 1 ? args[1] : "Cham bai";
var priority = args.Length > 2 && int.TryParse(args[2], out var p) ? Math.Clamp(p, 1, 3) : 1;

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage($"TASK-{i:0000}", $"{taskName} {i}", priority, DateTimeOffset.UtcNow);
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
    await SendAsync(body, message.TaskId);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} ({body.Length} byte)");
}

Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}'. Khong cho ai xu ly!");

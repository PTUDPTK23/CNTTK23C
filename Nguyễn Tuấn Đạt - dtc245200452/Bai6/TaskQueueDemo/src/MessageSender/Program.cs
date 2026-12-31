using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var isTransient = args.Any(a => a.Equals("--transient", StringComparison.OrdinalIgnoreCase));
var positionalArgs = args.Where(a => !a.Equals("--transient", StringComparison.OrdinalIgnoreCase)).ToArray();

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

if (positionalArgs.Length > 0)
{
    if (positionalArgs[0].Equals("hong", StringComparison.OrdinalIgnoreCase))
    {
        await PublishRawAsync(channel, "{ day-khong-phai-json", "MALFORMED-0001", persistent: !isTransient);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui thong diep JSON hong vao '{QueueNames.TaskQueue}'.");
        return 0;
    }

    if (!int.TryParse(positionalArgs[0], out var count) || count <= 0)
    {
        Console.Error.WriteLine("Doi so thu nhat phai la so luong cong viec (> 0) hoac 'hong'.");
        return 1;
    }

    var taskName = positionalArgs.Length > 1 && !string.IsNullOrWhiteSpace(positionalArgs[1])
        ? positionalArgs[1].Trim()
        : "Cham bai";

    var priority = 1;
    if (positionalArgs.Length > 2 && (!int.TryParse(positionalArgs[2], out priority) || priority is < 1 or > 3))
    {
        Console.Error.WriteLine("Muc uu tien (doi so thu ba) chi nhan gia tri 1, 2 hoac 3.");
        return 1;
    }

    for (var i = 1; i <= count; i++)
    {
        var message = new TaskMessage(
            TaskId: $"TASK-{i:0000}",
            TaskName: $"{taskName} {i}",
            Priority: priority,
            CreatedAt: DateTimeOffset.UtcNow);

        var bytes = await PublishTaskAsync(channel, message, persistent: !isTransient);
        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} (uu tien {message.Priority}, {bytes} byte)");
    }

    Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}. Khong cho ai xu ly!");
    return 0;
}

Console.WriteLine($"MessageSender da ket noi '{QueueNames.TaskQueue}' tai {hostName}.");
Console.WriteLine("Nhap ten cong viec (hoac 'hong' de gui JSON loi, 'exit' de thoat):");
var seq = 0;
while (true)
{
    Console.Write("> ");
    var line = Console.ReadLine();
    if (line is null || line.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    var trimmed = line.Trim();
    if (string.IsNullOrWhiteSpace(trimmed))
    {
        continue;
    }

    if (trimmed.Equals("hong", StringComparison.OrdinalIgnoreCase))
    {
        await PublishRawAsync(channel, "{ day-khong-phai-json", $"MALFORMED-{++seq:0000}", persistent: !isTransient);
        Console.WriteLine("Da gui thong diep JSON hong.");
        continue;
    }

    var message = new TaskMessage(
        TaskId: $"TASK-{++seq:0000}",
        TaskName: trimmed,
        Priority: 1,
        CreatedAt: DateTimeOffset.UtcNow);

    var bytes = await PublishTaskAsync(channel, message, persistent: !isTransient);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} ({bytes} byte)");
}

return 0;

static async Task<int> PublishTaskAsync(IChannel channel, TaskMessage message, bool persistent)
{
    var json = JsonSerializer.Serialize(message);
    return await PublishRawAsync(channel, json, message.TaskId, persistent);
}

static async Task<int> PublishRawAsync(IChannel channel, string payload, string messageId, bool persistent)
{
    var body = Encoding.UTF8.GetBytes(payload);
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = messageId,
        Persistent = persistent
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body);

    return body.Length;
}


using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
               ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = hostName
};

await using var connection =
    await factory.CreateConnectionAsync("MessageSender");

await using var channel =
    await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Gửi thông điệp hỏng để kiểm tra NACK requeue=false
if (args.Length > 0 && args[0].Equals(
        "hong", StringComparison.OrdinalIgnoreCase))
{
    var invalidBody = Encoding.UTF8.GetBytes(
        "{ day-khong-phai-json");

    var invalidProperties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = "TASK-HONG",
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: invalidProperties,
        body: invalidBody);

    Console.WriteLine("Da gui mot thong diep JSON hong.");
    return;
}

// Đọc số lượng công việc
var count = args.Length > 0 && int.TryParse(args[0], out var parsedCount)
    ? parsedCount
    : 5;

// Đọc tên công việc
var taskName = args.Length > 1 ? args[1] : "Cham bai";

// Đọc mức ưu tiên (1-3), mặc định là 1
var priority = args.Length > 2 && int.TryParse(args[2], out var parsedPriority)
    ? parsedPriority
    : 1;

if (priority < 1 || priority > 3)
{
    Console.WriteLine("Muc uu tien phai nam trong khoang 1-3.");
    return;
}

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: priority,
        CreatedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(message));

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

    Console.WriteLine(
        $"Da gui {message.TaskId}: {message.TaskName} - Uu tien {message.Priority} ({body.Length} byte)");
}

Console.WriteLine(
    $"Xong. Da dua {count} cong viec uu tien {priority} vao '{QueueNames.TaskQueue}' tai {hostName}.");

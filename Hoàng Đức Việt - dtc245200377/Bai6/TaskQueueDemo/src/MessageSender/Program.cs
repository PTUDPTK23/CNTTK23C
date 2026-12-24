using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var mode = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "batch";

var factory = new ConnectionFactory
{
    HostName = hostName
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

if (mode == "hong")
{
    var invalidPayload = "{ \"TaskId\": \"TASK-ERR\", broken_json";
    var body = Encoding.UTF8.GetBytes(invalidPayload);
    var props = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = Guid.NewGuid().ToString("N"),
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: props,
        body: body);

    Console.WriteLine($"[MessageSender] Da gui thong diep JSON hong toi '{QueueNames.TaskQueue}': {invalidPayload}");
    return;
}

var tasks = mode == "tam-thoi"
    ? new[]
    {
        new TaskMessage("TASK-TMP-01", "xu-ly-tam-thoi", 2, DateTimeOffset.UtcNow)
    }
    : new[]
    {
        new TaskMessage("TASK-001", "gui-email-xac-nhan", 1, DateTimeOffset.UtcNow),
        new TaskMessage("TASK-002", "tao-bao-cao-pdf", 2, DateTimeOffset.UtcNow),
        new TaskMessage("TASK-003", "nen-anh-dai-dien", 1, DateTimeOffset.UtcNow),
        new TaskMessage("TASK-004", "dong-bo-du-lieu", 3, DateTimeOffset.UtcNow),
        new TaskMessage("TASK-005", "xoa-cache-cu", 1, DateTimeOffset.UtcNow)
    };

foreach (var task in tasks)
{
    var json = JsonSerializer.Serialize(task);
    var body = Encoding.UTF8.GetBytes(json);
    var props = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = task.TaskId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: props,
        body: body);

    Console.WriteLine($"[MessageSender] Da gui {task.TaskId} | Name={task.TaskName} | Priority={task.Priority} | MessageId={props.MessageId}");
}

Console.WriteLine($"[MessageSender] Hoan tat gui {tasks.Length} viec toi RabbitMQ ({hostName}/{QueueNames.TaskQueue}).");

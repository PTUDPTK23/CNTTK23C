using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var malformedMessage = args.Length == 1
    && string.Equals(args[0], "hong", StringComparison.OrdinalIgnoreCase);

var count = 5;
var taskName = "Cham bai";
var priority = 1;

if (args.Length > 0 && !malformedMessage)
{
    if (args.Length is < 2 or > 3
        || !int.TryParse(args[0], out count)
        || count <= 0
        || (args.Length == 3 && !int.TryParse(args[2], out priority)))
    {
        Console.Error.WriteLine("Cach dung: MessageSender [<so_luong> <ten_viec> [<muc_uu_tien>]] | hong");
        return 1;
    }

    taskName = args[1];
}

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = hostName };

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var messageCount = malformedMessage ? 1 : count;

for (var index = 0; index < messageCount; index++)
{
    var taskId = Guid.NewGuid().ToString();
    var taskLabel = malformedMessage ? "<JSON khong hop le>" : taskName;
    var body = malformedMessage
        ? Encoding.UTF8.GetBytes("{ day-khong-phai-json")
        : Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new TaskMessage(taskId, taskName, priority, DateTimeOffset.UtcNow)));

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = taskId,
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine(
        $"{DateTimeOffset.Now:O} | TaskId={taskId} | TaskName={taskLabel} | Bytes={body.Length}");
}

return 0;

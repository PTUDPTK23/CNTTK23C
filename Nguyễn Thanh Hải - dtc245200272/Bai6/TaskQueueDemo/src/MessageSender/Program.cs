using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var count = 1;
if (args.Length > 0 && (!int.TryParse(args[0], out count) || count < 1))
{
    Console.Error.WriteLine("Số lượng công việc phải là số nguyên lớn hơn 0.");
    return 1;
}

var taskName = args.Length > 1 ? args[1] : "Demo task";
var priority = 1;
if (args.Length > 2 && !int.TryParse(args[2], out priority))
{
    Console.Error.WriteLine("Priority phải là số nguyên trong khoảng 1..3.");
    return 1;
}

if (priority is < 1 or > 3)
{
    Console.Error.WriteLine("Priority phải nằm trong khoảng 1..3.");
    return 1;
}

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

for (var index = 1; index <= count; index++)
{
    var message = new TaskMessage(
        Guid.NewGuid().ToString(),
        taskName,
        priority,
        DateTimeOffset.UtcNow);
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
    Console.WriteLine($"Sent {index}/{count}: {message.TaskName} (priority {message.Priority})");
}

return 0;

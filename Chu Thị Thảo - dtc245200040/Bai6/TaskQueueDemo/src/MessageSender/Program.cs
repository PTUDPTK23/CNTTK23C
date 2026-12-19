
using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    UserName = "guest",
    Password = "guest"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine("Da ket noi RabbitMQ.");
Console.WriteLine($"Queue: {QueueNames.TaskQueue}");

var sendRequeue = args.Length > 0 &&
    args[0].Equals("--requeue", StringComparison.OrdinalIgnoreCase);

if (sendRequeue)
{
    var message = new TaskMessage(
        TaskId: Guid.NewGuid().ToString("N"),
        TaskName: "REQUEUE-TEST",
        Priority: 1,
        CreatedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(message));

    var properties = new BasicProperties
    {
        Persistent = true,
        ContentType = "application/json",
        MessageId = message.TaskId
    };

    await channel.BasicPublishAsync(
        exchange: "",
        routingKey: QueueNames.TaskQueue,
        mandatory: true,
        basicProperties: properties,
        body: body);

    Console.WriteLine("Da gui message REQUEUE-TEST.");
}
else
{
    for (int i = 1; i <= 5; i++)
    {
        var message = new TaskMessage(
            TaskId: Guid.NewGuid().ToString("N"),
            TaskName: $"Cong viec thu {i}",
            Priority: i % 3 + 1,
            CreatedAt: DateTimeOffset.UtcNow);

        var body = Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(message));

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = message.TaskId
        };

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueNames.TaskQueue,
            mandatory: true,
            basicProperties: properties,
            body: body);

        Console.WriteLine(
            $"Da gui: {message.TaskName} | Priority: {message.Priority}");
    }

    Console.WriteLine("Hoan tat gui 5 messages.");
}

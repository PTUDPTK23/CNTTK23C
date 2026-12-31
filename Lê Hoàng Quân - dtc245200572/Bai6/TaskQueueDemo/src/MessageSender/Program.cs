using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var count = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 1;
if (count < 1)
{
    Console.WriteLine("So luong cong viec phai lon hon 0.");
    return;
}

var hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
var factory = new ConnectionFactory
{
    HostName = hostName,
    UserName = "guest",
    Password = "guest",
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(
    QueueNames.TaskQueue, durable: true, exclusive: false, autoDelete: false, arguments: null);

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        Guid.NewGuid(),
        $"Cong viec demo #{i}",
        i % 3,
        DateTime.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId.ToString(),
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: "",
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine($"Da gui: {message.TaskName} ({message.TaskId})");
}

Console.WriteLine($"Da gui tong cong {count} thong diep.");

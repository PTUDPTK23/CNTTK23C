using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var count = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 1;
if (count < 1)
{
    Console.WriteLine("Số lượng công việc phải lớn hơn 0.");
    return;
}

var hostname = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ??
               Environment.GetEnvironmentVariable("RabbitMQ__HostName") ??
               "localhost";

var factory = new ConnectionFactory
{
    HostName = hostname,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        Guid.NewGuid(),
        $"Cong viec {i}",
        i % 3 + 1,
        DateTimeOffset.Now);

    var json = JsonSerializer.Serialize(message);
    var body = Encoding.UTF8.GetBytes(json);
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

    Console.WriteLine($"Đã gửi: TaskId={message.TaskId}, TaskName={message.TaskName}");
}

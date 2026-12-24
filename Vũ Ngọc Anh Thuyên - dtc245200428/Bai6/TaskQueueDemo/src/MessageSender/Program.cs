using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? "localhost";

var sendBrokenJson = args.Length > 0 && string.Equals(args[0], "hong", StringComparison.OrdinalIgnoreCase);

int count = 5;
string taskName = "Cham bai";
int priority = 1;

if (!sendBrokenJson)
{
    if (args.Length > 0)
    {
        if (!int.TryParse(args[0], out count) || count <= 0)
        {
            Console.Error.WriteLine("Loi tham so: so viec phai la so nguyen duong (hoac 'hong' de gui JSON loi).");
            return 1;
        }
    }

    if (args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
    {
        taskName = args[1].Trim();
    }

    if (args.Length > 2)
    {
        if (!int.TryParse(args[2], out priority) || priority is < 1 or > 3)
        {
            Console.Error.WriteLine("Loi tham so: priority chi nhan gia tri 1..3 (mac dinh 1).");
            return 1;
        }
    }
}

try
{
    var factory = new ConnectionFactory
    {
        HostName = hostName,
        ClientProvidedName = "MessageSender"
    };

    await using var connection = await factory.CreateConnectionAsync("MessageSender");
    await using var channel = await connection.CreateChannelAsync();

    await channel.QueueDeclareAsync(
        queue: QueueNames.TaskQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null);

    if (sendBrokenJson)
    {
        const string brokenJson = "{ day-khong-phai-json";
        var brokenBody = Encoding.UTF8.GetBytes(brokenJson);
        var brokenProps = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = "TASK-HONG",
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueNames.TaskQueue,
            mandatory: false,
            basicProperties: brokenProps,
            body: brokenBody);

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui thong diep hong ({brokenBody.Length} byte): {brokenJson}");
        Console.WriteLine($"Xong. Da dua 1 thong diep JSON hong vao '{QueueNames.TaskQueue}' tai {hostName}.");
        return 0;
    }

    for (var i = 1; i <= count; i++)
    {
        var message = new TaskMessage(
            TaskId: $"TASK-{i:0000}",
            TaskName: $"{taskName} {i}",
            Priority: priority,
            CreatedAt: DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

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
            $"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} (uu tien {message.Priority}, {body.Length} byte)");
    }

    Console.WriteLine(
        $"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}. Khong cho ai xu ly!");
    return 0;
}
catch (BrokerUnreachableException ex)
{
    Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [LOI] {ex.GetType().Name}: Khong the ket noi RabbitMQ tai '{hostName}': {ex.Message}");
    return 1;
}

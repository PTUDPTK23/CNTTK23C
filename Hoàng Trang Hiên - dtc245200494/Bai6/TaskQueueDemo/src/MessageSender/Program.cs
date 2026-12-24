using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";                    // Mã nguồn 6.7

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

// Bước 4b: Khai báo hàng đợi (Mã nguồn 6.2)
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Hỗ trợ gửi thử JSON hỏng cho Bước 6-7: dotnet run --project src/MessageSender -- hong
if (args.Length > 0 && args[0].Equals("hong", StringComparison.OrdinalIgnoreCase))
{
    var brokenBody = Encoding.UTF8.GetBytes("{ day-khong-phai-json");
    var brokenProps = new BasicProperties { ContentType = "application/json", Persistent = true };
    await channel.BasicPublishAsync(string.Empty, QueueNames.TaskQueue, false, brokenProps, brokenBody);
    Console.WriteLine("Da gui 1 thong diep JSON hong.");
    return;
}

var count = args.Length > 0 && int.TryParse(args[0], out var n) ? n : 5;
var taskName = args.Length > 1 ? args[1] : "Cham bai";

// Bước 4c: Tuần tự hóa và publish (Mã nguồn 6.4)
for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: 1,
        CreatedAt: DateTimeOffset.UtcNow);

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

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} ({body.Length} byte)");
}

Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}. Khong cho ai xu ly!");
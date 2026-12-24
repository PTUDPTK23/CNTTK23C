using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

// Cách chạy: dotnet run --project src/MessageSender -- [so viec] [ten viec]
// Vi du:     dotnet run --project src/MessageSender -- 5 "Cham bai"
var count = args.Length > 0 && int.TryParse(args[0], out var n) ? n : 5;
var taskName = args.Length > 1 ? args[1] : "Cham bai";

// Gui "hong" de gui 1 thong diep hong (dung o Buoc 7)
var sendBroken = args.Length > 0 && args[0] == "hong";

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName")
               ?? "localhost";

// Connection: mo MOT lan. Channel: mo theo viec
var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

// Khai bao hang doi (cung ten, cung tham so voi ben nhan)
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

if (sendBroken)
{
    var rubbish = Encoding.UTF8.GetBytes("{ day-khong-phai-json");
    await channel.BasicPublishAsync(string.Empty, QueueNames.TaskQueue, rubbish);
    Console.WriteLine("Da gui 1 thong diep hong.");
    return;
}

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: 1,
        CreatedAt: DateTimeOffset.UtcNow);

    // Doi tuong C# -> JSON -> byte
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };

    // exchange "" (mac dinh) + routingKey = ten queue => gui thang vao 1 hang doi
    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} ({body.Length} byte)");
}

Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}. Khong cho ai xu ly!");
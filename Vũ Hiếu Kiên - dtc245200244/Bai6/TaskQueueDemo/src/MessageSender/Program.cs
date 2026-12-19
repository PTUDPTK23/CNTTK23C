using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

// Khai báo hàng đợi idempotent: cùng tên phải cùng tham số (durable: true).
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Chế độ phá thử: gửi 1 thông điệp không phải JSON để worker nack, requeue=false.
if (args.Length > 0 && string.Equals(args[0], "hong", StringComparison.OrdinalIgnoreCase))
{
    var brokenBody = Encoding.UTF8.GetBytes("{ day-khong-phai-json");
    var brokenProps = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = "BROKEN-0001",
        Persistent = true
    };
    await channel.BasicPublishAsync(exchange: string.Empty,
        routingKey: QueueNames.TaskQueue, mandatory: false,
        basicProperties: brokenProps, body: brokenBody);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui 1 thong diep JSON hong ({brokenBody.Length} byte) vao '{QueueNames.TaskQueue}'.");
    Console.WriteLine("Cho worker tu choi (nack, requeue=false).");
    return 0;
}

// Cú pháp: dotnet run --project src/MessageSender -- [soLuong] [tenViec] [uuTien 1..3]
var count = 1;
if (args.Length > 0 && (!int.TryParse(args[0], out count) || count < 1))
{
    Console.Error.WriteLine("So luong viec phai la so nguyen duong.");
    return 1;
}

var taskName = args.Length > 1 ? args[1] : "Cham bai";

var priority = 1;
if (args.Length > 2 && (!int.TryParse(args[2], out priority) || priority is < 1 or > 3))
{
    Console.Error.WriteLine("Muc uu tien chi nhan 1..3 (1: thuong, 2: cao, 3: khan).");
    return 1;
}

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{taskName} {i}",
        Priority: priority,
        CreatedAt: DateTimeOffset.UtcNow);

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = message.TaskId,
        Persistent = true
    };

    await channel.BasicPublishAsync(exchange: string.Empty,
        routingKey: QueueNames.TaskQueue, mandatory: false,
        basicProperties: properties, body: body);

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui {message.TaskId}: {message.TaskName} (uu tien {message.Priority}, {body.Length} byte)");
}

Console.WriteLine($"Xong. Da dua {count} cong viec vao '{QueueNames.TaskQueue}' tai {hostName}. Khong cho ai xu ly!");
return 0;

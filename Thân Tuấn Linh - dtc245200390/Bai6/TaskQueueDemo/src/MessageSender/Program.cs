using System.Text;
using System.Text.Json;
using Messaging.Contracts;
using RabbitMQ.Client;

// MessageSender — PRODUCER của TaskQueueDemo (Mã nguồn 6.1, 6.2, 6.4, 6.7).
// Cách dùng:
//   dotnet run --project src/MessageSender -- 5                 -> gửi 5 việc "Cham bai 1..5", ưu tiên 1
//   dotnet run --project src/MessageSender -- 1 tam-thoi        -> gửi 1 việc giả lập lỗi tạm thời
//   dotnet run --project src/MessageSender -- 3 gap 3           -> gửi 3 việc mức ưu tiên 3 (luyện tập PI 6.2)
//   dotnet run --project src/MessageSender -- hong              -> gửi 1 thông điệp KHÔNG phải JSON

var firstArg = args.Length > 0 ? args[0] : "5";
var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("MessageSender");
await using var channel = await connection.CreateChannelAsync();

// Khai báo hàng đợi idempotent: bên gửi và bên nhận phải dùng CÙNG tham số.
await channel.QueueDeclareAsync(
    queue: QueueNames.TaskQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Ca "phá thử": gửi thông điệp hỏng để worker phải nack, requeue=false.
if (string.Equals(firstArg, "hong", StringComparison.OrdinalIgnoreCase))
{
    var brokenBody = Encoding.UTF8.GetBytes("{ day-khong-phai-json");
    var brokenProps = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = "BROKEN-0001",
        Persistent = true
    };

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueNames.TaskQueue,
        mandatory: false,
        basicProperties: brokenProps,
        body: brokenBody);

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Da gui 1 thong diep hong (khong phai JSON) vao '{QueueNames.TaskQueue}'.");
    return;
}

var count = int.TryParse(firstArg, out var parsedCount) && parsedCount > 0 ? parsedCount : 5;
var baseName = args.Length > 1 ? args[1] : "Cham bai";
var priority = args.Length > 2 && int.TryParse(args[2], out var parsedPriority) ? parsedPriority : 1;

for (var i = 1; i <= count; i++)
{
    var message = new TaskMessage(
        TaskId: $"TASK-{i:0000}",
        TaskName: $"{baseName} {i}",
        Priority: priority,
        CreatedAt: DateTimeOffset.UtcNow);

    // Tuần tự hóa: đối tượng C# -> JSON -> mảng byte UTF-8.
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

    var properties = new BasicProperties
    {
        ContentType = "application/json", // bên nhận biết cách giải mã
        MessageId = message.TaskId,       // định danh để truy vết, chống trùng
        Persistent = true                 // ghi xuống đĩa, còn sau khi broker khởi động lại
    };

    // Default exchange "" định tuyến theo đúng tên queue nằm ở routingKey.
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

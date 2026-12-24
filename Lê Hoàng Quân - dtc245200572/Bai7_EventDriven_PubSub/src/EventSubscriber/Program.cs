using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EventContracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Khai báo Topic Exchange giống Publisher
await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

// Xác định routing pattern
var routingPattern = args.Length > 0 ? args[0] : "order.*";
var processedIds = new ConcurrentDictionary<string, byte>();
// Tạo tên queue cố định theo routing pattern
var queueName = $"demo.subscriber.{routingPattern
    .Replace("*", "star")
    .Replace("#", "hash")}";

// Khai báo queue riêng cho Subscriber
await channel.QueueDeclareAsync(
    queue: queueName,
    durable: false,
    exclusive: false,
    autoDelete: true);

// Bind queue với Topic Exchange
await channel.QueueBindAsync(
    queue: queueName,
    exchange: EventNames.Exchange,
    routingKey: routingPattern);

Console.WriteLine($"{StudentInfo.Tag} Subscriber đang lắng nghe: {routingPattern}");
Console.WriteLine($"Queue: {queueName}");
Console.WriteLine("Nhấn Ctrl+C để dừng.\n");

// Tạo Consumer
var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.ToArray());
        var demoEvent = JsonSerializer.Deserialize<DemoEvent>(json);

        if (demoEvent is null)
        {
            await channel.BasicNackAsync(
                ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        // Kiểm tra sự kiện đã được xử lý chưa
        

        Console.WriteLine($"{StudentInfo.Tag} Nhận sự kiện:");
        Console.WriteLine($"  EventId: {demoEvent.EventId}");
        Console.WriteLine($"  Type: {demoEvent.EventType}");
        Console.WriteLine($"  Message: {demoEvent.Message}");
        Console.WriteLine($"  Version: {demoEvent.Version}");
        Console.WriteLine($"  Timestamp: {demoEvent.Timestamp}");

        await channel.BasicAckAsync(
            ea.DeliveryTag,
            multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Lỗi xử lý: {ex.Message}");

        await channel.BasicNackAsync(
            ea.DeliveryTag,
            multiple: false,
            requeue: false);
    }
};
// Bắt đầu nhận message
await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

await Task.Delay(Timeout.Infinite);

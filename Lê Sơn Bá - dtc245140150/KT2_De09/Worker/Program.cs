using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "exam.rooms";
var hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var raw = Encoding.UTF8.GetString(ea.Body.ToArray());

    try
    {
        var doc = JsonSerializer.Deserialize<RoomTicketMessage>(raw, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (doc is null || string.IsNullOrWhiteSpace(doc.TicketCode) || string.IsNullOrWhiteSpace(doc.RoomCode))
        {
            throw new JsonException("Thiếu TicketCode hoặc RoomCode.");
        }

        Console.WriteLine($"Ticket={doc.TicketCode} | Room={doc.RoomCode} | Desks={doc.DeskCount}");
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[REJECT requeue=false] {ex.Message} | Raw={raw}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe '{queueName}' trên {hostName}. Nhấn Enter để thoát.");
Console.ReadLine();

sealed record RoomTicketMessage(string TicketCode, string RoomCode, int DeskCount);

using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "exam.rooms";
var factory = new ConnectionFactory { HostName = "localhost" };

IConnection? conn = null;
while (conn is null)
{
    try { conn = await factory.CreateConnectionAsync(); }
    catch { await Task.Delay(1500); }
}

await using var channel = await conn.CreateChannelAsync();
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var msg = JsonSerializer.Deserialize<ExamRoomMessage>(ea.Body.Span)
                  ?? throw new JsonException("Payload null.");

        Console.WriteLine($"[EXAM] Phiếu: {msg.ticketId} | Phòng: {msg.roomCode} | Số bàn: {msg.deskCount}");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[LỖI JSON] Từ chối thông điệp (requeue=false): {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[LỖI XỬ LÝ] {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(queue: QueueName, autoAck: false, consumer: consumer);
Console.WriteLine($"Worker đang lắng nghe '{QueueName}'...");
await Task.Delay(Timeout.Infinite);

record ExamRoomMessage(string ticketId, string roomCode, int deskCount);
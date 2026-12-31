using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "office.water";
var factory = new ConnectionFactory { HostName = "localhost" };

await using var conn = await factory.CreateConnectionAsync();
await using var ch = await conn.CreateChannelAsync();

await ch.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
await ch.BasicQosAsync(0, 1, false);

var consumer = new AsyncEventingBasicConsumer(ch);
consumer.ReceivedAsync += async (_, ea) =>
{
    var raw = Encoding.UTF8.GetString(ea.Body.Span);
    try
    {
        var msg = JsonSerializer.Deserialize<WaterTicket>(
            raw,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (msg is null ||
            string.IsNullOrWhiteSpace(msg.TicketId) ||
            string.IsNullOrWhiteSpace(msg.Location) ||
            msg.Bottles < 1)
        {
            throw new InvalidDataException("Dữ liệu phiếu không hợp lệ.");
        }

        await Task.Delay(100);
        Console.WriteLine($"Ticket={msg.TicketId} | Location={msg.Location} | Bottles={msg.Bottles}");
        await ch.BasicAckAsync(ea.DeliveryTag, false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[REJECT requeue=false] {ex.Message}");
        await ch.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
    }
};

await ch.BasicConsumeAsync(queueName, autoAck: false, consumer);
Console.WriteLine($"Worker đang nghe '{queueName}'...");
await Task.Delay(Timeout.Infinite);

record WaterTicket(string? TicketId, string? Location, int Bottles);
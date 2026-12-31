using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "office.water";
var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false, arguments: null);
await channel.BasicQosAsync(0, 1, false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var raw = Encoding.UTF8.GetString(ea.Body.Span);
    try
    {
        var doc = JsonSerializer.Deserialize<WaterTicket>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (doc is null || string.IsNullOrWhiteSpace(doc.TicketCode) || string.IsNullOrWhiteSpace(doc.Destination) || doc.Quantity < 1)
            throw new JsonException("Du lieu khong hop le.");
        Console.WriteLine($"Phieu={doc.TicketCode} | DiaDiem={doc.Destination} | SoBinh={doc.Quantity}");
        await channel.BasicAckAsync(ea.DeliveryTag, false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"JSON loi ({ex.Message}) -> Nack requeue=false");
        await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
    }
};

await channel.BasicConsumeAsync(QueueName, autoAck: false, consumer);
Console.WriteLine("Worker dang cho phieu... Nhan Enter de thoat.");
Console.ReadLine();

sealed record WaterTicket(string TicketCode, string Destination, int Quantity);

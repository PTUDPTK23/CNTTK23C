using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "office.water";
var factory = new ConnectionFactory { HostName = "localhost" };

IConnection? connection = null;
while (connection is null)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Worker] Chua ket noi duoc RabbitMQ ({ex.Message}). Thu lai sau 2s...");
        await Task.Delay(2000);
    }
}

await using var _ = connection;
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    try
    {
        var ticket = JsonSerializer.Deserialize<WaterTicketMessage>(json);
        if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId))
        {
            throw new JsonException("Missing required ticket fields.");
        }

        Console.WriteLine($"[Ticket] {ticket.TicketId} | Dia diem: {ticket.Location} | So binh: {ticket.Bottles}");

        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"[Error] JSON sai cu phap (requeue=false): {ex.Message} | Raw: {json}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[Worker] Dang lang nghe queue '{QueueName}'...");
await Task.Delay(Timeout.Infinite);

public sealed record WaterTicketMessage(string TicketId, string Location, int Bottles);
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: "office.water",
    durable: true,
    exclusive: false,
    autoDelete: false);

var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
    try
    {
        var ticket = JsonSerializer.Deserialize<WaterTicket>(json, jsonOptions);
        if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId) || string.IsNullOrWhiteSpace(ticket.Location))
        {
            throw new JsonException("Missing required ticket fields.");
        }

        Console.WriteLine($"[office.water] TicketId: {ticket.TicketId}, Location: {ticket.Location}, Bottles: {ticket.Bottles}");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[office.water] Invalid JSON rejected: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: "office.water",
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker listening on office.water. Press Ctrl+C to exit.");
await Task.Delay(Timeout.Infinite);

record WaterTicket(string TicketId, string Location, int Bottles);
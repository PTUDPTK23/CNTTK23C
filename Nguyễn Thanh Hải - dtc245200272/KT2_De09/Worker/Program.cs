using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "exam.rooms";
var hostName = args.Length > 0 ? args[0] : "localhost";

var factory = new ConnectionFactory { HostName = hostName };

IConnection? connection = null;
while (connection is null)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
    }
    catch
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
    }
}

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
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var ticketCode = root.GetProperty("ticketCode").GetString();
        var roomCode = root.GetProperty("roomCode").GetString();
        var deskCount = root.GetProperty("deskCount").GetInt32();

        if (string.IsNullOrWhiteSpace(ticketCode) || string.IsNullOrWhiteSpace(roomCode) || deskCount < 1)
        {
            throw new JsonException("Invalid payload fields.");
        }

        Console.WriteLine($"Ticket={ticketCode} | Room={roomCode} | Desks={deskCount}");

        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"Invalid JSON: {ex.Message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

await Task.Delay(Timeout.Infinite);

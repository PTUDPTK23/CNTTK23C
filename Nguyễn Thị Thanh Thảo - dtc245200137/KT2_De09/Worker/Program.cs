using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "exam.rooms";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine($"[*] Worker dang lang nghe tren hang doi '{QueueName}'. Nhan Enter de thoat.");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (model, ea) =>
{
    var body = ea.Body.ToArray();
    var message = Encoding.UTF8.GetString(body);

    try
    {
        var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(message);
        if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId) || string.IsNullOrWhiteSpace(ticket.RoomCode))
        {
            throw new JsonException("Du lieu phieu khong hop le.");
        }

        Console.WriteLine($"[Da xu ly] Ma phieu: {ticket.TicketId} | Phong: {ticket.RoomCode} | So ban: {ticket.DeskCount}");
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[Loi JSON] Bo qua thong diep loi: {ex.Message} | Raw: {message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Loi he thong] {ex.Message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.ReadLine();

record ExamRoomTicket(
    [property: System.Text.Json.Serialization.JsonPropertyName("ticketId")] string TicketId,
    [property: System.Text.Json.Serialization.JsonPropertyName("roomCode")] string RoomCode,
    [property: System.Text.Json.Serialization.JsonPropertyName("deskCount")] int DeskCount
);
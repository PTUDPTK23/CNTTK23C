
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "exam.rooms";

var factory = new ConnectionFactory
{
    HostName = "localhost",
    Port = 5672
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(
    queue: queueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine("Exam Room Worker dang chay...");
Console.WriteLine("Dang cho phieu chuan bi phong thi...");

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (sender, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.ToArray());

        var message = JsonSerializer.Deserialize<ExamRoomMessage>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (message == null ||
            string.IsNullOrWhiteSpace(message.TicketId) ||
            string.IsNullOrWhiteSpace(message.RoomCode) ||
            message.DeskCount < 1)
        {
            throw new JsonException("Du lieu phieu khong hop le.");
        }
        Console.WriteLine(
            $"Da xu ly phieu: {message.TicketId} | " +
            $"Phong: {message.RoomCode} | " +
            $"So ban: {message.DeskCount}");
        await channel.BasicAckAsync(
            deliveryTag: ea.DeliveryTag,
            multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"JSON loi: {ex.Message}");
        await channel.BasicNackAsync(
            deliveryTag: ea.DeliveryTag,
            multiple: false,
            requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi xu ly: {ex.Message}");

        await channel.BasicNackAsync(
            deliveryTag: ea.DeliveryTag,
            multiple: false,
            requeue: true);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

await Task.Delay(Timeout.Infinite);

public class ExamRoomMessage
{
    public string TicketId { get; set; } = "";
    public string RoomCode { get; set; } = "";
    public int DeskCount { get; set; }
}


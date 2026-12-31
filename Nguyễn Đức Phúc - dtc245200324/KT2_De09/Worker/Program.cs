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

Console.WriteLine($"Worker dang cho phieu tren hang doi '{QueueName}'... Nhan Ctrl+C de thoat.");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    string json = Encoding.UTF8.GetString(ea.Body.ToArray());
    try
    {
        var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId) || string.IsNullOrWhiteSpace(ticket.RoomCode))
        {
            throw new JsonException("Thieu thong tin phieu hop le.");
        }

        Console.WriteLine($"[Phieu] Ma phieu: {ticket.TicketId} | Ma phong: {ticket.RoomCode} | So ban: {ticket.DeskCount}");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[Loi JSON] Bo qua thong diep sai cu phap: {ex.Message}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.Infinite, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Worker dang dung...");
}

record ExamRoomTicket(string TicketId, string RoomCode, int DeskCount);

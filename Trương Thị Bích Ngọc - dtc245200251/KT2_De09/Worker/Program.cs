using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "exam.rooms";

var factory = new ConnectionFactory { HostName = "localhost" };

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
    var raw = Encoding.UTF8.GetString(ea.Body.Span);
    try
    {
        var ticket = JsonSerializer.Deserialize<RoomTicketMessage>(
            raw,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (ticket is null
            || string.IsNullOrWhiteSpace(ticket.TicketId)
            || string.IsNullOrWhiteSpace(ticket.RoomCode)
            || ticket.DeskCount < 1)
        {
            throw new JsonException("Dữ liệu phiếu không hợp lệ.");
        }

        Console.WriteLine($"[TICKET] Mã phiếu: {ticket.TicketId} | Phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");

        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[ERROR] JSON lỗi hoặc không hợp lệ: {ex.Message} | Raw: {raw}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: queueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{queueName}'. Nhấn Ctrl+C để thoát.");
await Task.Delay(Timeout.Infinite);

internal sealed record RoomTicketMessage(string TicketId, string RoomCode, int DeskCount);
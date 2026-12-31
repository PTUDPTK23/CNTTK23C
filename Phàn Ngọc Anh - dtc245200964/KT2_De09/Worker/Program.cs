using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

const string RabbitMqHost = "localhost";
const string QueueName = "exam.rooms";

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

var factory = new ConnectionFactory { HostName = RabbitMqHost };

await using var connection = await factory.CreateConnectionAsync();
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
    var rawJson = Encoding.UTF8.GetString(ea.Body.Span);

    try
    {
        var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(rawJson, jsonOptions);
        if (ticket is null ||
            string.IsNullOrWhiteSpace(ticket.TicketId) ||
            string.IsNullOrWhiteSpace(ticket.RoomCode) ||
            ticket.DeskCount < 1)
        {
            Console.Error.WriteLine($"[TỪ CHỐI] Phiếu thiếu hoặc sai trường dữ liệu: {rawJson}");
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            return;
        }

        Console.WriteLine($"[PHIẾU] Mã phiếu: {ticket.TicketId} | Mã phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");

        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"[LỖI JSON] Sai cú pháp ({ex.Message}) | Dữ liệu: {rawJson}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[LỖI XỬ LÝ] {ex.Message}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

var exitTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    exitTcs.TrySetResult();
};

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}' trên {RabbitMqHost}. Nhấn Ctrl+C để dừng...");
await exitTcs.Task;

sealed record ExamRoomTicket(string TicketId, string RoomCode, int DeskCount);

using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

const string QueueName = "office.water";
const string RabbitHost = "localhost";

var factory = new ConnectionFactory { HostName = RabbitHost };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (sender, ea) =>
{
    var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

    try
    {
        var order = JsonSerializer.Deserialize<WaterOrderMessage>(
            rawJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (order is null || string.IsNullOrWhiteSpace(order.TicketId) || string.IsNullOrWhiteSpace(order.Location))
        {
            Console.WriteLine($"[Worker] JSON không đủ trường hợp lệ, từ chối thông điệp: {rawJson}");
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            return;
        }

        Console.WriteLine($"[Worker] Phiếu: {order.TicketId} | Địa điểm: {order.Location} | Số bình: {order.Quantity}");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[Worker] Lỗi JSON cú pháp ({ex.Message}), từ chối thông điệp với requeue=false: {rawJson}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[Worker] Đang lắng nghe hàng đợi '{QueueName}' (auto-ack tắt). Nhấn Ctrl+C để thoát.");

var tcs = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    tcs.TrySetResult();
};

await tcs.Task;

public sealed record WaterOrderMessage(string TicketId, string Location, int Quantity);

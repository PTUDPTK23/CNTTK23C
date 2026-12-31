using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

const string QueueName = "office.water";
var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

var factory = new ConnectionFactory
{
    HostName = "localhost"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var order = JsonSerializer.Deserialize<WaterOrderMessage>(ea.Body.Span, jsonOptions);
        if (order is null
            || string.IsNullOrWhiteSpace(order.OrderId)
            || string.IsNullOrWhiteSpace(order.DeliveryLocation)
            || order.Bottles < 1)
        {
            Console.Error.WriteLine($"[Lỗi JSON] Dữ liệu đơn hàng null hoặc thiếu thông tin hợp lệ (DeliveryTag={ea.DeliveryTag}).");
            await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        Console.WriteLine($"Mã phiếu: {order.OrderId} | Địa điểm giao: {order.DeliveryLocation} | Số bình: {order.Bottles}");

        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"[Lỗi JSON] Sai cú pháp JSON (DeliveryTag={ea.DeliveryTag}): {ex.Message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}'. Nhấn Enter để thoát...");
Console.ReadLine();

internal sealed class WaterOrderMessage
{
    public string? OrderId { get; set; }
    public string? DeliveryLocation { get; set; }
    public int Bottles { get; set; }
}

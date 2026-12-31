using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "office.water";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Khai báo hàng đợi để Worker có thể khởi động trước Server
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine($"[Worker] Đang chờ phiếu giao nước tại hàng đợi '{QueueName}'... Nhấn Enter để thoát.");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (sender, ea) =>
{
    var body = ea.Body.ToArray();
    var json = Encoding.UTF8.GetString(body);

    try
    {
        var order = JsonSerializer.Deserialize<WaterOrderMessage>(json);
        if (order is null || string.IsNullOrWhiteSpace(order.TicketId))
        {
            throw new JsonException("Dữ liệu JSON không hợp lệ hoặc thiếu TicketId.");
        }

        Console.WriteLine($"[Worker] Phiếu: {order.TicketId} | Địa điểm: {order.Location} | Số bình: {order.BottleCount}");

        // Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // Từ chối thông điệp sai cú pháp JSON với requeue=false
        Console.WriteLine($"[Worker] Lỗi JSON ({ex.Message}) -> Từ chối thông điệp: {json}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// Tắt auto-ack
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.ReadLine();

public record WaterOrderMessage(string TicketId, string Location, int BottleCount);
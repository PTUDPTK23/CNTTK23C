using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "office.water";
// Đổi "localhost" thành "192.168.119.128" nếu dùng máy ảo Ubuntu
const string RabbitHost = "192.168.119.128";

var factory = new ConnectionFactory
{
    HostName = RabbitHost
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// YC 7: Tự khai báo hàng đợi giống hệt Server để Worker có thể chạy trước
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
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());

    try
    {
        var order = JsonSerializer.Deserialize<WaterOrderMessage>(json);
        if (order is null || string.IsNullOrWhiteSpace(order.TicketId))
        {
            throw new JsonException("Thieu du lieu phieu giao nuoc.");
        }

        // YC 8: Ghi một dòng ra console gồm mã phiếu, địa điểm giao và số bình
        Console.WriteLine(
            $"[GIAO XONG] Ma phieu: {order.TicketId} | Dia diem: {order.Location} | So binh: {order.Quantity}");

        // YC 10: Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // YC 10: JSON sai cú pháp -> từ chối với requeue=false để tiếp tục nhận phiếu kế tiếp
        Console.WriteLine($"[LOI JSON] Bo qua thong diep hong: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// YC 10: Tắt auto-ack (autoAck: false)
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"[Worker] Dang lang nghe '{QueueName}' tai {RabbitHost}... Nhan Enter de thoat.");
Console.ReadLine();

public sealed record WaterOrderMessage(string TicketId, string Location, int Quantity);
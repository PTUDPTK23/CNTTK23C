using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = System.Text.Encoding.UTF8;

const string QueueName = "office.water";
var factory = new ConnectionFactory { HostName = "localhost" };

IConnection? connection = null;

// Câu 7: Worker chạy độc lập, có thể khởi động trước dịch vụ gRPC
while (connection is null)
{
    try
    {
        connection = await factory.CreateConnectionAsync();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Chưa kết nối được RabbitMQ ({ex.Message}). Thử lại sau 2 giây...");
        await Task.Delay(2000);
    }
}

await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Nhận tuần tự từng phiếu
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    var rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

    try
    {
        var ticket = JsonSerializer.Deserialize<WaterTicketDto>(
            rawJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketCode))
        {
            throw new JsonException("Dữ liệu phiếu rỗng hoặc thiếu mã phiếu.");
        }

        // Câu 8: Ghi một dòng ra console gồm mã phiếu, địa điểm giao và số bình
        Console.WriteLine($"[PHIẾU GIAO NƯỚC] Mã phiếu: {ticket.TicketCode} | Địa điểm: {ticket.Location} | Số bình: {ticket.Quantity}");

        // Câu 10: Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // Câu 10: JSON sai cú pháp -> từ chối với requeue = false để nhận phiếu kế tiếp
        Console.WriteLine($"[LỖI JSON] Bỏ qua thông điệp sai cú pháp ({ex.Message}): {rawJson}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[LỖI XỬ LÝ] {ex.Message}");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// Câu 10: Tắt auto-ack (autoAck: false)
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker đang lắng nghe hàng đợi 'office.water'... Nhấn Ctrl+C để thoát.");

var tcs = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    tcs.TrySetResult();
};
await tcs.Task;

await connection.CloseAsync();

public class WaterTicketDto
{
    public string TicketCode { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
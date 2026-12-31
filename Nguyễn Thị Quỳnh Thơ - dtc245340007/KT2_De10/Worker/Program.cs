using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "office.water";

Console.OutputEncoding = Encoding.UTF8;

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Yêu cầu 7: Tự khai báo hàng đợi để worker có thể khởi động trước dịch vụ gRPC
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
        var order = JsonSerializer.Deserialize<WaterOrderMessage>(json, jsonOptions);
        if (order is null ||
            string.IsNullOrWhiteSpace(order.TicketId) ||
            string.IsNullOrWhiteSpace(order.Location) ||
            order.Bottles < 1)
        {
            Console.Error.WriteLine($"[TỪ CHỐI] Dữ liệu phiếu không hợp lệ: {json}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        // Yêu cầu 8: Ghi một dòng ra console gồm mã phiếu, địa điểm giao và số bình
        Console.WriteLine($"Phiếu: {order.TicketId} | Địa điểm: {order.Location} | Số bình: {order.Bottles}");

        // Yêu cầu 10: Chỉ gửi ack sau khi ghi xong
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // Yêu cầu 10: Bắt lỗi JSON sai cú pháp và từ chối với requeue = false
        Console.Error.WriteLine($"[TỪ CHỐI] JSON sai cú pháp ({ex.Message}): {json}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[LỖI] Không thể xử lý thông điệp ({ex.Message}).");
        if (channel.IsOpen)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        }
    }
};

// Yêu cầu 10: Tắt auto-ack
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}'. Nhấn Ctrl+C để dừng...");

var stopSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stopSignal.TrySetResult();
};

await stopSignal.Task;

public sealed record WaterOrderMessage(string TicketId, string Location, int Bottles);

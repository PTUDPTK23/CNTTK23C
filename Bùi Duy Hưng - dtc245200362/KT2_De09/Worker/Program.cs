using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "exam.rooms";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Khai báo hàng đợi để worker có thể khởi động trước dịch vụ gRPC.
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (model, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());

    try
    {
        var message = JsonSerializer.Deserialize<ExamRoomMessage>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (message is null ||
            string.IsNullOrWhiteSpace(message.TicketId) ||
            string.IsNullOrWhiteSpace(message.RoomCode))
        {
            Console.WriteLine($"[BỎ QUA] Thông điệp JSON thiếu dữ liệu bắt buộc: {json}");
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            return;
        }

        Console.WriteLine($"[PHIẾU] Mã phiếu: {message.TicketId} | Phòng: {message.RoomCode} | Số bàn: {message.TableCount}");

        // Chỉ gửi ack sau khi ghi xong.
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[LỖI JSON] Sai cú pháp JSON ({ex.Message}). Từ chối thông điệp (requeue=false): {json}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}' trên localhost. Nhấn Ctrl+C để thoát.");

var tcs = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    tcs.TrySetResult();
};

await tcs.Task;

public sealed record ExamRoomMessage(string TicketId, string RoomCode, int TableCount);

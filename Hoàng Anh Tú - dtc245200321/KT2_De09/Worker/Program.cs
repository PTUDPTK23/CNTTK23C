using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "exam.rooms";

var factory = new ConnectionFactory { HostName = "localhost" };
using var connection = await factory.CreateConnectionAsync();
using var channel = await connection.CreateChannelAsync();

// Yêu cầu 7: Tự khai báo hàng đợi để Worker khởi động trước Server được
await channel.QueueDeclareAsync(
    queue: QueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine($"[*] Worker đang lắng nghe trên hàng đợi '{QueueName}'. Nhấn Enter để thoát.");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (model, ea) =>
{
    var body = ea.Body.ToArray();
    var jsonMessage = Encoding.UTF8.GetString(body);

    try
    {
        // Yêu cầu 8: Giải mã JSON
        var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(jsonMessage);
        if (ticket == null || string.IsNullOrWhiteSpace(ticket.TicketId))
        {
            throw new JsonException("Dữ liệu phiếu rỗng hoặc thiếu mã phiếu.");
        }

        Console.WriteLine($"[CHUẨN BỊ PHÒNG] Mã phiếu: {ticket.TicketId} | Phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");

        // Yêu cầu 10: Chỉ ack sau khi ghi xong
        await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"[Lỗi JSON] Sai cú pháp ({ex.Message}). Đã từ chối (requeue=false).");

        // Yêu cầu 10: Từ chối thông điệp lỗi với requeue=false
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Lỗi xử lý] {ex.Message}. Đã từ chối (requeue=false).");
        await channel.BasicNackAsync(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
    }
};

// Yêu cầu 10: Tắt auto-ack
await channel.BasicConsumeAsync(
    queue: QueueName,
    autoAck: false,
    consumer: consumer);

Console.ReadLine();

public class ExamRoomTicket
{
    public string TicketId { get; set; } = string.Empty;
    public string RoomCode { get; set; } = string.Empty;
    public int DeskCount { get; set; }
}
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

// Dữ liệu phiếu chuẩn bị phòng thi nhận từ RabbitMQ
public sealed class ExamRoomTicket
{
    [JsonPropertyName("ticketId")]
    public string TicketId { get; set; } = string.Empty;

    [JsonPropertyName("roomCode")]
    public string RoomCode { get; set; } = string.Empty;

    [JsonPropertyName("deskCount")]
    public int DeskCount { get; set; }
}

public sealed class ExamRoomWorker : BackgroundService
{
    private const string QueueName = "exam.rooms";
    private IConnection? _connection;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = "127.0.0.1"
        };

        // Thử kết nối lại nếu RabbitMQ chưa sẵn sàng khi Worker khởi động
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _connection = await factory.CreateConnectionAsync(stoppingToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
                break;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Chưa kết nối được RabbitMQ ({ex.Message}). Thử lại sau 2 giây...");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }

        if (_channel is null || stoppingToken.IsCancellationRequested)
        {
            return;
        }

        // Tự khai báo hàng đợi để Worker có thể chạy độc lập trước Server
        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        Console.WriteLine("===== WORKER CHUẨN BỊ PHÒNG THI =====");
        Console.WriteLine("Đã kết nối RabbitMQ.");
        Console.WriteLine($"Đang chờ phiếu từ hàng đợi {QueueName}...");

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var message = Encoding.UTF8.GetString(ea.Body.ToArray());

            try
            {
                var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(message);
                if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId))
                {
                    throw new JsonException("Dữ liệu JSON không chứa thông tin phiếu hợp lệ.");
                }

                Console.WriteLine(
                    $"[ĐÃ XỬ LÝ] Mã phiếu: {ticket.TicketId} | Phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");

                // Chỉ gửi ACK sau khi đã xử lý và in xong thông tin phiếu
                await _channel.BasicAckAsync(
                    deliveryTag: ea.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                // Từ chối thông điệp JSON lỗi và không đưa lại vào hàng đợi
                Console.WriteLine($"[LỖI JSON] Thông điệp không hợp lệ (Tag={ea.DeliveryTag}): {ex.Message}");
                await _channel.BasicRejectAsync(
                    deliveryTag: ea.DeliveryTag,
                    requeue: false,
                    cancellationToken: stoppingToken);
            }
        };

        await _channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken);
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync(cancellationToken);
            await _connection.DisposeAsync();
        }

        await base.StopAsync(cancellationToken);
    }
}

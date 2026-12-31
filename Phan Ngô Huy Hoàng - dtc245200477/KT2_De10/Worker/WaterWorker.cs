using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public sealed record WaterTicket(string TicketId, string Location, int Bottles);

public sealed class WaterWorker : BackgroundService
{
    public const string QueueName = "office.water";

    private static readonly Encoding StrictUtf8 = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Câu 7: Kết nối RabbitMQ và khai báo hàng đợi office.water (khởi động được trước Server)
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);


        // Câu 7 & Câu 10: Đăng ký consumer trên office.water và tắt auto-ack (autoAck: false)
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            await ProcessMessageAsync(channel, ea);
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"[Worker] Đang lắng nghe hàng đợi '{QueueName}' (autoAck=false)...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("[Worker] Đang dừng worker...");
        }
    }

    private static async Task ProcessMessageAsync(IChannel channel, BasicDeliverEventArgs ea)
    {
        try
        {
            // Câu 8: Giải mã nội dung JSON và ghi một dòng ra console gồm mã phiếu, địa điểm giao và số bình
            string json = StrictUtf8.GetString(ea.Body.ToArray());
            var ticket = JsonSerializer.Deserialize<WaterTicket>(json, JsonOptions);

            if (ticket is null ||
                string.IsNullOrWhiteSpace(ticket.TicketId) ||
                string.IsNullOrWhiteSpace(ticket.Location) ||
                ticket.Bottles < 1)
            {
                throw new JsonException("Thông điệp JSON thiếu thông tin hợp lệ của phiếu.");
            }

            Console.WriteLine($"[Worker] Mã phiếu: {ticket.TicketId} | Địa điểm giao: {ticket.Location} | Số bình: {ticket.Bottles}");


            // Câu 10: Với phiếu hợp lệ, chỉ gửi ack sau khi ghi xong
            if (channel.IsOpen)
            {
                await channel.BasicAckAsync(deliveryTag: ea.DeliveryTag, multiple: false);
            }
        }


        // Câu 10: Với JSON sai cú pháp, bắt lỗi và từ chối thông điệp với requeue=false để nhận tiếp phiếu kế
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException)
        {
            Console.WriteLine($"[Worker] Lỗi JSON sai cú pháp ({ex.Message}). Từ chối thông điệp (requeue=false).");
            if (channel.IsOpen)
            {
                await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Worker] Lỗi xử lý thông điệp ({ex.Message}). Từ chối thông điệp (requeue=false).");
            if (channel.IsOpen)
            {
                await channel.BasicRejectAsync(deliveryTag: ea.DeliveryTag, requeue: false);
            }
        }
    }
}

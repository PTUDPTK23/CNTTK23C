using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ExamRoom.Worker;

/// <summary>
/// Yêu cầu 7, 8, 10: consumer độc lập trên queue "exam.rooms", tắt auto-ack,
/// giải mã JSON, in log, ack sau khi in xong, nack(requeue: false) với JSON lỗi.
/// </summary>
public sealed class ExamRoomConsumer : BackgroundService
{
    public const string QueueName = "exam.rooms";
    public const string HostName = "localhost";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Lỗi kết nối (nếu có) được bắt để worker không sập.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Worker] Mất kết nối RabbitMQ: {ex.Message}. Thử lại sau 3 giây...");
                try { await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private static async Task ConsumeAsync(CancellationToken ct)
    {
        var factory = new ConnectionFactory { HostName = HostName };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        // Thuộc tính queue đồng nhất với Server: durable = true.
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.Span);
                var ticket = JsonSerializer.Deserialize<Ticket>(json, JsonOptions);

                // Kiểm tra định dạng / thiếu dữ liệu.
                if (ticket is null
                    || string.IsNullOrWhiteSpace(ticket.TicketId)
                    || string.IsNullOrWhiteSpace(ticket.RoomCode)
                    || ticket.DeskCount < 1)
                {
                    throw new JsonException("Thiếu dữ liệu bắt buộc hoặc số bàn không hợp lệ.");
                }

                // Yêu cầu 8: một dòng log gồm mã phiếu, mã phòng và số bàn.
                Console.WriteLine($"[Phiếu] Mã phiếu={ticket.TicketId} | Mã phòng={ticket.RoomCode} | Số bàn={ticket.DeskCount}");

                // Yêu cầu 10: chỉ ack sau khi giải mã và in xong.
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
            {
                // Yêu cầu 10: JSON sai cú pháp / sai định dạng -> cảnh báo và nack không requeue.
                Console.WriteLine($"[Cảnh báo] Thông điệp không hợp lệ, đã từ chối (requeue=false): {ex.Message}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Lỗi] Xử lý thông điệp thất bại: {ex.Message}");
                try { await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false); }
                catch { /* kênh đã đóng */ }
            }
        };

        // autoAck: false -> tự ack/nack trong consumer.
        await channel.BasicConsumeAsync(queue: QueueName, autoAck: false, consumer: consumer, cancellationToken: ct);
        Console.WriteLine($"[Worker] Đang lắng nghe hàng đợi '{QueueName}' trên {HostName}...");

        await Task.Delay(Timeout.Infinite, ct);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private sealed record Ticket(string? TicketId, string? RoomCode, int DeskCount);
}

using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public record ExamRoomTicket(string? TicketId, string? RoomCode, int DeskCount);

public class ExamRoomWorker : BackgroundService
{
    private const string QueueName = "exam.rooms";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Worker cũng khai báo hàng đợi (cùng tham số) nên khởi động trước dịch vụ được
        await channel.QueueDeclareAsync(
            queue: QueueName, durable: true, exclusive: false, autoDelete: false,
            arguments: null, cancellationToken: stoppingToken);

        // Mỗi lần chỉ nhận một phiếu chưa ack
        await channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(ea.Body.Span);

                // JSON đúng cú pháp nhưng thiếu dữ liệu cũng bị từ chối
                if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId)
                    || string.IsNullOrWhiteSpace(ticket.RoomCode) || ticket.DeskCount < 1)
                {
                    Console.WriteLine("Từ chối: phiếu thiếu hoặc sai dữ liệu.");
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
                    return;
                }

                Console.WriteLine(
                    $"Phiếu {ticket.TicketId}: phòng {ticket.RoomCode}, {ticket.DeskCount} bàn");

                // Chỉ ack SAU khi đã ghi xong
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"Từ chối: JSON sai cú pháp ({ex.Message})");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang chờ phiếu trên {QueueName}...");

        // Giữ kết nối và channel cho đến khi dừng worker
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

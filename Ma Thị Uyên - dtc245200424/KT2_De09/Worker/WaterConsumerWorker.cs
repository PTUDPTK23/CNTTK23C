using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace WaterDeliveryWorker;

/// <summary>
/// Worker lắng nghe hàng đợi office.water, in phiếu và ack thủ công.
/// </summary>
public sealed class WaterConsumerWorker : BackgroundService
{
    private const string QueueName = "office.water";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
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

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, args) => HandleMessageAsync(channel, args, stoppingToken);

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine("Worker đang chờ phiếu trên hàng đợi office.water...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dừng worker bình thường khi nhận tín hiệu hủy.
        }
    }

    private static async Task HandleMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs args,
        CancellationToken cancellationToken)
    {
        try
        {
            var json = Encoding.UTF8.GetString(args.Body.ToArray());
            var ticket = JsonSerializer.Deserialize<WaterTicket>(json, JsonOptions);

            if (ticket is null
                || string.IsNullOrWhiteSpace(ticket.TicketCode)
                || string.IsNullOrWhiteSpace(ticket.Location)
                || ticket.Bottles < 1)
            {
                throw new JsonException("Thiếu trường bắt buộc hoặc dữ liệu phiếu không hợp lệ.");
            }

            Console.WriteLine(
                $"Phiếu {ticket.TicketCode} | Địa điểm: {ticket.Location} | Số bình: {ticket.Bottles}");

            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[Lỗi] JSON không hợp lệ: {ex.Message} -> reject (requeue=false).");
            await channel.BasicRejectAsync(args.DeliveryTag, requeue: false, cancellationToken);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Lỗi] Không xử lý được phiếu: {ex.Message} -> reject (requeue=false).");
            await channel.BasicRejectAsync(args.DeliveryTag, requeue: false, cancellationToken);
        }
    }

    private sealed record WaterTicket(
        [property: JsonPropertyName("ticketCode")] string? TicketCode,
        [property: JsonPropertyName("location")] string? Location,
        [property: JsonPropertyName("bottles")] int Bottles);
}

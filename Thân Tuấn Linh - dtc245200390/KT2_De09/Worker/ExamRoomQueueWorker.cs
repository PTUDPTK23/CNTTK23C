using System.Text;
using System.Text.Json;
using ExamRoomWorker.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ExamRoomWorker;

/// <summary>
/// Worker độc lập: kết nối RabbitMQ, khai báo hàng đợi exam.rooms và nhận phiếu.
/// Có thể khởi động trước dịch vụ gRPC vì tự khai báo hàng đợi khi chạy.
/// autoAck = false: chỉ ack sau khi xử lý xong; JSON lỗi bị nack với requeue = false.
/// </summary>
public sealed class ExamRoomQueueWorker : BackgroundService
{
    public const string QueueName = "exam.rooms";

    private static readonly object ConsoleLock = new();

    private readonly ILogger<ExamRoomQueueWorker> _logger;
    private readonly string _hostName;

    public ExamRoomQueueWorker(ILogger<ExamRoomQueueWorker> logger, IConfiguration configuration)
    {
        _logger = logger;
        _hostName = configuration["RabbitMQ:HostName"]
            ?? Environment.GetEnvironmentVariable("RABBITMQ_HOST")
            ?? "localhost";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        await using var connection = await factory.CreateConnectionAsync("ExamRoomWorker", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Khai báo hàng đợi bền vững, cùng tham số với phía máy chủ.
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            await HandleMessageAsync(channel, ea, stoppingToken);
        };

        // Tắt auto-ack: worker tự gửi ack sau khi xử lý xong.
        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Log($"[Worker] Đang chờ phiếu trên hàng đợi '{QueueName}' tại {_hostName}...");
        Log("[Worker] Nhấn Ctrl+C để dừng.");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        var raw = Encoding.UTF8.GetString(ea.Body.Span);

        ExamRoomTicket? ticket;
        try
        {
            ticket = JsonSerializer.Deserialize<ExamRoomTicket>(raw);
        }
        catch (JsonException ex)
        {
            Log($"[Worker] JSON sai cú pháp -> nack, requeue=false. Lỗi: {ex.Message}");
            await SafeNackAsync(channel, ea.DeliveryTag, requeue: false);
            return;
        }

        if (ticket is null
            || string.IsNullOrWhiteSpace(ticket.TicketCode)
            || string.IsNullOrWhiteSpace(ticket.RoomCode)
            || ticket.TableCount < 1)
        {
            Log($"[Worker] Thông điệp thiếu dữ liệu -> nack, requeue=false. Nội dung: {raw}");
            await SafeNackAsync(channel, ea.DeliveryTag, requeue: false);
            return;
        }

        // Ghi một dòng ra console cho mỗi phiếu: mã phiếu, mã phòng và số bàn.
        Log($"[Worker] Mã phiếu={ticket.TicketCode} | Mã phòng={ticket.RoomCode} | Số bàn={ticket.TableCount}");

        // Chỉ ack sau khi đã ghi xong.
        try
        {
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log($"[Worker] Không gửi được ack cho phiếu {ticket.TicketCode}: {ex.Message}");
        }

        await Task.CompletedTask;
    }

    private async Task SafeNackAsync(IChannel channel, ulong deliveryTag, bool requeue)
    {
        try
        {
            await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: requeue, cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            Log($"[Worker] Không gửi được nack cho delivery tag {deliveryTag}: {ex.Message}");
        }
    }

    private static void Log(string line)
    {
        lock (ConsoleLock)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {line}");
        }
    }
}

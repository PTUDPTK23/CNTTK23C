using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public sealed record ExamRoomTicket(string TicketId, string RoomCode, int DeskCount);

public sealed class ExamRoomWorker : BackgroundService
{
    public const string QueueName = "exam.rooms";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IConfiguration _configuration;
    private readonly ILogger<ExamRoomWorker> _logger;

    public ExamRoomWorker(IConfiguration configuration, ILogger<ExamRoomWorker> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = _configuration["RabbitMQ:HostName"] ?? "localhost";
        var factory = new ConnectionFactory
        {
            HostName = hostName
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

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

                var disconnectedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) =>
                {
                    disconnectedTcs.TrySetResult();
                    return Task.CompletedTask;
                };

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    await HandleMessageAsync(channel, ea, stoppingToken);
                };

                await channel.BasicConsumeAsync(
                    queue: QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("Worker đang lắng nghe hàng đợi '{QueueName}' trên {HostName}...", QueueName, hostName);

                using var reg = stoppingToken.Register(() => disconnectedTcs.TrySetCanceled(stoppingToken));
                await disconnectedTcs.Task;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Chưa thể kết nối tới RabbitMQ ({Message}). Thử lại sau 2 giây...", ex.Message);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        try
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);
            var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(json, JsonOptions);

            if (ticket is null ||
                string.IsNullOrWhiteSpace(ticket.TicketId) ||
                string.IsNullOrWhiteSpace(ticket.RoomCode) ||
                ticket.DeskCount < 1)
            {
                throw new JsonException("Dữ liệu phiếu phòng thi không đầy đủ hoặc không hợp lệ.");
            }

            Console.WriteLine($"Phiếu: {ticket.TicketId} | Mã phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        }
        catch (JsonException ex)
        {
            _logger.LogError("Thông điệp JSON không hợp lệ ({Message}). Từ chối thông điệp với requeue=false.", ex.Message);
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Lỗi xử lý thông điệp. Từ chối thông điệp với requeue=false.");
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
        }
    }
}

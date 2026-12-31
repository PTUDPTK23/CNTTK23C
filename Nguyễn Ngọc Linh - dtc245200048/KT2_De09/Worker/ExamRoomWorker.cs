using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace ExamRoomService.Worker;

public sealed class ExamRoomWorker : BackgroundService
{
    public const string QueueName = "exam.rooms";

    private static readonly JsonSerializerOptions[] JsonOptions =
    [
        new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        },
        new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        }
    ];

    private readonly IConfiguration _configuration;
    private readonly ILogger<ExamRoomWorker> _logger;

    public ExamRoomWorker(IConfiguration configuration, ILogger<ExamRoomWorker> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _configuration["RabbitMQ:HostName"] ?? "localhost",
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        // Worker co the khoi dong truoc dich vu gRPC. No chi can RabbitMQ dang chay;
        // neu broker chua san sang thi thu lai cho den khi ket noi duoc.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation("Dang ket noi RabbitMQ tai {HostName}...", factory.HostName);

                await using var connection = await factory.CreateConnectionAsync("ExamRoomWorker", stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                // Cung ten va cung tham so voi phia may chu de tranh PRECONDITION_FAILED.
                await channel.QueueDeclareAsync(
                    queue: QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, ea) => HandleMessageAsync(channel, ea, stoppingToken);

                // Tat auto-ack: chi xac nhan sau khi da ghi xong, hoac nack voi requeue=false neu JSON loi.
                await channel.BasicConsumeAsync(
                    queue: QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation("Worker dang cho phieu tren hang doi {Queue}...", QueueName);

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Mat ket noi RabbitMQ; se thu lai sau 3 giay.");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        CancellationToken stoppingToken)
    {
        try
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var ticket = DeserializeTicket(json);

            // Ghi xong dong phieu ra console roi moi ack thong diep.
            Console.WriteLine(
                $"[TICKET] TicketId={ticket.TicketId} | RoomCode={ticket.RoomCode} | DeskCount={ticket.DeskCount}");
            Console.Out.Flush();

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                cancellationToken: stoppingToken);
        }
        catch (JsonException ex)
        {
            // JSON sai cu phap / thieu du lieu: tu choi va khong dua lai vao hang doi.
            Console.Error.WriteLine(
                $"[INVALID] Tu choi thong diep JSON khong hop le (requeue=false): {ex.Message}");
            await TryNackAsync(channel, eventArgs.DeliveryTag, stoppingToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Xu ly thong diep that bai; tu choi voi requeue=false.");
            await TryNackAsync(channel, eventArgs.DeliveryTag, stoppingToken);
        }
    }

    private static ExamRoomTicketMessage DeserializeTicket(string json)
    {
        JsonException? lastError = null;

        // Ho tro ca camelCase/PascalCase (vd ticketId) va snake_case (vd ticket_id).
        foreach (var options in JsonOptions)
        {
            try
            {
                var ticket = JsonSerializer.Deserialize<ExamRoomTicketMessage>(json, options);
                if (ticket is not null
                    && !string.IsNullOrWhiteSpace(ticket.TicketId)
                    && !string.IsNullOrWhiteSpace(ticket.RoomCode)
                    && ticket.DeskCount >= 1)
                {
                    return ticket;
                }
            }
            catch (JsonException ex)
            {
                lastError = ex;
            }
        }

        throw lastError ?? new JsonException(
            "Thong diep JSON khong chua du TicketId, RoomCode va DeskCount hop le.");
    }

    private static async Task TryNackAsync(
        IChannel channel,
        ulong deliveryTag,
        CancellationToken stoppingToken)
    {
        try
        {
            await channel.BasicNackAsync(
                deliveryTag: deliveryTag,
                multiple: false,
                requeue: false,
                cancellationToken: stoppingToken);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[INVALID] Khong the nack thong diep: {ex.Message}");
        }
    }
}

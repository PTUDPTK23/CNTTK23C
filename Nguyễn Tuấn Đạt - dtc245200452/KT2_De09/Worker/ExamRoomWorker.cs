using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public sealed record ExamRoomTicketMessage(string TicketId, string RoomCode, int DeskCount);

public sealed class ExamRoomWorker(
    IConfiguration configuration,
    ILogger<ExamRoomWorker> logger) : BackgroundService
{
    public const string QueueName = "exam.rooms";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private IConnection? _connection;
    private IChannel? _channel;
    private string? _consumerTag;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        var factory = new ConnectionFactory
        {
            HostName = hostName
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _connection = await factory.CreateConnectionAsync(stoppingToken);
                _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
                break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Chưa kết nối được RabbitMQ ({Host}), thử lại sau 2 giây...", hostName);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }

        if (_channel is null || stoppingToken.IsCancellationRequested)
        {
            return;
        }

        await _channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            await ProcessMessageAsync(
                ea.Body,
                () => _channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: CancellationToken.None).AsTask(),
                requeue => _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: requeue, cancellationToken: CancellationToken.None).AsTask(),
                logger);
        };

        _consumerTag = await _channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("Worker đang lắng nghe hàng đợi '{Queue}' tại RabbitMQ ({Host})...", QueueName, hostName);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public static async Task ProcessMessageAsync(
        ReadOnlyMemory<byte> body,
        Func<Task> ackAsync,
        Func<bool, Task> nackAsync,
        ILogger logger,
        TextWriter? output = null)
    {
        var rawBody = Encoding.UTF8.GetString(body.Span);
        output ??= Console.Out;

        try
        {
            var ticket = JsonSerializer.Deserialize<ExamRoomTicketMessage>(rawBody, JsonOptions);

            if (ticket is null ||
                string.IsNullOrWhiteSpace(ticket.TicketId) ||
                string.IsNullOrWhiteSpace(ticket.RoomCode) ||
                ticket.DeskCount < 1)
            {
                logger.LogWarning("Thông điệp thiếu hoặc sai dữ liệu, từ chối (requeue=false): {Payload}", rawBody);
                await nackAsync(false);
                return;
            }

            await output.WriteLineAsync($"Mã phiếu: {ticket.TicketId} | Mã phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");

            await ackAsync();
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "JSON sai cú pháp, từ chối thông điệp (requeue=false): {Payload}", rawBody);
            await nackAsync(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi hệ thống tạm thời khi xử lý thông điệp, đẩy lại hàng đợi (requeue=true).");
            await nackAsync(true);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true } && !string.IsNullOrEmpty(_consumerTag))
        {
            try
            {
                await _channel.BasicCancelAsync(_consumerTag, cancellationToken: cancellationToken);
            }
            catch (Exception)
            {
            }
        }

        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        await base.StopAsync(cancellationToken);
    }
}

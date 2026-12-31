// [THÊM MỚI - Yêu cầu 7, 8, 10] Worker độc lập lắng nghe queue exam.rooms, giải mã JSON, ack thủ công và từ chối tin lỗi.
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

// [THÊM MỚI - Hỗ trợ cấu hình] Đọc mục "RabbitMQ" từ appsettings.json (mặc định localhost:5672, queue exam.rooms).
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMQ";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string QueueName { get; set; } = "exam.rooms";
}

// [Yêu cầu 7] Dịch vụ chạy nền độc lập, tự kết nối RabbitMQ và lắng nghe exam.rooms.
public sealed class ExamRoomWorker : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly RabbitMqOptions _options;
    private readonly ILogger<ExamRoomWorker> _logger;

    public ExamRoomWorker(RabbitMqOptions options, ILogger<ExamRoomWorker> logger)
    {
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        };

        // [Yêu cầu 7] Vòng lặp tự kết nối lại mỗi 2 giây nếu RabbitMQ chưa sẵn sàng hoặc bị ngắt.
        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection? connection = null;
            IChannel? channel = null;

            try
            {
                connection = await factory.CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                // [Yêu cầu 7] Tự khai báo hàng đợi exam.rooms (cùng durable=true với Server) để chạy trước gRPC Server được.
                await channel.QueueDeclareAsync(
                    queue: _options.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                // [Yêu cầu 10] Nhận từng thông điệp một để kiểm soát ack thủ công chính xác.
                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var disconnectedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                connection.ConnectionShutdownAsync += (_, _) =>
                {
                    disconnectedTcs.TrySetResult();
                    return Task.CompletedTask;
                };

                channel.ChannelShutdownAsync += (_, _) =>
                {
                    disconnectedTcs.TrySetResult();
                    return Task.CompletedTask;
                };

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    await HandleMessageAsync(channel, ea);
                };

                // [Yêu cầu 7 & 10] Đăng ký consumer trên exam.rooms và tắt auto-ack (autoAck: false).
                await channel.BasicConsumeAsync(
                    queue: _options.QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                Console.WriteLine($"Worker đã sẵn sàng, đang lắng nghe hàng đợi '{_options.QueueName}'...");

                using var registration = stoppingToken.Register(() => disconnectedTcs.TrySetResult());
                await disconnectedTcs.Task;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "Chưa thể kết nối/giữ kết nối tới RabbitMQ ({Message}). Thử lại sau 2 giây...",
                    ex.Message);

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            finally
            {
                if (channel is not null)
                {
                    await channel.DisposeAsync();
                }

                if (connection is not null)
                {
                    await connection.DisposeAsync();
                }
            }
        }
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs ea)
    {
        var bodyText = Encoding.UTF8.GetString(ea.Body.Span);
        ExamRoomTicketMessage? message;

        // [Yêu cầu 8 & 10] Giải mã JSON; nếu sai cú pháp thì bắt lỗi và từ chối với requeue=false.
        try
        {
            message = JsonSerializer.Deserialize<ExamRoomTicketMessage>(bodyText, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogError(
                ex,
                "JSON sai cú pháp (deliveryTag={DeliveryTag}). Từ chối thông điệp với requeue=false.",
                ea.DeliveryTag);
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: CancellationToken.None);
            return;
        }

        // [Yêu cầu 10] Nếu JSON hợp cú pháp nhưng thiếu trường bắt buộc hoặc số bàn < 1 thì cũng từ chối requeue=false.
        if (message is null
            || string.IsNullOrWhiteSpace(message.TicketId)
            || string.IsNullOrWhiteSpace(message.RoomCode)
            || message.DeskCount < 1)
        {
            _logger.LogError(
                "Nội dung phiếu không hợp lệ (deliveryTag={DeliveryTag}): {Body}. Từ chối với requeue=false.",
                ea.DeliveryTag,
                bodyText);
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: CancellationToken.None);
            return;
        }

        try
        {
            // [Yêu cầu 8] Ghi đúng một dòng ra console gồm mã phiếu, mã phòng và số bàn.
            Console.WriteLine($"Phiếu: {message.TicketId} | Phòng: {message.RoomCode} | Số bàn: {message.DeskCount}");
            // [Yêu cầu 10] Chỉ gửi ack sau khi đã ghi xong thông điệp ra console.
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Lỗi khi xử lý phiếu {TicketId} (deliveryTag={DeliveryTag}). Từ chối với requeue=false.",
                message.TicketId,
                ea.DeliveryTag);
            await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: CancellationToken.None);
        }
    }
}

// [THÊM MỚI - Yêu cầu 6] Bộ gửi thông điệp JSON lên hàng đợi exam.rooms qua RabbitMQ.
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using Server.Models;

namespace Server.Services;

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

public interface IExamRoomPublisher
{
    Task PublishAsync(ExamRoomTicketMessage message, CancellationToken cancellationToken);
}

public sealed class RabbitMqPublisher : IExamRoomPublisher, IAsyncDisposable
{
    private readonly RabbitMqOptions _options;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqPublisher(RabbitMqOptions options)
    {
        _options = options;
    }

    public async Task PublishAsync(ExamRoomTicketMessage message, CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);

        // [Yêu cầu 6] Bật publisher confirmations để chờ RabbitMQ xác nhận nhận tin thành công.
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await connection.CreateChannelAsync(channelOptions, cancellationToken);

        // [Yêu cầu 6] Khai báo hàng đợi exam.rooms (cùng thuộc tính durable=true với Worker để không xung đột).
        await channel.QueueDeclareAsync(
            queue: _options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        // [Yêu cầu 5] Tuần tự hóa đối tượng phiếu sang JSON UTF-8.
        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = message.TicketId
        };

        // [Yêu cầu 6] Gửi qua default exchange ("") với routingKey là tên queue exam.rooms và chờ gửi xong.
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: _options.QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    // Quản lý kết nối RabbitMQ dùng chung, tự tạo lại nếu kết nối bị đóng.
    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
            };

            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        _connectionLock.Dispose();
    }
}

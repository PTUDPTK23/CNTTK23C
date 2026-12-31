using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Test02Starter.Contracts;

namespace Server.Services;

public sealed record WaterOrderMessage(string TicketId, string Location, int Bottles);

public sealed class WaterService : WaterOrderService.WaterOrderServiceBase
{
    public const string QueueName = "office.water";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RabbitMqPublisher _publisher;

    public WaterService(RabbitMqPublisher publisher)
    {
        _publisher = publisher;
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu đầu vào trước khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Địa điểm giao không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.Bottles < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bình phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu mới và tạo thông điệp JSON
        var ticketId = $"W-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var message = new WaterOrderMessage(ticketId, request.Location.Trim(), request.Bottles);
        var json = JsonSerializer.Serialize(message, JsonOptions);
        var body = Encoding.UTF8.GetBytes(json);

        // Yêu cầu 6: Khai báo hàng đợi office.water và gửi qua default exchange
        // Chỉ trả phản hồi thành công sau khi thao tác gửi hoàn tất
        try
        {
            await _publisher.PublishAsync(QueueName, body, context.CancellationToken);
        }
        catch (Exception ex) when (ex is BrokerUnreachableException or AlreadyClosedException or IOException or TimeoutException)
        {
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi phiếu vào RabbitMQ: {ex.Message}"));
        }

        return new WaterReply { TicketId = ticketId };
    }
}

public sealed class RabbitMqPublisher : IAsyncDisposable
{
    private readonly ConnectionFactory _factory;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqPublisher(string hostName = "localhost")
    {
        _factory = new ConnectionFactory { HostName = hostName };
    }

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
            }

            _connection = await _factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async Task PublishAsync(string queueName, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: queueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _connectionLock.Dispose();
    }
}

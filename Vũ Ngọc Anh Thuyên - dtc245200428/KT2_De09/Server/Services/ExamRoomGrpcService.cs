using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExamRoom.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

// Dữ liệu phiếu chuẩn bị phòng thi gửi qua RabbitMQ
public sealed class ExamRoomTicketMessage
{
    [JsonPropertyName("ticketId")]
    public string TicketId { get; set; } = string.Empty;

    [JsonPropertyName("roomCode")]
    public string RoomCode { get; set; } = string.Empty;

    [JsonPropertyName("deskCount")]
    public int DeskCount { get; set; }
}

public sealed class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private const string QueueName = "exam.rooms";
    private readonly ILogger<ExamRoomGrpcService> _logger;

    public ExamRoomGrpcService(ILogger<ExamRoomGrpcService> logger)
    {
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        // Kiểm tra dữ liệu đầu vào trước khi gửi thông điệp vào hàng đợi
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Mã phòng không được để trống."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        // Sinh mã phiếu duy nhất và đóng gói JSON UTF-8
        var ticketId = Guid.NewGuid().ToString();
        var roomCode = request.RoomCode.Trim();
        var ticket = new ExamRoomTicketMessage
        {
            TicketId = ticketId,
            RoomCode = roomCode,
            DeskCount = request.DeskCount
        };

        var json = JsonSerializer.Serialize(ticket);
        var body = Encoding.UTF8.GetBytes(json);

        try
        {
            // Dùng 127.0.0.1 để tránh trễ phân giải DNS localhost trên Windows
            var factory = new ConnectionFactory
            {
                HostName = "127.0.0.1"
            };

            await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);

            // Bật publisher confirms để xác nhận RabbitMQ đã nhận thông điệp trước khi trả về Client
            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);

            await using var channel = await connection.CreateChannelAsync(channelOptions, context.CancellationToken);

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: context.CancellationToken);

            var properties = new BasicProperties
            {
                Persistent = true,
                ContentType = "application/json"
            };

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: QueueName,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: context.CancellationToken);

            _logger.LogInformation(
                "Đã gửi phiếu {TicketId} cho phòng {RoomCode} ({DeskCount} bàn) vào {QueueName}.",
                ticketId, roomCode, request.DeskCount, QueueName);
        }
        catch (OperationCanceledException)
        {
            throw new RpcException(
                new Status(StatusCode.DeadlineExceeded, "Yêu cầu bị hủy hoặc vượt quá thời gian chờ."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi thông điệp tới RabbitMQ.");
            throw new RpcException(
                new Status(StatusCode.Unavailable, $"Không thể gửi thông điệp tới RabbitMQ: {ex.Message}"));
        }

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}

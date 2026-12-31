using System.Text;
using System.Text.Json;
using ExamRoomContract;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public sealed record ExamRoomTicketMessage(string TicketId, string RoomCode, int DeskCount);

public class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private const string QueueName = "exam.rooms";
    private readonly IConnectionFactory _connectionFactory;
    private readonly ILogger<ExamRoomGrpcService> _logger;

    public ExamRoomGrpcService(IConnectionFactory connectionFactory, ILogger<ExamRoomGrpcService> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã phòng thi không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        string roomCode = request.RoomCode.Trim();
        string ticketId = $"PH-{Guid.NewGuid():N}"[..11].ToUpperInvariant();

        var payload = new ExamRoomTicketMessage(ticketId, roomCode, request.DeskCount);
        byte[] body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        await using IConnection connection = await _connectionFactory.CreateConnectionAsync(context.CancellationToken);
        await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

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
            exchange: "",
            routingKey: QueueName,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        _logger.LogInformation(
            "Đã gửi phiếu {TicketId} cho phòng {RoomCode} ({DeskCount} bàn) vào hàng đợi {QueueName}.",
            ticketId, roomCode, request.DeskCount, QueueName);

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}

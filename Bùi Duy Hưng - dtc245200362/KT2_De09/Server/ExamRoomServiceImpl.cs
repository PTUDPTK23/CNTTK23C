using System.Text;
using System.Text.Json;
using ExamRooms.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server;

public sealed class ExamRoomServiceImpl : ExamRoomService.ExamRoomServiceBase
{
    public const string QueueName = "exam.rooms";
    private readonly ILogger<ExamRoomServiceImpl> _logger;

    public ExamRoomServiceImpl(ILogger<ExamRoomServiceImpl> logger)
    {
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã phòng không được để trống."));
        }

        if (request.TableCount < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        var roomCode = request.RoomCode.Trim();
        var ticketId = $"EXR-{Guid.NewGuid():N}";

        var payload = new
        {
            ticketId,
            roomCode,
            tableCount = request.TableCount
        };

        var json = JsonSerializer.Serialize(payload);
        var body = Encoding.UTF8.GetBytes(json);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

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

        _logger.LogInformation("Đã gửi phiếu {TicketId} cho phòng {RoomCode} ({TableCount} bàn) vào hàng đợi {Queue}.",
            ticketId, roomCode, request.TableCount, QueueName);

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}

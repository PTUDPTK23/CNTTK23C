using System.Text;
using System.Text.Json;
using ExamRoom.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public sealed class ExamRoomService : ExamRoomPreparer.ExamRoomPreparerBase
{
    private const string QueueName = "exam.rooms";
    private readonly ILogger<ExamRoomService> _logger;
    private readonly IConfiguration _configuration;

    public ExamRoomService(ILogger<ExamRoomService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã phòng không được trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bàn phải lớn hơn hoặc bằng 1."));
        }


        var ticketCode = $"TKT-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
        var roomCode = request.RoomCode.Trim();

        var payload = new
        {
            ticketCode,
            roomCode,
            deskCount = request.DeskCount
        };
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        var hostName = _configuration["RabbitMQ:HostName"] ?? "localhost";
        var factory = new ConnectionFactory { HostName = hostName };

        await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: context.CancellationToken);

        _logger.LogInformation("Đã gửi {TicketCode} cho {RoomCode} ({DeskCount} bàn)",
            ticketCode, roomCode, request.DeskCount);

        return new PrepareExamRoomReply
        {
            TicketCode = ticketCode
        };
    }
}


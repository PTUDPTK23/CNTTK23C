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

    public ExamRoomService(ILogger<ExamRoomService> logger)
    {
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode) || request.DeskCount < 1)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Mã phòng không được trống và số bàn phải >= 1."));
        }

        // Tạm thời dùng để test deadline 3 giây (DeadlineExceeded) — xóa trước khi nộp bài
      

        var ticketId = $"PKT-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var payload = new RoomTicketPayload(
            TicketId: ticketId,
            RoomCode: request.RoomCode.Trim(),
            DeskCount: request.DeskCount);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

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

        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: true,
            basicProperties: props,
            body: body,
            cancellationToken: context.CancellationToken);

        _logger.LogInformation("Đã gửi phiếu {TicketId} cho phòng {RoomCode} ({DeskCount} bàn).",
            payload.TicketId, payload.RoomCode, payload.DeskCount);

        return new PrepareExamRoomReply { TicketId = ticketId };
    }

    private sealed record RoomTicketPayload(string TicketId, string RoomCode, int DeskCount);
}
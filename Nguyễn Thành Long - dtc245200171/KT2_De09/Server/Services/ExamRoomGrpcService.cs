using ExamRoomContract;
using Grpc.Core;
using Server.Models;

namespace Server.Services;

public sealed class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private readonly RabbitMqPublisher _publisher;
    private readonly ILogger<ExamRoomGrpcService> _logger;

    public ExamRoomGrpcService(RabbitMqPublisher publisher, ILogger<ExamRoomGrpcService> logger)
    {
        _publisher = publisher;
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
                "Mã phòng không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        var roomCode = request.RoomCode.Trim();
        var ticketId = $"PT-{Guid.NewGuid():N}"[..11].ToUpperInvariant();
        var ticket = new ExamRoomTicket(ticketId, roomCode, request.DeskCount);

        try
        {
            await _publisher.PublishTicketAsync(ticket, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(
                StatusCode.DeadlineExceeded,
                "Yêu cầu đã hết hạn hoặc bị hủy trước khi gửi xong thông điệp."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không thể gửi phiếu {TicketId} lên RabbitMQ.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi phiếu lên RabbitMQ: {ex.Message}"));
        }

        _logger.LogInformation(
            "Đã phát hành phiếu {TicketId} cho phòng {RoomCode} ({DeskCount} bàn).",
            ticket.TicketId,
            ticket.RoomCode,
            ticket.DeskCount);

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}

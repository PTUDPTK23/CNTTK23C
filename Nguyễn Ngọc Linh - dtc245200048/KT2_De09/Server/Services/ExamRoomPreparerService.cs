using ExamRoomService.Messages;
using ExamRoomService.Protos;
using Grpc.Core;

namespace ExamRoomService.Services;

public sealed class ExamRoomPreparerService : ExamRoomPreparer.ExamRoomPreparerBase
{
    private readonly ExamRoomTicketPublisher _publisher;
    private readonly ILogger<ExamRoomPreparerService> _logger;

    public ExamRoomPreparerService(
        ExamRoomTicketPublisher publisher,
        ILogger<ExamRoomPreparerService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        // Kiem tra du lieu truoc khi tao phieu va truoc khi gui thong diep len RabbitMQ.
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Ma phong khong duoc trong hoac chi gom khoang trang."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "So ban phai lon hon hoac bang 1."));
        }

        var ticket = new ExamRoomTicketMessage(
            TicketId: Guid.NewGuid().ToString("N"),
            RoomCode: request.RoomCode,
            DeskCount: request.DeskCount);

        try
        {
            // Cho den khi publish duoc broker xac nhan (publisher confirm) moi tra thanh cong.
            await _publisher.PublishAsync(ticket, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Yeu cau da bi huy."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Khong the gui phieu {TicketId} len RabbitMQ.", ticket.TicketId);
            throw new RpcException(new Status(
                StatusCode.Internal,
                "Khong the gui phieu den hang doi. Vui long thu lai."));
        }

        _logger.LogInformation(
            "Da gui phieu {TicketId} cho phong {RoomCode} ({DeskCount} ban).",
            ticket.TicketId,
            ticket.RoomCode,
            ticket.DeskCount);

        return new PrepareExamRoomReply { TicketId = ticket.TicketId };
    }
}

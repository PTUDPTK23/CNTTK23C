using ExamRoom.Contracts;
using Grpc.Core;

namespace Server.Services;

public sealed class ExamRoomGrpcService(
    IExamRoomPublisher publisher,
    ILogger<ExamRoomGrpcService> logger)
    : ExamRoomService.ExamRoomServiceBase
{
    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode) || request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã phòng không được trống và số bàn phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = $"PH-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var roomCode = request.RoomCode.Trim();
        var message = new ExamRoomMessage(ticketId, roomCode, request.DeskCount);

        try
        {
            await publisher.PublishAsync(message, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(
                StatusCode.Cancelled,
                "Yêu cầu chuẩn bị phòng thi đã bị hủy hoặc hết thời gian chờ."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không thể gửi thông điệp tới RabbitMQ cho phòng {RoomCode}.", roomCode);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                "Hệ thống hàng đợi RabbitMQ hiện không khả dụng."));
        }

        logger.LogInformation(
            "Đã gửi phiếu {TicketId} cho phòng {RoomCode} ({DeskCount} bàn) tới hàng đợi {Queue}.",
            ticketId,
            roomCode,
            request.DeskCount,
            RabbitMqExamRoomPublisher.QueueName);

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}

// [THÊM MỚI - Yêu cầu 2, 4, 5, 6] Cài đặt dịch vụ gRPC PrepareExamRoom.
using ExamRoom.Grpc;
using Grpc.Core;
using RabbitMQ.Client.Exceptions;
using Server.Models;

namespace Server.Services;

// [Yêu cầu 2] Kế thừa lớp cơ sở được sinh tự động từ exam_room.proto.
public sealed class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private readonly IExamRoomPublisher _publisher;
    private readonly ILogger<ExamRoomGrpcService> _logger;

    public ExamRoomGrpcService(IExamRoomPublisher publisher, ILogger<ExamRoomGrpcService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        // [Yêu cầu 4] Từ chối sớm bằng InvalidArgument nếu mã phòng rỗng/chỉ khoảng trắng (trước khi gửi RabbitMQ).
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã phòng không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        // [Yêu cầu 4] Từ chối sớm bằng InvalidArgument nếu số bàn < 1 (trước khi gửi RabbitMQ).
        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        // [Yêu cầu 5] Sinh mã phiếu mới và tạo bản tin JSON gồm mã phiếu, mã phòng và số bàn.
        var ticketId = $"PT-{Guid.NewGuid():N}";
        var message = new ExamRoomTicketMessage(
            TicketId: ticketId,
            RoomCode: request.RoomCode.Trim(),
            DeskCount: request.DeskCount);

        // [Yêu cầu 6] Chờ gửi lên RabbitMQ hoàn tất rồi mới trả phản hồi thành công về Client.
        try
        {
            await _publisher.PublishAsync(message, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Yêu cầu đã bị hủy hoặc hết thời gian chờ."));
        }
        catch (Exception ex) when (ex is BrokerUnreachableException or RabbitMQClientException or TimeoutException)
        {
            _logger.LogError(ex, "Không thể gửi phiếu {TicketId} tới RabbitMQ.", ticketId);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi phiếu tới hàng đợi RabbitMQ: {ex.Message}"));
        }

        _logger.LogInformation(
            "Đã gửi phiếu {TicketId} cho phòng {RoomCode} ({DeskCount} bàn).",
            message.TicketId,
            message.RoomCode,
            message.DeskCount);

        // [Yêu cầu 5 & 6] Trả lại đúng ticketId đã gửi sang RabbitMQ sau khi thao tác gửi hoàn tất.
        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}

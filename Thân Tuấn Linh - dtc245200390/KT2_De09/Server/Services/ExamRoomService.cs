using ExamRoomContract;
using ExamRoomServer.Contracts;
using ExamRoomServer.Messaging;
using Grpc.Core;

namespace ExamRoomServer.Services;

/// <summary>
/// Lớp dịch vụ kế thừa lớp cơ sở ExamRoom.ExamRoomBase do Grpc.Tools sinh từ exam_room.proto.
/// </summary>
public sealed class ExamRoomService : ExamRoom.ExamRoomBase
{
    private readonly ExamRoomPublisher _publisher;
    private readonly ILogger<ExamRoomService> _logger;

    public ExamRoomService(ExamRoomPublisher publisher, ILogger<ExamRoomService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        // Kiểm tra dữ liệu trước khi sinh phiếu và gửi thông điệp.
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã phòng không được để trống."));
        }

        if (request.TableCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        var ticketCode = $"EXAM-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..32];
        var ticket = new ExamRoomTicket(ticketCode, request.RoomCode.Trim(), request.TableCount);

        try
        {
            // Chỉ trả phản hồi thành công sau khi thao tác gửi hoàn tất.
            await _publisher.PublishTicketAsync(ticket, context.CancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (RpcException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không gửi được phiếu {TicketCode} vào RabbitMQ.", ticket.TicketCode);
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không gửi được phiếu tới RabbitMQ: {ex.Message}"));
        }

        return new PrepareExamRoomReply { TicketCode = ticketCode };
    }
}

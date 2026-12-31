using System.Text.Json;
using ExamRoom.Contracts;
using Grpc.Core;

namespace ExamRoom.Server.Services;

/// <summary>
/// Dịch vụ gRPC kế thừa lớp cơ sở ExamRoomService.ExamRoomServiceBase (Yêu cầu 2).
/// </summary>
public sealed class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private readonly RabbitPublisher _publisher;
    private readonly ILogger<ExamRoomGrpcService> _logger;

    public ExamRoomGrpcService(RabbitPublisher publisher, ILogger<ExamRoomGrpcService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: kiểm tra dữ liệu trước khi gửi bất kỳ thông điệp nào lên RabbitMQ.
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã phòng không được để trống."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: sinh mã phiếu mới và tạo JSON gồm đúng 3 thông tin.
        var ticketId = Guid.NewGuid().ToString();
        var payload = new ExamRoomTicket(ticketId, request.RoomCode, request.DeskCount);
        var json = JsonSerializer.Serialize(payload);

        // Yêu cầu 6: chỉ trả phản hồi sau khi publish hoàn tất.
        await _publisher.PublishAsync(json, context.CancellationToken);

        _logger.LogInformation("Đã gửi phiếu {TicketId} vào hàng đợi {Queue}.", ticketId, RabbitPublisher.QueueName);

        return new PrepareExamRoomReply { TicketId = ticketId };
    }
}

/// <summary>Thông điệp JSON trao đổi giữa Server và Worker.</summary>
public sealed record ExamRoomTicket(string TicketId, string RoomCode, int DeskCount);

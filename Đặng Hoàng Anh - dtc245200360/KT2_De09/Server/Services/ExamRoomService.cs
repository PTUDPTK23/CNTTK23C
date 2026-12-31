using System.Text.Json;
using Exam.Contracts;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public class ExamRoomService : ExamRoom.ExamRoomBase
{
    private const string QueueName = "exam.rooms";

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request, ServerCallContext context)
    {
        // Yêu cầu 4: kiểm tra dữ liệu TRƯỚC khi gửi thông điệp
        if (string.IsNullOrWhiteSpace(request.RoomCode))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã phòng không được để trống."));

        if (request.DeskCount < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bàn phải lớn hơn hoặc bằng 1."));

        // Yêu cầu 5: sinh mã phiếu và tạo thông điệp JSON
        var ticketId = Guid.NewGuid().ToString();
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TicketId = ticketId,
            request.RoomCode,
            request.DeskCount
        });

        // Yêu cầu 6: khai báo hàng đợi và gửi qua default exchange
        var ct = context.CancellationToken;
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(ct);

        // Bật publisher confirms: await BasicPublishAsync chỉ xong khi broker đã xác nhận
        var options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(options, ct);

        await channel.QueueDeclareAsync(
            queue: QueueName, durable: true, exclusive: false, autoDelete: false,
            arguments: null, cancellationToken: ct);

        var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(
            exchange: "", routingKey: QueueName, mandatory: true,
            basicProperties: properties, body: body, cancellationToken: ct);

        return new PrepareExamRoomReply { TicketId = ticketId };
    }
}

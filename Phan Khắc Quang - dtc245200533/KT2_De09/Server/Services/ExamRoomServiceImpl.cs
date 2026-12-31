using System.Text.Json;
using ExamRoom.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public class ExamRoomServiceImpl : ExamRoomService.ExamRoomServiceBase
{
    public const string QueueName = "exam.rooms";

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Mã phòng không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = Guid.NewGuid().ToString("N");
        var message = new
        {
            ticketId,
            roomCode = request.RoomCode,
            deskCount = request.DeskCount
        };
        var body = JsonSerializer.SerializeToUtf8Bytes(message);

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

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            body: body,
            cancellationToken: context.CancellationToken);

        return new PrepareExamRoomReply { TicketId = ticketId };
    }
}

using System.Text;
using System.Text.Json;
using ExamRoom.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private const string QueueName = "exam.rooms";

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode) || request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Ma phong khong duoc de trong va so ban phai >= 1."));
        }

        string ticketId = Guid.NewGuid().ToString("N");
        var payload = new
        {
            ticketId,
            roomCode = request.RoomCode.Trim(),
            deskCount = request.DeskCount
        };

        byte[] body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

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

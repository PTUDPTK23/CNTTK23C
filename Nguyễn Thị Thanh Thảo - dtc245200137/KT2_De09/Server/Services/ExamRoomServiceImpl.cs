using System.Text;
using System.Text.Json;
using ExamRoomService.Protos;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public class ExamRoomServiceImpl : ExamRoomPreparer.ExamRoomPreparerBase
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
                "Ma phong khong duoc de trong/chi chua khoang trang va so ban phai >= 1."));
        }

        string ticketId = Guid.NewGuid().ToString("N")[..8].ToUpper();
        var payload = new
        {
            ticketId = ticketId,
            roomCode = request.RoomCode.Trim(),
            deskCount = request.DeskCount
        };
        string jsonMessage = JsonSerializer.Serialize(payload);
        byte[] body = Encoding.UTF8.GetBytes(jsonMessage);

        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            body: body);

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}
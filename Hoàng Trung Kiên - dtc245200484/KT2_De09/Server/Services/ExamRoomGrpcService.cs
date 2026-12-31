
using System.Text.Json;
using Exam.Grpc;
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
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Ma phong khong duoc de trong."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "So ban phai lon hon hoac bang 1."));
        }
        var ticketId = $"EXAM-{Guid.NewGuid():N}".ToUpper();

        var message = new
        {
            TicketId = ticketId,
            RoomCode = request.RoomCode.Trim(),
            DeskCount = request.DeskCount
        };

        var json = JsonSerializer.Serialize(message);
        var body = System.Text.Encoding.UTF8.GetBytes(json);
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672
        };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: QueueName,
            mandatory: true,
            basicProperties: new BasicProperties
            {
                Persistent = true
            },
            body: body);

        Console.WriteLine($"Da gui phieu {ticketId} vao RabbitMQ.");
        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}


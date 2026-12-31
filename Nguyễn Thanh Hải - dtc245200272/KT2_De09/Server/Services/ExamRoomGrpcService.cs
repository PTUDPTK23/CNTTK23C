using System.Text;
using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Test02Starter.Grpc;

namespace Test02Starter.Server.Services;

public sealed class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private const string QueueName = "exam.rooms";
    private readonly IConnection _connection;

    public ExamRoomGrpcService(IConnection connection)
    {
        _connection = connection;
    }

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(

        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode) || request.DeskCount < 1)
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "RoomCode is required and DeskCount must be >= 1."));
        }

        var ticketCode = $"PKT-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var payload = new
        {
            ticketCode,
            roomCode = request.RoomCode.Trim(),
            deskCount = request.DeskCount
        };

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        await using var channel = await _connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: context.CancellationToken);

        return new PrepareExamRoomReply
        {
            TicketCode = ticketCode
        };
    }
}

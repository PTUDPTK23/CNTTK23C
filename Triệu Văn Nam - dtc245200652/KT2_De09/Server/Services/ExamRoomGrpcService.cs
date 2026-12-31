using System.Text.Json;
using Grpc.Core;
using RabbitMQ.Client;
using Test02.Contracts;

public sealed class ExamRoomGrpcService(IConnection rabbitConnection) : ExamRoomService.ExamRoomServiceBase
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
                "Mã phòng không được để trống và số bàn phải >= 1."));
        }

        var ticketId = $"EX-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            ticketId,
            roomCode = request.RoomCode.Trim(),
            deskCount = request.DeskCount
        });

        await using var channel = await rabbitConnection.CreateChannelAsync(cancellationToken: context.CancellationToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: context.CancellationToken);

        var props = new BasicProperties { Persistent = true, ContentType = "application/json" };
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: payload,
            cancellationToken: context.CancellationToken);

        return new PrepareExamRoomReply { TicketId = ticketId };
    }
}
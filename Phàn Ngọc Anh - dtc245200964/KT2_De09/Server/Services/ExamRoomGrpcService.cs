using System.Text;
using System.Text.Json;
using ExamRoom.Contracts;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public sealed class ExamRoomGrpcService : ExamRoomService.ExamRoomServiceBase
{
    private const string RabbitMqHost = "localhost";
    private const string QueueName = "exam.rooms";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Mã phòng không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        var ticketId = $"PT-{Guid.NewGuid():N}";
        var ticket = new ExamRoomTicket(ticketId, request.RoomCode.Trim(), request.DeskCount);
        var json = JsonSerializer.Serialize(ticket, JsonOptions);
        var body = Encoding.UTF8.GetBytes(json);

        try
        {
            var factory = new ConnectionFactory { HostName = RabbitMqHost };

            await using var connection = await factory.CreateConnectionAsync(context.CancellationToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: context.CancellationToken);

            var props = new BasicProperties
            {
                ContentType = "application/json",
                Persistent = true
            };

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: QueueName,
                mandatory: false,
                basicProperties: props,
                body: body,
                cancellationToken: context.CancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(
                StatusCode.Unavailable,
                $"Không thể gửi phiếu vào RabbitMQ: {ex.Message}"));
        }

        return new PrepareExamRoomReply { TicketId = ticketId };
    }

    private sealed record ExamRoomTicket(string TicketId, string RoomCode, int DeskCount);
}

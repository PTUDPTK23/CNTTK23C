using System.Text;
using System.Text.Json;
using ExamRoomSystem.Grpc;
using Grpc.Core;
using RabbitMQ.Client;

namespace Server.Services;

public class ExamRoomManagerService : ExamRoomManager.ExamRoomManagerBase
{
    private const string QueueName = "exam.rooms";

    public override async Task<PrepareExamRoomReply> PrepareExamRoom(
        PrepareExamRoomRequest request,
        ServerCallContext context)
    {
        // Yêu cầu 4: Kiểm tra dữ liệu đầu vào
        if (string.IsNullOrWhiteSpace(request.RoomCode))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Mã phòng không được để trống hoặc chỉ chứa khoảng trắng."));
        }

        if (request.DeskCount < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bàn phải lớn hơn hoặc bằng 1."));
        }

        // Yêu cầu 5: Sinh mã phiếu và tạo JSON
        string ticketId = Guid.NewGuid().ToString("N")[..8].ToUpper();

        var payload = new
        {
            TicketId = ticketId,
            RoomCode = request.RoomCode.Trim(),
            DeskCount = request.DeskCount
        };

        string jsonMessage = JsonSerializer.Serialize(payload);
        byte[] body = Encoding.UTF8.GetBytes(jsonMessage);

        // Yêu cầu 6: Khai báo hàng đợi và gửi qua default exchange
        try
        {
            var factory = new ConnectionFactory { HostName = "localhost" };
            using var connection = await factory.CreateConnectionAsync();
            using var channel = await connection.CreateChannelAsync();

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null);

            var properties = new BasicProperties { Persistent = true };

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: QueueName,
                mandatory: true,
                basicProperties: properties,
                body: body);
        }
        catch (Exception ex)
        {
            throw new RpcException(new Status(StatusCode.Internal, $"Không thể gửi phiếu vào RabbitMQ: {ex.Message}"));
        }

        return new PrepareExamRoomReply
        {
            TicketId = ticketId
        };
    }
}
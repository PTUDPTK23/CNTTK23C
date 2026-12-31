using System.Text;
using ExamRoom.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length < 2 || !int.TryParse(args[1], out var deskCount))
{
    Console.Error.WriteLine("Cách dùng: Client <ma-phong> <so-ban>");
    return 1;
}

var roomCode = args[0];

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new ExamRoomService.ExamRoomServiceClient(channel);

try
{
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest
        {
            RoomCode = roomCode,
            DeskCount = deskCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Dịch vụ không phản hồi trong 3 giây. Chi tiết: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}

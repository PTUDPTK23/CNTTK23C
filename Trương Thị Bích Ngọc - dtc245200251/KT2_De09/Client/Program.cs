using ExamRoom.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length < 2 || !int.TryParse(args[1], out var deskCount))
{
    Console.Error.WriteLine("Cách dùng: Client <MaPhong> <SoBan>");
    return;
}

var roomCode = args[0];
const string serverAddress = "http://localhost:5050"; // Đổi đúng port theo launchSettings.json của Server

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new ExamRoomPreparer.ExamRoomPreparerClient(channel);

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest
        {
            RoomCode = roomCode,
            DeskCount = deskCount
        },
        deadline: deadline);

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Lỗi hết hạn (vượt quá 3 giây): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
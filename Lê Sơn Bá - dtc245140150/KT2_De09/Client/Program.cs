using ExamRoom.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length < 2 || !int.TryParse(args[1], out var deskCount))
{
    Console.WriteLine("Cách dùng: dotnet run -- <MaPhong> <SoBan> [ServerUrl]");
    return;
}

var roomCode = args[0];
var address = args.Length >= 3
    ? args[2]
    : (Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000");

using var channel = GrpcChannel.ForAddress(address);
var client = new ExamRoomPreparer.ExamRoomPreparerClient(channel);

try
{
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest { RoomCode = roomCode, DeskCount = deskCount },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketCode}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"[LỖI HẾT HẠN - DeadlineExceeded] {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[LỖI DỮ LIỆU - InvalidArgument] {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[gRPC {ex.StatusCode}] {ex.Status.Detail}");
}

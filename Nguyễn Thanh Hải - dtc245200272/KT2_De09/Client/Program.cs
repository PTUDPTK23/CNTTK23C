using Grpc.Core;
using Grpc.Net.Client;
using Test02Starter.Grpc;

if (args.Length < 2 || !int.TryParse(args[1], out var deskCount))
{
    Console.Error.WriteLine("Usage: Client <RoomCode> <DeskCount> [ServerAddress]");
    return;
}

var roomCode = args[0];
var address = args.Length >= 3 ? args[2] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(address);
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

    Console.WriteLine($"TicketCode: {reply.TicketCode}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Timeout (DeadlineExceeded): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Invalid data (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"gRPC error ({ex.StatusCode}): {ex.Status.Detail}");
}

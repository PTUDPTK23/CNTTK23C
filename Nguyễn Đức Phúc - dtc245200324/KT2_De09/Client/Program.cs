using ExamRoom.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

string roomCode;
int deskCount;

if (args.Length >= 2 && int.TryParse(args[1], out deskCount))
{
    roomCode = args[0];
}
else
{
    Console.Write("Nhap ma phong: ");
    roomCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhap so ban: ");
    if (!int.TryParse(Console.ReadLine(), out deskCount))
    {
        Console.WriteLine("So ban khong hop le.");
        return;
    }
}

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

    Console.WriteLine($"Ma phieu nhan duoc: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Loi het han (DeadlineExceeded): Het thoi gian cho phan hoi 3 giay tu may chu.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}

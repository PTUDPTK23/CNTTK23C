using ExamRoomService.Protos;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length < 2 || !int.TryParse(args[1], out int deskCount))
{
    Console.WriteLine("Cach dung: dotnet run -- <MaPhong> <SoBan>");
    Console.WriteLine("Vi du:     dotnet run -- A101 30");
    return;
}

string roomCode = args[0];

using var channel = GrpcChannel.ForAddress("http://localhost:50051");
var client = new ExamRoomPreparer.ExamRoomPreparerClient(channel);

try
{
    var request = new PrepareExamRoomRequest
    {
        RoomCode = roomCode,
        DeskCount = deskCount
    };

    var reply = await client.PrepareExamRoomAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Thanh cong! Ma phieu nhan duoc: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"[LOI HET HAN] Yeu cau da vuot qua thoi gian cho 3 giay: {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[LOI DU LIEU] Tham so khong hop le: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[LOI GRPC KHAC] StatusCode={ex.StatusCode}: {ex.Status.Detail}");
}
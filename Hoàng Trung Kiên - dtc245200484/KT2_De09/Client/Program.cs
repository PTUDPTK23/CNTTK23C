
using Exam.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length < 2)
{
    Console.WriteLine("Cach dung: Client <MaPhong> <SoBan>");
    Console.WriteLine("Vi du: Client A101 30");
    return;
}

if (!int.TryParse(args[1], out int deskCount))
{
    Console.WriteLine("So ban phai la so nguyen.");
    return;
}

var roomCode = args[0];

using var channel = GrpcChannel.ForAddress("http://localhost:5001");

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

    Console.WriteLine("Gui yeu cau thanh cong!");
    Console.WriteLine($"Ma phieu: {reply.TicketId}");
}
catch (RpcException ex)
{
    if (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.WriteLine("Loi: Yeu cau het thoi gian cho (3 giay).");
    }
    else if (ex.StatusCode == StatusCode.InvalidArgument)
    {
        Console.WriteLine($"Loi du lieu: {ex.Status.Detail}");
    }
    else
    {
        Console.WriteLine($"Loi gRPC: {ex.StatusCode} - {ex.Status.Detail}");
    }
}


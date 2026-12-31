using System.Text;
using Exam.Contracts;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length != 2 || !int.TryParse(args[1], out var deskCount))
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <mã phòng> <số bàn>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new ExamRoom.ExamRoomClient(channel);

try
{
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest { RoomCode = args[0], DeskCount = deskCount },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn: dịch vụ không phản hồi trong 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC {ex.StatusCode}: {ex.Status.Detail}");
}

return 1;

using Grpc.Core;
using Grpc.Net.Client;
using Test02.Contracts;

string roomCode;
int deskCount;

if (args.Length >= 2 && int.TryParse(args[1], out deskCount))
{
    roomCode = args[0];
}
else
{
    Console.Write("Nhập mã phòng: ");
    roomCode = Console.ReadLine() ?? "";
    Console.Write("Nhập số bàn: ");
    if (!int.TryParse(Console.ReadLine(), out deskCount))
    {
        Console.WriteLine("Số bàn phải là số nguyên.");
        return;
    }
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new ExamRoomService.ExamRoomServiceClient(channel);

try
{
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest { RoomCode = roomCode, DeskCount = deskCount },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu nhận được: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("[HẾT HẠN] Lời gọi vượt quá thời gian chờ 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[DỮ LIỆU KHÔNG HỢP LỆ] {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[LỖI gRPC {ex.StatusCode}] {ex.Status.Detail}");
}
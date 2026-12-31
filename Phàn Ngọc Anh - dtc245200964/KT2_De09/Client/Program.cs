using System.Text;
using ExamRoom.Contracts;
using Grpc.Core;
using Grpc.Net.Client;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

string roomCode;
string deskCountRaw;
var serverUrl = "http://localhost:5000";

if (args.Length >= 2)
{
    roomCode = args[0];
    deskCountRaw = args[1];
    if (args.Length >= 3)
    {
        serverUrl = args[2];
    }
}
else if (args.Length == 0)
{
    Console.Write("Nhập mã phòng: ");
    roomCode = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bàn: ");
    deskCountRaw = Console.ReadLine() ?? string.Empty;
}
else
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <maPhong> <soBan> [serverUrl]");
    return 1;
}

if (!int.TryParse(deskCountRaw, out var deskCount))
{
    Console.Error.WriteLine("Số bàn phải là một số nguyên.");
    return 1;
}

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new ExamRoomService.ExamRoomServiceClient(channel);

var request = new PrepareExamRoomRequest
{
    RoomCode = roomCode,
    DeskCount = deskCount
};

try
{
    var reply = await client.PrepareExamRoomAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Tạo phiếu thành công. Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"[HẾT HẠN] Quá thời gian chờ 3 giây (DeadlineExceeded): {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[DỮ LIỆU KHÔNG HỢP LỆ] (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"[LỖI gRPC] {ex.StatusCode}: {ex.Status.Detail}");
    return 4;
}

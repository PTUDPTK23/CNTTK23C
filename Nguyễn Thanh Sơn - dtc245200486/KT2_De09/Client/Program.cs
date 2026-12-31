using ExamRoomContract;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = System.Text.Encoding.UTF8;

string roomCode;
int deskCount;

if (args.Length >= 2)
{
    roomCode = args[0];
    if (!int.TryParse(args[1], out deskCount))
    {
        Console.Error.WriteLine($"Số bàn không hợp lệ: '{args[1]}'. Vui lòng nhập số nguyên.");
        return 1;
    }
}
else
{
    Console.Write("nhập mã phòng thi: ");
    roomCode = Console.ReadLine() ?? string.Empty;

    Console.Write("nhập số bàn: ");
    string? deskInput = Console.ReadLine();
    if (!int.TryParse(deskInput, out deskCount))
    {
        Console.Error.WriteLine($"số bàn không hợp lệ: '{deskInput}'. vui lòng nhập số nguyên.");
        return 1;
    }
}

string serverAddress = args.Length >= 3 ? args[2] : "http://localhost:5000";

using GrpcChannel channel = GrpcChannel.ForAddress(serverAddress);
var client = new ExamRoomService.ExamRoomServiceClient(channel);

try
{
    var request = new PrepareExamRoomRequest
    {
        RoomCode = roomCode,
        DeskCount = deskCount
    };

    DateTime deadline = DateTime.UtcNow.AddSeconds(3);
    PrepareExamRoomReply reply = await client.PrepareExamRoomAsync(request, deadline: deadline);

    Console.WriteLine($"đã tiếp nhận yêu cầu. Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"[lỗi hết hạn - DeadlineExceeded] Yêu cầu quá thời gian chờ 3 giây: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"[lỗi dữ liệu - InvalidArgument] Dữ liệu gửi lên không hợp lệ: {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"[lỗi gRPC - {ex.StatusCode}] {ex.Status.Detail}");
    return 4;
}

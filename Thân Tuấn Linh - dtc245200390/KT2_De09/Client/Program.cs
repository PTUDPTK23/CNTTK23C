using System.Text;
using ExamRoomContract;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length < 2 || !int.TryParse(args[1], out var tableCount))
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <mã phòng> <số bàn>");
    Console.Error.WriteLine("Ví dụ:     dotnet run --project Client -- P101 20");
    return 1;
}

var roomCode = args[0];
var serverUrl = Environment.GetEnvironmentVariable("EXAM_GRPC_URL") ?? "http://localhost:5000";

try
{
    using var channel = GrpcChannel.ForAddress(serverUrl);
    var client = new ExamRoom.ExamRoomClient(channel);

    var request = new PrepareExamRoomRequest
    {
        RoomCode = roomCode,
        TableCount = tableCount
    };

    // Phần nâng cao: đặt deadline 3 giây cho lời gọi.
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.PrepareExamRoomAsync(request, deadline: deadline);

    Console.WriteLine($"Mã phiếu: {reply.TicketCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine(
        $"Lỗi hết thời gian chờ (DeadlineExceeded): không nhận được phản hồi trong 3 giây. Chi tiết: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine(
        $"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine(
        $"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}

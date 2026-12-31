using ExamRooms.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length < 2 || !int.TryParse(args[1], out var tableCount))
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <ma_phong> <so_ban>");
    Console.WriteLine("Ví dụ:     dotnet run --project Client -- P101 30");
    return 1;
}

var roomCode = args[0];
var serverAddress = args.Length >= 3 ? args[2] : "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new ExamRoomService.ExamRoomServiceClient(channel);

try
{
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest
        {
            RoomCode = roomCode,
            TableCount = tableCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Đã tạo phiếu thành công. Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"[LỖI HẾT HẠN] Lời gọi quá thời hạn 3 giây: {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[LỖI DỮ LIỆU] Yêu cầu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.WriteLine($"[LỖI gRPC] Mã lỗi: {ex.StatusCode} - {ex.Status.Detail}");
    return 4;
}

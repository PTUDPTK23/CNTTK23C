using System.Text;
using ExamRoom.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length < 2)
{
    Console.WriteLine("Cách dùng: dotnet run --project Client -- <MãPhòng> <SốBàn>");
    return;
}

var roomCode = args[0];
if (!int.TryParse(args[1], out var deskCount))
{
    Console.WriteLine("Lỗi dữ liệu: Số bàn phải là một số nguyên hợp lệ.");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new ExamRoomService.ExamRoomServiceClient(channel);

try
{
    // Đặt deadline 3 giây cho lời gọi RPC
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest
        {
            RoomCode = roomCode,
            DeskCount = deskCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine("===== CHUẨN BỊ PHÒNG THI =====");
    Console.WriteLine($"Mã phòng: {roomCode}");
    Console.WriteLine($"Số bàn: {deskCount}");
    Console.WriteLine("Gửi yêu cầu thành công!");
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi: Yêu cầu đã vượt quá thời gian chờ 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu: {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.Unavailable)
{
    Console.WriteLine($"Lỗi kết nối: Không thể kết nối tới Server hoặc dịch vụ phụ thuộc ({ex.Status.Detail}).");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}

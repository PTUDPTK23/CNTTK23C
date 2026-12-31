using ExamRoom.Contracts;
using Grpc.Core;
using Grpc.Net.Client;

// Yêu cầu 3: nhận mã phòng và số bàn từ args hoặc bàn phím.
static string Nhap(string ten, string[] args, int index)
{
    if (args.Length > index) return (args[index] ?? "").Trim();
    Console.Write($"Nhập {ten}: ");
    return (Console.ReadLine() ?? "").Trim();
}

var roomCode = Nhap("mã phòng", args, 0);
var deskText = Nhap("số bàn", args, 1);
if (!int.TryParse(deskText, out var deskCount))
{
    // Giữ giá trị 0 để máy chủ trả về InvalidArgument (nếu người dùng nhập sai).
    deskCount = 0;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5001");
var client = new ExamRoomService.ExamRoomServiceClient(channel);

var request = new PrepareExamRoomRequest { RoomCode = roomCode, DeskCount = deskCount };

try
{
    // Yêu cầu 9: deadline 3 giây.
    var reply = await client.PrepareExamRoomAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex)
{
    // Yêu cầu 9: phân biệt các loại lỗi.
    switch (ex.StatusCode)
    {
        case StatusCode.DeadlineExceeded:
            Console.Error.WriteLine("Lỗi hết hạn: máy chủ không phản hồi trong 3 giây (DeadlineExceeded).");
            break;
        case StatusCode.InvalidArgument:
            Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
            break;
        default:
            Console.Error.WriteLine($"Lỗi gRPC khác ({ex.StatusCode}): {ex.Status.Detail}");
            break;
    }
    Environment.ExitCode = 1;
}

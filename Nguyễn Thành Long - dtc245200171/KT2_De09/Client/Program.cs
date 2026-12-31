using System.Text;
using ExamRoomContract;
using Grpc.Core;
using Grpc.Net.Client;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

string roomCode;
string deskCountInput;

if (args.Length >= 2)
{
    roomCode = args[0];
    deskCountInput = args[1];
}
else if (args.Length == 1)
{
    roomCode = args[0];
    Console.Write("Nhập số bàn: ");
    deskCountInput = Console.ReadLine() ?? string.Empty;
}
else
{
    Console.Write("Nhập mã phòng: ");
    roomCode = Console.ReadLine() ?? string.Empty;
    Console.Write("Nhập số bàn: ");
    deskCountInput = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(deskCountInput, out var deskCount))
{
    Console.Error.WriteLine("Lỗi nhập liệu: Số bàn phải là một số nguyên.");
    return 1;
}

var serverAddress = Environment.GetEnvironmentVariable("EXAM_ROOM_GRPC_URL") ?? "http://localhost:5000";

using var channel = GrpcChannel.ForAddress(serverAddress);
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

    Console.WriteLine($"Gửi yêu cầu thành công! Mã phiếu nhận được: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" ({ex.Status.Detail})";
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded - quá 3 giây){detail}.");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}

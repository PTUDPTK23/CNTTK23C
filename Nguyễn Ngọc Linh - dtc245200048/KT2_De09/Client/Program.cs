using System.Globalization;
using ExamRoomService.Protos;
using Grpc.Core;
using Grpc.Net.Client;

// Cu phap: Client <ma_phong> <so_ban> [server_url]
// server_url co the bo qua; mac dinh la http://localhost:5200 (hoac bien moi truong EXAM_SERVER_URL).
if (args.Length < 2)
{
    Console.WriteLine("Cach dung: Client <ma_phong> <so_ban> [server_url]");
    Console.WriteLine("Vi du: Client P101 30");
    return 2;
}

var roomCode = args[0];
if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var deskCount))
{
    Console.WriteLine($"So ban khong hop le: '{args[1]}'. So ban phai la mot so nguyen.");
    return 2;
}

var serverUrl = args.Length >= 3
    ? args[2]
    : Environment.GetEnvironmentVariable("EXAM_SERVER_URL") ?? "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new ExamRoomPreparer.ExamRoomPreparerClient(channel);

try
{
    // Moi loi goi co deadline 3 giay de khong bi treo vo han.
    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest
        {
            RoomCode = roomCode,
            DeskCount = deskCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ma phieu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail)
        ? "Yeu cau qua thoi han 3 giay."
        : ex.Status.Detail;
    Console.WriteLine($"Loi het han (DeadlineExceeded): {detail}");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

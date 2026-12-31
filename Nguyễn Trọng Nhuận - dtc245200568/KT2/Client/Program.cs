// [ĐÃ SỬA - Yêu cầu 3 & 9] Thay code mẫu Console.WriteLine("Máy khách") bằng ứng dụng gọi gRPC có deadline 3 giây.
using System.Text;
using ExamRoom.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

// [Hỗ trợ] Hiển thị tiếng Việt UTF-8 đúng dấu trên console Windows.
Console.OutputEncoding = Encoding.UTF8;

// [Yêu cầu 3] Nhận mã phòng và số bàn từ tham số dòng lệnh (không chặn chuỗi rỗng hay số < 1 để test InvalidArgument ở Server).
if (args.Length < 2)
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- <mã_phòng> <số_bàn> [địa_chỉ_server]");
    Console.Error.WriteLine("Ví dụ:     dotnet run --project Client -- P101 25");
    return 1;
}

var roomCode = args[0];
if (!int.TryParse(args[1], out var deskCount))
{
    Console.Error.WriteLine("Số bàn phải là số nguyên.");
    return 1;
}

// [Hỗ trợ] Cho phép truyền URL server qua args[2] hoặc biến môi trường GRPC_SERVER_URL (mặc định http://localhost:5000).
var serverUrl = args.Length >= 3
    ? args[2]
    : Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5000";

// [Yêu cầu 3] Tạo kênh gRPC và client stub được sinh từ exam_room.proto.
using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new ExamRoomService.ExamRoomServiceClient(channel);

var request = new PrepareExamRoomRequest
{
    RoomCode = roomCode,
    DeskCount = deskCount
};

try
{
    // [Yêu cầu 9] Đặt deadline 3 giây cho lời gọi RPC.
    var deadline = DateTime.UtcNow.AddSeconds(3);
    // [Yêu cầu 3] Gọi PrepareExamRoom và hiển thị mã phiếu nhận được từ Server.
    var reply = await client.PrepareExamRoomAsync(request, deadline: deadline);
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    // [Yêu cầu 9] Phân biệt riêng lỗi hết thời gian chờ (quá deadline 3 giây).
    Console.Error.WriteLine($"Lỗi hết thời gian chờ (DeadlineExceeded - quá 3 giây): {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    // [Yêu cầu 9] Phân biệt riêng lỗi dữ liệu không hợp lệ từ Server (Yêu cầu 4).
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    // [Yêu cầu 9] Các lỗi gRPC khác (ví dụ Unavailable khi RabbitMQ chưa bật).
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

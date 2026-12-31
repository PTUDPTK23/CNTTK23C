using ExamRoomSystem.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.Write("Nhập mã phòng: ");
string roomCode = Console.ReadLine() ?? string.Empty;

Console.Write("Nhập số bàn: ");
if (!int.TryParse(Console.ReadLine(), out int deskCount))
{
    deskCount = 0; // Để Server bắt lỗi InvalidArgument nếu nhập chữ
}

// Lưu ý: Lát nữa chạy Server thấy cổng (port) nào thì sửa lại số 5000 cho đúng
using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new ExamRoomManager.ExamRoomManagerClient(channel);

try
{
    // Yêu cầu 9: Đặt deadline 3 giây cho lời gọi
    var deadline = DateTime.UtcNow.AddSeconds(3);

    var reply = await client.PrepareExamRoomAsync(
        new PrepareExamRoomRequest
        {
            RoomCode = roomCode,
            DeskCount = deskCount
        },
        deadline: deadline);

    Console.WriteLine($"[Thành công] Đã tiếp nhận yêu cầu. Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("[Lỗi hết hạn] Yêu cầu đã vượt quá thời gian chờ (3 giây).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[Lỗi dữ liệu] {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[Lỗi gRPC] Mã lỗi: {ex.StatusCode} - Chi tiết: {ex.Status.Detail}");
}
catch (Exception ex)
{
    Console.WriteLine($"[Lỗi hệ thống] {ex.Message}");
}
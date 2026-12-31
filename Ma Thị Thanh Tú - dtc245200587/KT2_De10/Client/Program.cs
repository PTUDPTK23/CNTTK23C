using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Protos;

Console.OutputEncoding = System.Text.Encoding.UTF8;

string location;
int quantity;

if (args.Length >= 2 && int.TryParse(args[1], out var parsedQty))
{
    location = args[0];
    quantity = parsedQty;
}
else
{
    Console.Write("Nhập địa điểm giao nước: ");
    location = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bình nước: ");
    int.TryParse(Console.ReadLine(), out quantity);
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterService.WaterServiceClient(channel);

try
{
    // Câu 9: Đặt deadline 3 giây cho lời gọi RPC
    var deadline = DateTime.UtcNow.AddSeconds(3);

    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location,
            Quantity = quantity
        },
        deadline: deadline);

    // Câu 3: Hiển thị mã phiếu nhận được
    Console.WriteLine($"Đặt nước thành công! Mã phiếu: {reply.TicketCode}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("[LỖI HẾT HẠN] Yêu cầu vượt quá thời gian chờ 3 giây (DeadlineExceeded).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[LỖI DỮ LIỆU] Dữ liệu gửi lên không hợp lệ: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[LỖI gRPC] Mã lỗi: {ex.StatusCode} - Chi tiết: {ex.Status.Detail}");
}
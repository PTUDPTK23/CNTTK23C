using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery;

// Kiểm tra cổng khi chạy Server (mặc định thường là 5000 hoặc 5xxx)
const string ServerAddress = "http://localhost:5000";

string location;
int bottleCount;

if (args.Length >= 2)
{
    location = args[0];
    if (!int.TryParse(args[1], out bottleCount))
    {
        Console.WriteLine("Số bình phải là một số nguyên.");
        return;
    }
}
else
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bình: ");
    if (!int.TryParse(Console.ReadLine(), out bottleCount))
    {
        Console.WriteLine("Số bình phải là một số nguyên.");
        return;
    }
}

using var channel = GrpcChannel.ForAddress(ServerAddress);
var client = new WaterService.WaterServiceClient(channel);

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = location, BottleCount = bottleCount },
        deadline: deadline);

    Console.WriteLine($"Đặt nước thành công! Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("[Lỗi hết hạn] Yêu cầu đã quá thời gian chờ (deadline 3 giây).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"[Lỗi dữ liệu] {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"[Lỗi gRPC] ({ex.StatusCode}): {ex.Status.Detail}");
}
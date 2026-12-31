using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string location;
int quantity;

// Cách 1: Client "Địa điểm giao" 5
// Cách 2: Client Địa điểm giao nhiều từ 5 (tham số cuối là số bình, các tham số trước ghép thành địa điểm).
if (args.Length >= 2 && int.TryParse(args[^1], out var quantityFromArgs))
{
    quantity = quantityFromArgs;
    location = string.Join(' ', args[..^1]);
}
else if (args.Length >= 2)
{
    Console.WriteLine("Lỗi: số bình phải là số nguyên và nằm ở tham số cuối cùng.");
    return;
}
else
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bình: ");
    var qtyInput = Console.ReadLine();
    if (!int.TryParse(qtyInput, out quantity))
    {
        Console.WriteLine("Lỗi: số bình phải là số nguyên.");
        return;
    }
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location,
            Quantity = quantity
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Gửi yêu cầu thành công! Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Quá thời gian chờ 3 giây khi gọi dịch vụ.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}

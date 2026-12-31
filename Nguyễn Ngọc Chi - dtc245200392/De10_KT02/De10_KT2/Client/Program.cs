using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Grpc;

Console.OutputEncoding = System.Text.Encoding.UTF8;

string location;
int bottles;

if (args.Length >= 2)
{
    location = args[0];
    if (!int.TryParse(args[1], out bottles))
    {
        Console.Error.WriteLine("Số bình phải là một số nguyên.");
        return 1;
    }
}
else if (args.Length == 0)
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bình: ");
    if (!int.TryParse(Console.ReadLine(), out bottles))
    {
        Console.Error.WriteLine("Số bình phải là một số nguyên.");
        return 1;
    }
}
else
{
    Console.Error.WriteLine("Cách dùng: Client <địa điểm giao> <số bình>");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterDeliveryService.WaterDeliveryServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location,
            Bottles = bottles
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu nhận được: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Quá thời gian chờ 3 giây ({ex.Status.Detail}).");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu (InvalidArgument): {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

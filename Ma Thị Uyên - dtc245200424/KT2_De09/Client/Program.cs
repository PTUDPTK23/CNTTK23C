using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDeliveryGrpc;

Console.OutputEncoding = Encoding.UTF8;

const string DefaultServerAddress = "http://localhost:5000";

var location = args.Length > 0 ? args[0] : null;
var bottlesText = args.Length > 1 ? args[1] : null;

if (location is null)
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;
}

if (bottlesText is null)
{
    Console.Write("Nhập số bình: ");
    bottlesText = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(bottlesText.Trim(), out var bottles))
{
    Console.WriteLine("Lỗi: số bình phải là một số nguyên.");
    return 1;
}

var serverAddress = Environment.GetEnvironmentVariable("WATER_GRPC_ADDRESS") ?? DefaultServerAddress;
using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new WaterDelivery.WaterDeliveryClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = location, Bottles = bottles },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi: yêu cầu quá thời hạn 3 giây (DeadlineExceeded).");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi: dữ liệu không hợp lệ (InvalidArgument) - {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

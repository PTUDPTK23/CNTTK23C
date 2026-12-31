using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Grpc;

Console.OutputEncoding = Encoding.UTF8;

const string ServerAddress = "http://localhost:5102";

if (args.Length < 2)
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- \"<địa điểm giao>\" <số bình>");
    return 1;
}

string deliveryLocation;
string bottlesArg;
if (args.Length == 2)
{
    deliveryLocation = args[0];
    bottlesArg = args[1];
}
else
{
    deliveryLocation = string.Join(" ", args[..^1]);
    bottlesArg = args[^1];
}

if (!int.TryParse(bottlesArg, out var bottles))
{
    Console.Error.WriteLine($"Số bình không hợp lệ: '{bottlesArg}'. Vui lòng nhập số nguyên.");
    return 1;
}

using var channel = GrpcChannel.ForAddress(ServerAddress);
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new RequestWaterRequest
        {
            DeliveryLocation = deliveryLocation,
            Bottles = bottles
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Đặt nước thành công! Mã phiếu: {reply.OrderId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Yêu cầu vượt quá thời hạn 3 giây. Chi tiết: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}

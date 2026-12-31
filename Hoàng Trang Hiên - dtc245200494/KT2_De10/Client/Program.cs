using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery;

string location;
string bottlesInput;
var serverUrl = Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5150";

if (args.Length >= 2)
{
    location = args[0];
    bottlesInput = args[1];
    if (args.Length >= 3)
    {
        serverUrl = args[2];
    }
}
else if (args.Length == 0)
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bình: ");
    bottlesInput = Console.ReadLine() ?? string.Empty;
}
else
{
    Console.Error.WriteLine("Cách dùng: dotnet run --project Client -- \"<địa điểm giao>\" <số bình> [địa chỉ máy chủ]");
    return 1;
}

if (!int.TryParse(bottlesInput, out var bottles))
{
    Console.Error.WriteLine($"Số bình không phải là số nguyên hợp lệ: '{bottlesInput}'.");
    return 1;
}

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new RequestWaterRequest
        {
            Location = location,
            Bottles = bottles
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Đặt nước thành công. Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    var detail = string.IsNullOrWhiteSpace(ex.Status.Detail) ? string.Empty : $" ({ex.Status.Detail})";
    Console.Error.WriteLine($"Lỗi hết thời gian chờ (DeadlineExceeded - quá 3 giây){detail}.");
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

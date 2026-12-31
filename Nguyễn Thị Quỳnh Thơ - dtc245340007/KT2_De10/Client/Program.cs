using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Test02Starter.Contracts;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

string location;
string bottlesInput;
var serverAddress = "http://localhost:5000";

if (args.Length >= 2)
{
    location = args[0];
    bottlesInput = args[1];
    if (args.Length >= 3 && !string.IsNullOrWhiteSpace(args[2]))
    {
        serverAddress = args[2];
    }
}
else if (args.Length == 1)
{
    Console.Error.WriteLine("Cách dùng: Client <địa_điểm_giao> <số_bình> [địa_chỉ_server]");
    return 1;
}
else
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;
    Console.Write("Nhập số bình: ");
    bottlesInput = Console.ReadLine() ?? string.Empty;
}

if (!int.TryParse(bottlesInput, out var bottles))
{
    Console.Error.WriteLine($"Số bình không hợp lệ: '{bottlesInput}'. Vui lòng nhập số nguyên.");
    return 1;
}

using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new WaterOrderService.WaterOrderServiceClient(channel);

try
{
    // Yêu cầu 9: Đặt deadline 3 giây cho lời gọi gRPC
    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location,
            Bottles = bottles
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Lỗi hết hạn (DeadlineExceeded): Lời gọi vượt quá thời gian chờ 3 giây. {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Lỗi dữ liệu (InvalidArgument): {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 3;
}

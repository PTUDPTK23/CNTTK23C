using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Grpc;

if (args.Length < 2 || !int.TryParse(args[1], out var bottles))
{
    Console.WriteLine("Dùng: dotnet run -- \"<địa điểm>\" <số bình>");
    return;
}

const string serverAddress = "http://localhost:5000";
using var channel = GrpcChannel.ForAddress(serverAddress);
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = args[0], Bottles = bottles },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Lỗi hết hạn (3s): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu InvalidArgument: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
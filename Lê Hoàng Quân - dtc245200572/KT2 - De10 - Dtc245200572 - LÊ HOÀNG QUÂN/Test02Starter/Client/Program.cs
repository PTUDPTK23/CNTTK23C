using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Water;

Console.OutputEncoding = new UTF8Encoding(false);

if (args.Length != 2 || !int.TryParse(args[1], out var bottles))
{
    Console.WriteLine("Cách dùng: Client \"<địa điểm>\" <số bình>");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = args[0], Bottles = bottles },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine(reply.TicketId);
}
catch (RpcException exception) when (exception.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Yêu cầu hết thời gian chờ.");
}
catch (RpcException exception) when (exception.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Dữ liệu không hợp lệ: {exception.Status.Detail}");
}
catch (RpcException exception)
{
    Console.WriteLine($"Lỗi gRPC: {exception.Status.Detail}");
}

using Grpc.Core;
using Grpc.Net.Client;
using WaterService.Protos;

if (args.Length < 2 || !int.TryParse(args[1], out int bottleCount))
{
    Console.WriteLine("Cach dung: Client <dia_diem> <so_binh>");
    Environment.ExitCode = 1;
    return;
}

string location = args[0];

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterDelivery.WaterDeliveryClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = location, BottleCount = bottleCount },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ma phieu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Loi: Het thoi gian cho (deadline 3s).");
    Environment.ExitCode = 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
    Environment.ExitCode = 3;
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    Environment.ExitCode = 4;
}

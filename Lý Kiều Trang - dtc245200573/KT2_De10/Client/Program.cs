using Grpc.Core;
using Grpc.Net.Client;
using WaterService;

var destination = args.Length >= 1 ? args[0] : "";
var quantity = args.Length >= 2 && int.TryParse(args[1], out var q) ? q : 0;
if (args.Length < 2)
{
    Console.Write("Dia diem giao: "); destination = Console.ReadLine() ?? "";
    Console.Write("So binh: "); int.TryParse(Console.ReadLine(), out quantity);
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterDelivery.WaterDeliveryClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Destination = destination, Quantity = quantity },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Ma phieu: {reply.TicketCode}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi het han (DeadlineExceeded): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}

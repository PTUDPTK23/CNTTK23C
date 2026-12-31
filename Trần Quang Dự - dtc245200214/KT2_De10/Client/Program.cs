using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Grpc;

string? location = args.Length >= 1 ? args[0] : null;
int bottles = 0;

if (args.Length >= 2 && int.TryParse(args[1], out var parsedArgsBottles))
{
    bottles = parsedArgsBottles;
}
else
{
    Console.Write("Dia diem giao: ");
    location = Console.ReadLine();
    Console.Write("So binh: ");
    int.TryParse(Console.ReadLine(), out bottles);
}

var address = Environment.GetEnvironmentVariable("WATER_SERVER_URL") ?? "http://localhost:5005";
using var channel = GrpcChannel.ForAddress(address);
var client = new WaterService.WaterServiceClient(channel);

try
{
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location ?? string.Empty,
            Bottles = bottles
        },
        deadline: deadline);

    Console.WriteLine($"Thanh cong! Ma phieu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Loi het han (DeadlineExceeded > 3s): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
using Grpc.Core;
using Grpc.Net.Client;
using Water.Contracts;

if (args.Length < 2 || !int.TryParse(args[1], out var bottleCount))
{
    Console.Error.WriteLine("Cach dung: dotnet run --project src/Water.Client -- \"Dia diem\" <so binh>");
    return 2;
}

using var channel = GrpcChannel.ForAddress(args.ElementAtOrDefault(2) ?? "http://localhost:5095");
var client = new WaterDelivery.WaterDeliveryClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = args[0], BottleCount = bottleCount },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Da nhan ma phieu: {reply.TicketCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine("Loi: het deadline 3 giay");
    return 3;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Loi du lieu: {ex.Status.Detail}");
    return 4;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Loi gRPC: {ex.StatusCode} - {ex.Status.Detail}");
    return 5;
}

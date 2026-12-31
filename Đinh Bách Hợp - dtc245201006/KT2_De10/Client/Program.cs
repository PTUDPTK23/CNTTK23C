using System;
using Contracts;
using Grpc.Core;
using Grpc.Net.Client;

if (args.Length != 2 || !int.TryParse(args[1], out var number))
{
    Console.WriteLine("Cach dung: Client <dia diem> <so binh>");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5101");
var client = new WaterOffice.WaterOfficeClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new RequestWaterRequest { Location = args[0], BottleCount = number },
        deadline: DateTime.UtcNow.AddSeconds(3));   // YC9

    Console.WriteLine($"Ma phieu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Loi het han: may chu khong tra loi trong 3 giay.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu: {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC khac: {ex.StatusCode}");
}

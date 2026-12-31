using Grpc.Core;
using Grpc.Net.Client;
using Test02Starter.Contracts;

if (args.Length < 2)
{
    Console.WriteLine("Usage: Client <location> <bottles>");
    return;
}

var location = args[0];
if (!int.TryParse(args[1], out var bottles))
{
    Console.WriteLine("bottles must be an integer.");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location,
            Bottles = bottles
        },
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"TicketId: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Request timed out (DeadlineExceeded): {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Invalid input data (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"gRPC Error ({ex.StatusCode}): {ex.Status.Detail}");
}
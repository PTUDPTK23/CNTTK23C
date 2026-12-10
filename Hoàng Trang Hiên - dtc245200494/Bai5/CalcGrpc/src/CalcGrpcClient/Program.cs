using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;


var ServerUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
using var channel = GrpcChannel.ForAddress(ServerUrl);
var client = new Calculator.CalculatorClient(channel);
var addReply = await client.AddAsync(
  new CalcRequest {
 A = 10, B = 20
  }
);
Console.WriteLine($"Add(10, 20) = {addReply.Result}");
var mulReply = await client.MultiplyAsync(new CalcRequest
{
  A = 7, B = 8
});
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");
// 1. Bat ma loi tu Server (chia cho 0)
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode}");
}

// 3. Huy yeu cau bang CancellationToken
using var cts = new CancellationTokenSource();
cts.Cancel();
try
{
    await client.AddAsync(
        new CalcRequest { A = 3, B = 4 },
        cancellationToken: cts.Token);
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode}");
}
using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

using var channel = GrpcChannel.ForAddress("http://localhost:5200");
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Add(10,20) = {(await client.AddAsync(new CalcRequest { A = 10, B = 20 })).Result}");
Console.WriteLine($"Subtract(10,3) = {(await client.SubtractAsync(new CalcRequest { A = 10, B = 3 })).Result}");
Console.WriteLine($"Multiply(7,6) = {(await client.MultiplyAsync(new CalcRequest { A = 7, B = 6 })).Result}");

try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (Grpc.Core.RpcException ex)
{
    Console.WriteLine($"Divide(10,0): {ex.StatusCode} - {ex.Status.Detail}");
}

Console.WriteLine("Bang cuu chuong 7:");
using var table = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 100 });
await foreach (var row in table.ResponseStream.ReadAllAsync())
{
    Console.WriteLine(row.Line);
}

using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

using var channel = GrpcChannel.ForAddress(args.FirstOrDefault() ?? "http://localhost:5090");
var client = new Calculator.CalculatorClient(channel);

using var deadlineCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
var add = await client.AddAsync(new BinaryOperationRequest { Left = 12, Right = 8 }, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: deadlineCts.Token);
Console.WriteLine($"Unary: {add.Expression} = {add.Value}");

var multiply = await client.MultiplyAsync(new BinaryOperationRequest { Left = 6, Right = 7 });
Console.WriteLine($"Unary: {multiply.Expression} = {multiply.Value}");

try
{
    await client.DivideAsync(new BinaryOperationRequest { Left = 10, Right = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Error: {ex.StatusCode} - {ex.Status.Detail}");
}

Console.WriteLine("Streaming:");
using var table = client.MultiplicationTable(new TableRequest { Number = 7, From = 1, To = 10 });
await foreach (var row in table.ResponseStream.ReadAllAsync()) Console.WriteLine(row.Expression);

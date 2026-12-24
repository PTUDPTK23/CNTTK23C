using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

using var channel = GrpcChannel.ForAddress("http://localhost:5200");
var client = new Calculator.CalculatorClient(channel);

var request = new CalculationRequest { A = 20, B = 5 };
Console.WriteLine($"20 + 5 = {(await client.AddAsync(request)).Result}");
Console.WriteLine($"20 - 5 = {(await client.SubtractAsync(request)).Result}");
Console.WriteLine($"20 * 5 = {(await client.MultiplyAsync(request)).Result}");
Console.WriteLine($"20 / 5 = {(await client.DivideAsync(request)).Result}");

try
{
    await client.DivideAsync(new CalculationRequest { A = 1, B = 0 });
}
catch (RpcException exception) when (exception.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"InvalidArgument: {exception.Status.Detail}");
}

Console.WriteLine("Multiplication table for 7:");
using (var table = client.MultiplicationTable(new TableRequest { Number = 7 }))
{
    await foreach (var row in table.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine(row.Line);
    }
}

Console.WriteLine("Table stream with a 700 ms deadline (200 ms per row):");
using (var timedTable = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 200 },
    deadline: DateTime.UtcNow.AddMilliseconds(700)))
{
    try
    {
        await foreach (var row in timedTable.ResponseStream.ReadAllAsync())
        {
            Console.WriteLine(row.Line);
        }
    }
    catch (RpcException exception) when (exception.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.WriteLine($"DeadlineExceeded after receiving part of the table: {exception.Status.Detail}");
    }
}

Console.WriteLine("Table stream cancelled by the client:");
using (var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(350)))
using (var cancelledTable = client.MultiplicationTable(
    new TableRequest { Number = 3, DelayMs = 200 },
    cancellationToken: cancellation.Token))
{
    try
    {
        await foreach (var row in cancelledTable.ResponseStream.ReadAllAsync())
        {
            Console.WriteLine(row.Line);
        }
    }
    catch (RpcException exception) when (exception.StatusCode == StatusCode.Cancelled)
    {
        Console.WriteLine($"Cancelled: {exception.Status.Detail}");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Cancelled by client.");
    }
}

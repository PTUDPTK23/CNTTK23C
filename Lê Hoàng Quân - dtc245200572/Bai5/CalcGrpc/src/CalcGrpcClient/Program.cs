using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

using var channel = GrpcChannel.ForAddress("http://localhost:5200");
var client = new Calculator.CalculatorClient(channel);

try
{
    var add = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
    var subtract = await client.SubtractAsync(new CalcRequest { A = 10, B = 3 });
    var multiply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
    var divide = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });

    Console.WriteLine($"Add(10,20) = {add.Result}");
    Console.WriteLine($"Subtract(10,3) = {subtract.Result}");
    Console.WriteLine($"Multiply(7,8) = {multiply.Result}");
    Console.WriteLine($"Divide(100,4) = {divide.Result}");

    try
    {
        await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
    {
        Console.WriteLine($"Divide(10,0): {ex.StatusCode} - {ex.Status.Detail}");
    }

    try
    {
        var deadlineCall = client.MultiplicationTable(
            new TableRequest { Number = 7, DelayMs = 100 },
            deadline: DateTime.UtcNow.AddMilliseconds(20));

        await foreach (var row in deadlineCall.ResponseStream.ReadAllAsync())
        {
            Console.WriteLine(row.Line);
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
        Console.WriteLine("Streaming deadline: DeadlineExceeded");
    }

    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();
    try
    {
        await client.AddAsync(
            new CalcRequest { A = 1, B = 2 },
            cancellationToken: cancellation.Token);
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
    {
        Console.WriteLine("Cancellation: Cancelled");
    }

    Console.WriteLine("MultiplicationTable(7):");
    var rows = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 20 });
    var count = 0;
    await foreach (var row in rows.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine(row.Line);
        count++;
    }
    Console.WriteLine($"Received {count} rows.");

    try
    {
        var invalidRows = client.MultiplicationTable(new TableRequest { Number = 10, DelayMs = 20 });
        await foreach (var _ in invalidRows.ResponseStream.ReadAllAsync()) { }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
    {
        Console.WriteLine("MultiplicationTable(10): InvalidArgument");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"gRPC error: {ex.StatusCode} - {ex.Status.Detail}");
}

using System.Text;
using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

Console.OutputEncoding = Encoding.UTF8;

const string address = "http://localhost:5150";
using var channel = GrpcChannel.ForAddress(address);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Ket noi den gRPC server tai {address}");

// 1. Unary RPC: Add, Subtract, Multiply, Divide
var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var subReply = await client.SubtractAsync(new CalcRequest { A = 12, B = 5 });
Console.WriteLine($"Subtract(12, 5) = {subReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

var divReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divReply.Result}");

// Loi chia cho 0
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"  - {ex.Status.Detail}");
}

// Deadline qua khu
try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-100));
}
catch (RpcException ex)
{
    Console.WriteLine($"Add voi deadline qua khu -> Loi RPC: {ex.StatusCode}");
}

// Huy call bang CancellationToken
try
{
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        cancellationToken: cts.Token);
}
catch (RpcException ex)
{
    Console.WriteLine($"Add bi huy -> Loi RPC: {ex.StatusCode}");
}

// 2. Server Streaming: bang cuu chuong 7
Console.WriteLine("\nServer streaming: bang cuu chuong 7");
using (var call = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 50 }))
{
    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"  nhan dong {row.Step}: {row.Line}");
    }
}

// 3. Luong co deadline 700 ms, moi dong 200 ms
Console.WriteLine("\nLuong co deadline 700 ms, moi dong 200 ms");
try
{
    using var streamCall = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in streamCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"  nhan dong {row.Step}: {row.Line}");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode}");
}
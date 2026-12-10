
using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0
    ? args[0]
    : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

// 1. Add
var addReply = await client.AddAsync(
    new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

// 2. Multiply
var mulReply = await client.MultiplyAsync(
    new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

// 3. Divide
var divideReply = await client.DivideAsync(
    new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divideReply.Result}");

// 4. Chia cho 0
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"   - {ex.Status.Detail}");
}

// 5. Deadline qua han
try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex)
{
    Console.WriteLine($"Add voi deadline qua khu -> Loi RPC: {ex.StatusCode}");
}

// 6. Huy yeu cau
using var cts = new CancellationTokenSource();
cts.Cancel();

try
{
    await client.AddAsync(
        new CalcRequest { A = 3, B = 4 },
        cancellationToken: cts.Token);
}
catch (RpcException ex)
{
    Console.WriteLine($"Add bi huy -> Loi RPC: {ex.StatusCode}");
}

// 7. Server Streaming: Bang cuu chuong 7
Console.WriteLine();
Console.WriteLine("Server streaming: bang cuu chuong 7");

using (var call = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 200 }))
{
    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step}: {row.Line}");
    }
}

// 8. Server Streaming co deadline 700ms
Console.WriteLine();
Console.WriteLine("Server streaming: deadline 700ms");

try
{
    using var call = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step}: {row.Line}");
    }
}
catch (RpcException ex) when (
    ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"-> Loi RPC: {ex.StatusCode} sau cac dong da nhan");
}

// 9. B9.3: Kiem tra so ngoai pham vi
Console.WriteLine();
Console.WriteLine("B9.3: Kiem tra bang cuu chuong voi so 10");

try
{
    using var call = client.MultiplicationTable(
        new TableRequest { Number = 10, DelayMs = 200 });

    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step}: {row.Line}");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"Chi tiet: {ex.Status.Detail}");
}

// 10. Bai A - Slide 45: Sqrt(16)
Console.WriteLine();
Console.WriteLine("Bai A: Tinh can bac hai");

var sqrtReply = await client.SqrtAsync(
    new SqrtRequest { Value = 16 });

Console.WriteLine($"Sqrt(16) = {sqrtReply.Result}");

// 11. Bai A - Slide 45: Sqrt(-4)
try
{
    await client.SqrtAsync(
        new SqrtRequest { Value = -4 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"Chi tiet: {ex.Status.Detail}");
}

Console.WriteLine();
Console.WriteLine("Da ket thuc chuong trinh.");

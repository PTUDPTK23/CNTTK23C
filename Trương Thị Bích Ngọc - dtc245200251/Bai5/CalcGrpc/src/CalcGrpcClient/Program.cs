using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

// 1. Tao kenh ket noi toi may chu
using var channel = GrpcChannel.ForAddress(serverUrl);

// 2. Tao client sinh tu hop dong .proto
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

// 3. Goi thu tuc unary nhu goi ham
var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var subReply = await client.SubtractAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Subtract(10, 20) = {subReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

try
{
    var divReply = await client.DivideAsync(new CalcRequest { A = 20, B = 4 });
    Console.WriteLine($"Divide(20, 4) = {divReply.Result}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC: {ex.Status.StatusCode} - {ex.Status.Detail}");
}

// 4. Ma loi: chia cho 0 -> InvalidArgument
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// 5. Deadline: deadline qua khu -> DeadlineExceeded
try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// 6. Huy yeu cau: CancellationTokenSource -> Cancelled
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
    Console.WriteLine($"Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// 7. Server streaming: bang cuu chuong 7
Console.WriteLine("\nServer streaming: bang cuu chuong 7");
using var call = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 200 });

await foreach (var row in call.ResponseStream.ReadAllAsync())
{
    Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
}

// 8. Server streaming co deadline 700 ms, moi dong 200 ms
Console.WriteLine("\nLuong co deadline 700 ms, moi dong 200 ms");
var receivedCount = 0;
try
{
    using var deadlineCall = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in deadlineCall.ResponseStream.ReadAllAsync())
    {
        receivedCount++;
        Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} sau {receivedCount} dong");
}

// 9. Luyen tap (Slide 45-46): Sqrt(16), Sqrt(-4)
Console.WriteLine("\nLuyen tap: Sqrt");
var sqrtOk = await client.SqrtAsync(new SqrtRequest { Value = 16 });
Console.WriteLine($"Sqrt(16) = {sqrtOk.Result}");

try
{
    await client.SqrtAsync(new SqrtRequest { Value = -4 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// 10. Luyen tap (Slide 45-46): Countdown(5) voi deadline 2.5 giay
Console.WriteLine("\nLuyen tap: Countdown(5) voi deadline 2.5 s");
var ticks = 0;
try
{
    using var cdCall = client.Countdown(
        new CountdownRequest { From = 5 },
        deadline: DateTime.UtcNow.AddSeconds(2.5));

    await foreach (var tick in cdCall.ResponseStream.ReadAllAsync())
    {
        ticks++;
        Console.WriteLine($"  tick: {tick.Value}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} sau {ticks} phan tu");
}
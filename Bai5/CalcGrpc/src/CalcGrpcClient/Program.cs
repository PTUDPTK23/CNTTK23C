using System.Diagnostics;
using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

Console.WriteLine($"=== CalcGrpcClient -> {serverUrl} ===");
Console.WriteLine();

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

// ---------------------------------------------------------------- 1. Unary
Console.WriteLine("[1] Unary co ban");
var add = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {add.Result}");
var mul = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mul.Result}");
var div = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {div.Result}");
Console.WriteLine();

// ------------------------------------------------------- 2. Loi nghiep vu
Console.WriteLine("[2] Loi nghiep vu: chia cho 0");
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}
Console.WriteLine();

// -------------------------------------------------------------- 3. Deadline
Console.WriteLine("[3] Deadline qua khu");
try
{
    await client.AddAsync(new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Add voi deadline qua khu -> Loi RPC: DeadlineExceeded");
}
Console.WriteLine();

// ----------------------------------------------------------------- 4. Huy
Console.WriteLine("[4] Huy yeu cau bang CancellationToken");
using (var cts = new CancellationTokenSource())
{
    cts.Cancel();
    try
    {
        await client.AddAsync(new CalcRequest { A = 3, B = 4 },
            cancellationToken: cts.Token);
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
    {
        Console.WriteLine("Add bi huy -> Loi RPC: Cancelled");
    }
}
Console.WriteLine();

// -------------------------------------------------- 5. Server streaming
Console.WriteLine("[5] Server streaming: bang cuu chuong 7 (10 dong, 200 ms/dong)");
var sw = Stopwatch.StartNew();
using (var call = client.MultiplicationTable(
           new TableRequest { Number = 7, DelayMs = 200 }))
{
    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
    }
}
sw.Stop();
Console.WriteLine($"[thoi gian] 10 dong trong {sw.ElapsedMilliseconds} ms");
Console.WriteLine();

// ------------------------------------- 5b. Du lieu sai -> InvalidArgument
Console.WriteLine("[5b] Bang cuu chuong voi Number = 10");
try
{
    using var invalidCall = client.MultiplicationTable(
        new TableRequest { Number = 10, DelayMs = 0 });
    await foreach (var _ in invalidCall.ResponseStream.ReadAllAsync())
    {
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"MultiplicationTable(10) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}
Console.WriteLine();

// --------------------------------- 6. Deadline cat giua dong (700 ms)
Console.WriteLine("[6] Deadline cat giua luong: bang 9, deadline 700 ms");
var received = 0;
try
{
    using var cutCall = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));
    await foreach (var row in cutCall.ResponseStream.ReadAllAsync())
    {
        received++;
        Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"-> Loi RPC: DeadlineExceeded sau {received} dong");
}
Console.WriteLine();

// --------------------------------------------------- Bai A: can bac hai
Console.WriteLine("[7] Bai A - Sqrt");
var sqrt = await client.SqrtAsync(new SqrtRequest { Value = 16 });
Console.WriteLine($"Sqrt(16) = {sqrt.Result}");
try
{
    await client.SqrtAsync(new SqrtRequest { Value = -4 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}
Console.WriteLine();

// -------------------------------------- Bai B: Countdown, deadline 2,5 s
Console.WriteLine("[8] Bai B - Countdown(5), deadline 2,5 giay");
var ticks = 0;
try
{
    using var countdown = client.Countdown(
        new CountdownRequest { From = 5 },
        deadline: DateTime.UtcNow.AddMilliseconds(2500));
    await foreach (var tick in countdown.ResponseStream.ReadAllAsync())
    {
        ticks++;
        Console.WriteLine($"tick {tick.Value}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"-> Loi RPC: DeadlineExceeded sau {ticks} phan tu");
}

Console.WriteLine();
Console.WriteLine("=== Ket thuc CalcGrpcClient ===");

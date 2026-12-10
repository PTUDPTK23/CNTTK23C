using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal)) ?? "http://localhost:5200";
var runExtra = args.Contains("--extra", StringComparer.OrdinalIgnoreCase);

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

// Buoc 6: Goi Unary co ban
Console.WriteLine("=== BUOC 6: UNARY CO BAN ===");
try
{
    var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
    Console.WriteLine($"Add(10, 20) = {addReply.Result}");

    var subReply = await client.SubtractAsync(new CalcRequest { A = 10, B = 3 });
    Console.WriteLine($"Subtract(10, 3) = {subReply.Result}");

    var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
    Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

    var divReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
    Console.WriteLine($"Divide(100, 4) = {divReply.Result}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi RPC khi goi Unary: {ex.StatusCode} - {ex.Status.Detail}");
}

// Buoc 7: Xu ly loi, Deadline va CancellationToken
Console.WriteLine("=== BUOC 7: LOI, DEADLINE, HUY ===");
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Add voi deadline qua khu -> Loi RPC: {ex.StatusCode}");
}

using (var cts = new CancellationTokenSource())
{
    cts.Cancel();
    try
    {
        await client.AddAsync(
            new CalcRequest { A = 3, B = 4 },
            cancellationToken: cts.Token);
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
    {
        Console.WriteLine($"Add bi huy -> Loi RPC: {ex.StatusCode}");
    }
}

// Buoc 8: Server Streaming (Bang cuu chuong)
Console.WriteLine("=== BUOC 8: SERVER STREAMING ===");
Console.WriteLine("Server streaming: bang cuu chuong 7");
try
{
    using var call = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 200 });
    await foreach (var row in call.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"  nhan dong {row.Step,2}: {row.Line}");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

Console.WriteLine("Luon bang cuu chuong 9 voi deadline 700 ms (moi dong 200 ms):");
var receivedRows = 0;
try
{
    using var deadlineCall = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in deadlineCall.ResponseStream.ReadAllAsync())
    {
        receivedRows++;
        Console.WriteLine($"  nhan dong {row.Step,2}: {row.Line}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} sau {receivedRows} dong");
}

Console.WriteLine("Kiem tra MultiplicationTable voi Number = 10:");
try
{
    using var invalidCall = client.MultiplicationTable(new TableRequest { Number = 10, DelayMs = 0 });
    await foreach (var row in invalidCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine(row.Line);
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// Luyen tap A: Sqrt
Console.WriteLine("=== LUYEN TAP A: SQRT ===");
try
{
    var sqrtOk = await client.SqrtAsync(new SqrtRequest { Value = 16 });
    Console.WriteLine($"Sqrt(16) = {sqrtOk.Result}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Sqrt(16) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

try
{
    await client.SqrtAsync(new SqrtRequest { Value = -4 });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// Luyen tap B: Countdown voi deadline 2.5s cho N = 5
Console.WriteLine("=== LUYEN TAP B: COUNTDOWN(5) VOI DEADLINE 2.5s ===");
var ticks = new List<int>();
try
{
    using var countdownCall = client.Countdown(
        new CountdownRequest { From = 5 },
        deadline: DateTime.UtcNow.AddSeconds(2.5));

    await foreach (var tick in countdownCall.ResponseStream.ReadAllAsync())
    {
        ticks.Add(tick.Value);
        Console.WriteLine($"  Countdown tick: {tick.Value}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Nhan {ticks.Count} phan tu ({string.Join(", ", ticks)}) roi {ex.StatusCode}");
}

if (runExtra)
{
    Console.WriteLine();
    Console.WriteLine("=== LUYEN TAP C(2): COUNTDOWN(5) VOI CANCEL SAU 100ms ===");
    using var cancelCts = new CancellationTokenSource(100);
    var cancelTicks = new List<int>();
    try
    {
        using var cancelCall = client.Countdown(
            new CountdownRequest { From = 5 },
            cancellationToken: cancelCts.Token);

        await foreach (var tick in cancelCall.ResponseStream.ReadAllAsync(cancelCts.Token))
        {
            cancelTicks.Add(tick.Value);
            Console.WriteLine($"  Countdown tick: {tick.Value}");
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
    {
        Console.WriteLine($"  -> Nhan {cancelTicks.Count} phan tu ({string.Join(", ", cancelTicks)}) roi {ex.StatusCode}");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"  -> Nhan {cancelTicks.Count} phan tu ({string.Join(", ", cancelTicks)}) roi Cancelled (OperationCanceledException)");
    }
}

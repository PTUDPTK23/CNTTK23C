using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

// 1. Unary cơ bản
var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

var divOk = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divOk.Result}");

// 2. Mã lỗi chuẩn gRPC (chia cho 0)
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode}");
    Console.WriteLine($"  - {ex.Status.Detail}");
}

// 3. Deadline quá khứ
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

// 4. Hủy yêu cầu qua CancellationTokenSource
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
    Console.WriteLine($"Add bi huy -> Loi RPC: {ex.StatusCode}");
}

// 5. Server streaming: bảng cửu chương 7
Console.WriteLine("\nServer streaming: bang cuu chuong 7");
using var call7 = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 200 });
await foreach (var row in call7.ResponseStream.ReadAllAsync())
{
    Console.WriteLine($"  nhan dong {row.Step}: {row.Line}");
}

// 6. Server streaming có deadline 700ms, mỗi dòng 200ms (bảng 9)
Console.WriteLine("\nLuong co deadline 700 ms, moi dong 200 ms");
var receivedCount = 0;
try
{
    using var call9 = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in call9.ResponseStream.ReadAllAsync())
    {
        receivedCount++;
        Console.WriteLine($"nhan dong {row.Step}: {row.Line}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} sau {receivedCount} dong");
}

// 7. Luyen tap Bai A: Sqrt(16) va Sqrt(-4)
Console.WriteLine("\nLuyen tap Bai A: Sqrt");
var sqrtOk = await client.SqrtAsync(new SqrtRequest { Value = 16 });
Console.WriteLine($"Sqrt(16) = {sqrtOk.Result}");

try
{
    await client.SqrtAsync(new SqrtRequest { Value = -4 });
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// 8. Luyen tap Bai B: Countdown(5) voi deadline 2.5s
Console.WriteLine("\nLuyen tap Bai B: Countdown(5) voi deadline 2.5s");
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
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} sau {ticks.Count} phan tu ({string.Join(", ", ticks)})");
}


using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5088";

// 1. Tạo kênh kết nối tới máy chủ
using var channel = GrpcChannel.ForAddress(serverUrl);
// 2. Tạo client sinh tự động từ file .proto
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");

// 3. Gọi thủ tục như gọi hàm cục bộ (bất đồng bộ)
var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

var divOkReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divOkReply.Result}");

// 4. Bắt mã lỗi gRPC (ví dụ chia cho 0)
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// 5. Đặt deadline đã qua hạn (UTC)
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

// 6. Hủy yêu cầu bằng CancellationTokenSource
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

// 7. Server streaming: bang cuu chuong 7
Console.WriteLine("\nServer streaming: bang cuu chuong 7");
using var call = client.MultiplicationTable(
    new TableRequest { Number = 7, DelayMs = 200 });

await foreach (var row in call.ResponseStream.ReadAllAsync())
{
    Console.WriteLine($"  nhan dong {row.Step,2}: {row.Line}");
}

// 8. Luong co deadline 700 ms, moi dong 200 ms
Console.WriteLine("\nLuong co deadline 700 ms, moi dong 200 ms");
try
{
    using var deadlineCall = client.MultiplicationTable(
        new TableRequest { Number = 9, DelayMs = 200 },
        deadline: DateTime.UtcNow.AddMilliseconds(700));

    await foreach (var row in deadlineCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode}");
}

// ===== Phan luyen tap =====
// Bai A: Sqrt (unary)
Console.WriteLine("\nBai A - Sqrt");
var sqrtReply = await client.SqrtAsync(new SqrtRequest { Value = 16 });
Console.WriteLine($"Sqrt(16) = {sqrtReply.Result}");
try
{
    await client.SqrtAsync(new SqrtRequest { Value = -4 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Sqrt(-4) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// Bai B: Countdown (server streaming), deadline 2,5 giay, N = 5
Console.WriteLine("\nBai B - Countdown(5), deadline 2,5 giay");
var received = 0;
try
{
    using var countdown = client.Countdown(
        new CountdownRequest { From = 5 },
        deadline: DateTime.UtcNow.AddMilliseconds(2500));

    await foreach (var tick in countdown.ResponseStream.ReadAllAsync())
    {
        received++;
        Console.WriteLine($"  nhan phan tu: {tick.Value}");
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"  -> Loi RPC: {ex.StatusCode} sau {received} phan tu");
}

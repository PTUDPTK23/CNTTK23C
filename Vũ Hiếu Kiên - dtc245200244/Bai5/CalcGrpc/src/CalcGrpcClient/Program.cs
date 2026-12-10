using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

var serverUrl = args.Length > 0 ? args[0] : "http://localhost:5200";

// 1. Tạo kênh HTTP/2 tới máy chủ gRPC
using var channel = GrpcChannel.ForAddress(serverUrl);
// 2. Tạo client stub được sinh tự động từ calculator.proto
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine($"Da ket noi den CalcGrpcService tai {serverUrl}.");
Console.WriteLine();

// 3. Kiểm thử 4 phép tính Unary RPC
Console.WriteLine("=== 1. KIEM THU UNARY (4 PHEP TINH) ===");
var addReply = await client.AddAsync(new CalcRequest { A = 10, B = 20 });
Console.WriteLine($"Add(10, 20) = {addReply.Result}");

var subReply = await client.SubtractAsync(new CalcRequest { A = 10, B = 3 });
Console.WriteLine($"Subtract(10, 3) = {subReply.Result}");

var mulReply = await client.MultiplyAsync(new CalcRequest { A = 7, B = 8 });
Console.WriteLine($"Multiply(7, 8) = {mulReply.Result}");

var divReply = await client.DivideAsync(new CalcRequest { A = 100, B = 4 });
Console.WriteLine($"Divide(100, 4) = {divReply.Result}");

Console.WriteLine();
Console.WriteLine("=== 2. KIEM THU LOI, DEADLINE VA HUY YEU CAU ===");

// Chia cho 0 -> StatusCode.InvalidArgument
try
{
    await client.DivideAsync(new CalcRequest { A = 10, B = 0 });
}
catch (RpcException ex)
{
    Console.WriteLine($"Divide(10, 0) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// Deadline đã quá hạn -> StatusCode.DeadlineExceeded
try
{
    await client.AddAsync(
        new CalcRequest { A = 1, B = 2 },
        deadline: DateTime.UtcNow.AddMilliseconds(-1));
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Add voi deadline qua khu -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

// Hủy yêu cầu bằng CancellationToken -> StatusCode.Cancelled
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
        Console.WriteLine($"Add bi huy (CancellationToken) -> Loi RPC: {ex.StatusCode}");
    }
}

// Tham số bảng cửu chương ngoài phạm vi [1..9] -> InvalidArgument
try
{
    using var invalidCall = client.MultiplicationTable(new TableRequest { Number = 10, DelayMs = 50 });
    await foreach (var row in invalidCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine(row.Line);
    }
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"MultiplicationTable(10) -> Loi RPC: {ex.StatusCode} - {ex.Status.Detail}");
}

Console.WriteLine();
Console.WriteLine("=== 3. SERVER STREAMING: BANG CUU CHUONG 7 (DELAY 200ms) ===");
using (var tableCall = client.MultiplicationTable(new TableRequest { Number = 7, DelayMs = 200 }))
{
    await foreach (var row in tableCall.ResponseStream.ReadAllAsync())
    {
        Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
    }
}

Console.WriteLine();
Console.WriteLine("=== 4. SERVER STREAMING CO DEADLINE 700ms (MOI DONG 200ms) ===");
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
    Console.WriteLine($"-> Loi RPC: {ex.StatusCode} sau {receivedCount} dong");
}

Console.WriteLine();
Console.WriteLine("=== 5. SERVER STREAMING BI HUY GIUA CHUNG (SAU 3 DONG) ===");
using (var streamCts = new CancellationTokenSource())
{
    var cancelledCount = 0;
    try
    {
        using var cancelCall = client.MultiplicationTable(
            new TableRequest { Number = 5, DelayMs = 150 },
            cancellationToken: streamCts.Token);

        await foreach (var row in cancelCall.ResponseStream.ReadAllAsync(streamCts.Token))
        {
            cancelledCount++;
            Console.WriteLine($"nhan dong {row.Step,2}: {row.Line}");
            if (cancelledCount >= 3)
            {
                streamCts.Cancel();
            }
        }
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
    {
        Console.WriteLine($"-> Loi RPC: {ex.StatusCode} (client huy sau {cancelledCount} dong)");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"-> Stream bi huy (OperationCanceledException) sau {cancelledCount} dong");
    }
}

Console.WriteLine();
Console.WriteLine("Hoan tat kiem thu CalcGrpcClient.");


using CalcGrpc;
using Grpc.Core;
using Grpc.Net.Client;

// Ket noi den gRPC Server.
using var channel = GrpcChannel.ForAddress("http://localhost:5200");

// Tao gRPC Client.
var client = new Calculator.CalculatorClient(channel);

Console.WriteLine("=== CALC GRPC CLIENT ===");

// 1. Phep cong.
var addResult = await client.AddAsync(new CalcRequest
{
    A = 10,
    B = 20
});
Console.WriteLine($"Add(10, 20) = {addResult.Result}");

// 2. Phep tru.
var subtractResult = await client.SubtractAsync(new CalcRequest
{
    A = 20,
    B = 5
});
Console.WriteLine($"Subtract(20, 5) = {subtractResult.Result}");

// 3. Phep nhan.
var multiplyResult = await client.MultiplyAsync(new CalcRequest
{
    A = 7,
    B = 8
});
Console.WriteLine($"Multiply(7, 8) = {multiplyResult.Result}");

// 4. Phep chia.
var divideResult = await client.DivideAsync(new CalcRequest
{
    A = 100,
    B = 4
});
Console.WriteLine($"Divide(100, 4) = {divideResult.Result}");

// 5. Kiem tra loi chia cho 0.
try
{
    await client.DivideAsync(new CalcRequest
    {
        A = 10,
        B = 0
    });
}
catch (RpcException ex)
{
    Console.WriteLine(
        $"Divide(10, 0) -> {ex.StatusCode}: {ex.Status.Detail}");
}


// 6. Kiem tra Server Streaming: Bang cuu chuong 7.
Console.WriteLine();
Console.WriteLine("=== MULTIPLICATION TABLE 7 ===");

using var call = client.MultiplicationTable(
    new TableRequest
    {
        Number = 7,
        DelayMs = 300
    });

while (await call.ResponseStream.MoveNext(
    CancellationToken.None))
{
    var row = call.ResponseStream.Current;

    Console.WriteLine(row.Line);
}

Console.WriteLine("=== END MULTIPLICATION TABLE ===");


// 7. Kiem tra Deadline.
Console.WriteLine();
Console.WriteLine("=== DEADLINE TEST ===");

using var deadlineCall = client.MultiplicationTable(
    new TableRequest
    {
        Number = 7,
        DelayMs = 1000
    },
    deadline: DateTime.UtcNow.AddMilliseconds(2500));

try
{
    while (await deadlineCall.ResponseStream.MoveNext(
        CancellationToken.None))
    {
        Console.WriteLine(
            $"[DEADLINE] {deadlineCall.ResponseStream.Current.Line}");
    }
}
catch (RpcException ex)
{
    Console.WriteLine($"Deadline result: {ex.StatusCode}");
}

// 8. Kiem tra Cancellation.
Console.WriteLine();
Console.WriteLine("=== CANCELLATION TEST ===");

using var cancellationSource = new CancellationTokenSource();

using var cancellationCall = client.MultiplicationTable(
    new TableRequest
    {
        Number = 7,
        DelayMs = 1000
    },
    cancellationToken: cancellationSource.Token);

try
{
    int receivedRows = 0;

    while (receivedRows < 2 &&
           await cancellationCall.ResponseStream.MoveNext(
               cancellationSource.Token))
    {
        Console.WriteLine(
            $"[CANCEL] {cancellationCall.ResponseStream.Current.Line}");

        receivedRows++;
    }

    Console.WriteLine("Client is cancelling the call...");
    cancellationSource.Cancel();

    // Thu doc tiep de nhan ket qua huy.
    await cancellationCall.ResponseStream.MoveNext(
        cancellationSource.Token);
}
catch (RpcException ex)
{
    Console.WriteLine($"Cancellation result: {ex.StatusCode}");
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancellation result: OperationCanceled");
}

Console.WriteLine("=== END ===");

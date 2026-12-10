using CalcGrpc;
using Grpc.Core;

public class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalcReply> Add(
        CalcRequest request, ServerCallContext context)
        => Task.FromResult(new CalcReply { Result = request.A + request.B });

    public override Task<CalcReply> Subtract(
        CalcRequest request, ServerCallContext context)
        => Task.FromResult(new CalcReply { Result = request.A - request.B });

    public override Task<CalcReply> Multiply(
        CalcRequest request, ServerCallContext context)
        => Task.FromResult(new CalcReply { Result = request.A * request.B });

    public override Task<CalcReply> Divide(
        CalcRequest request, ServerCallContext context)
    {
        if (request.B == 0)
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Khong the chia cho 0."));

        return Task.FromResult(new CalcReply { Result = request.A / request.B });
    }

    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        var delay = request.DelayMs > 0 ? request.DelayMs : 0;

        for (int i = 1; i <= 10; i++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            var row = new TableRow
            {
                Step = i,
                Line = $"{request.Number} x {i} = {request.Number * i}"
            };

            await responseStream.WriteAsync(row);
            Console.WriteLine($"[Server] da gui dong {i}: {row.Line}");

            if (delay > 0)
            {
                await Task.Delay(delay, context.CancellationToken);
            }
        }
    }

    public override Task<CalcReply> Sqrt(
        SqrtRequest request, ServerCallContext context)
    {
        if (request.Value < 0)
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "So am khong co can bac hai."));

        return Task.FromResult(new CalcReply { Result = Math.Sqrt(request.Value) });
    }

    public override async Task Countdown(
        CountdownRequest request,
        IServerStreamWriter<CountdownTick> responseStream,
        ServerCallContext context)
    {
        for (int i = request.From; i >= 0; i--)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            await responseStream.WriteAsync(new CountdownTick { Value = i });
            Console.WriteLine($"[Server] countdown: {i}");

            if (i > 0)
            {
                await Task.Delay(1000, context.CancellationToken);
            }
        }
    }
}
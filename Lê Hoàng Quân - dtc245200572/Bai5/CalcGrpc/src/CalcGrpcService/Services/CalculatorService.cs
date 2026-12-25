using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

public sealed class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalcReply> Add(CalcRequest request, ServerCallContext context)
        => Task.FromResult(new CalcReply { Result = request.A + request.B });

    public override Task<CalcReply> Subtract(CalcRequest request, ServerCallContext context)
        => Task.FromResult(new CalcReply { Result = request.A - request.B });

    public override Task<CalcReply> Multiply(CalcRequest request, ServerCallContext context)
        => Task.FromResult(new CalcReply { Result = request.A * request.B });

    public override Task<CalcReply> Divide(CalcRequest request, ServerCallContext context)
    {
        if (request.B == 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "So chia khong duoc bang 0."));
        }

        return Task.FromResult(new CalcReply { Result = request.A / request.B });
    }

    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        if (request.Number is < 1 or > 9)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Number phai nam trong khoang tu 1 den 9."));
        }

        var delay = request.DelayMs > 0 ? request.DelayMs : 100;
        for (var step = 1; step <= 10; step++)
        {
            await responseStream.WriteAsync(new TableRow
            {
                Step = step,
                Line = $"{request.Number} x {step} = {request.Number * step}"
            });

            if (step < 10)
            {
                await Task.Delay(delay, context.CancellationToken);
            }
        }
    }
}

using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

public sealed class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalculationReply> Add(CalculationRequest request, ServerCallContext context) =>
        Task.FromResult(new CalculationReply { Result = request.A + request.B });

    public override Task<CalculationReply> Subtract(CalculationRequest request, ServerCallContext context) =>
        Task.FromResult(new CalculationReply { Result = request.A - request.B });

    public override Task<CalculationReply> Multiply(CalculationRequest request, ServerCallContext context) =>
        Task.FromResult(new CalculationReply { Result = request.A * request.B });

    public override Task<CalculationReply> Divide(CalculationRequest request, ServerCallContext context)
    {
        if (request.B == 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Divisor must not be zero."));
        }

        return Task.FromResult(new CalculationReply { Result = request.A / request.B });
    }

    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        if (request.Number is < 1 or > 9)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "number must be between 1 and 9."));
        }

        if (request.DelayMs < 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "delay_ms must not be negative."));
        }

        for (var step = 1; step <= 10; step++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            if (request.DelayMs > 0)
            {
                await Task.Delay(request.DelayMs, context.CancellationToken);
            }

            await responseStream.WriteAsync(new TableRow
            {
                Step = step,
                Line = $"{request.Number} x {step} = {request.Number * step}"
            });
        }
    }
}

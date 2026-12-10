
using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

public class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalcReply> Add(
        CalcRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new CalcReply
        {
            Result = request.A + request.B
        });
    }

    public override Task<CalcReply> Subtract(
        CalcRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new CalcReply
        {
            Result = request.A - request.B
        });
    }

    public override Task<CalcReply> Multiply(
        CalcRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new CalcReply
        {
            Result = request.A * request.B
        });
    }

    public override Task<CalcReply> Divide(
        CalcRequest request,
        ServerCallContext context)
    {
        if (request.B == 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Khong the chia cho 0."));
        }

        return Task.FromResult(new CalcReply
        {
            Result = request.A / request.B
        });
    }

    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        if (request.Number <= 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Number phai lon hon 0."));
        }

        int delay = Math.Max(0, request.DelayMs);

        for (int i = 1; i <= 10; i++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            await responseStream.WriteAsync(new TableRow
            {
                Step = i,
                Line = $"{request.Number} x {i} = {request.Number * i}"
            });

            if (delay > 0 && i < 10)
            {
                await Task.Delay(delay, context.CancellationToken);
            }
        }
    }
}

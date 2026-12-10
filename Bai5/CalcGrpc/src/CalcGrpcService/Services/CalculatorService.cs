using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

// Ke thua lop co so SINH tu calculator.proto (GrpcServices="Server").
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
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Khong the chia cho 0."));
        }

        return Task.FromResult(new CalcReply { Result = request.A / request.B });
    }

    // Bai A: Sqrt(16) = 4; Sqrt(-4) -> InvalidArgument
    public override Task<CalcReply> Sqrt(SqrtRequest request, ServerCallContext context)
    {
        if (request.Value < 0)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "So am khong co can bac hai."));
        }

        return Task.FromResult(new CalcReply { Result = Math.Sqrt(request.Value) });
    }

    // Server streaming: 1 yeu cau -> 10 dong tra ve theo thoi gian.
    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        if (request.Number is < 1 or > 9)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "So phai tu 1 den 9."));
        }

        for (var i = 1; i <= 10; i++)
        {
            await responseStream.WriteAsync(new TableRow
            {
                Step = i,
                Line = $"{request.Number} x {i} = {request.Number * i}"
            });
            Console.WriteLine($"[Server] da gui dong {i}: {request.Number} x {i}");

            await Task.Delay(request.DelayMs, context.CancellationToken);
        }
    }

    // Bai B: dem nguoc tu N ve 0, moi giay mot phan tu.
    public override async Task Countdown(
        CountdownRequest request,
        IServerStreamWriter<CountdownTick> responseStream,
        ServerCallContext context)
    {
        if (request.From < 0)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, "Gia tri dem nguoc phai >= 0."));
        }

        for (var i = request.From; i >= 0; i--)
        {
            await responseStream.WriteAsync(new CountdownTick { Value = i });
            Console.WriteLine($"[Server] countdown {i}");

            if (i == 0)
            {
                break;
            }

            await Task.Delay(1000, context.CancellationToken);
        }
    }
}

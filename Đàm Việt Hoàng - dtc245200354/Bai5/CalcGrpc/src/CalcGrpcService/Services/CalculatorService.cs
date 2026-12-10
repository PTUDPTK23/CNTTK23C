
using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

public class CalculatorService : Calculator.CalculatorBase
{
    // Phép cộng
    public override Task<CalcReply> Add(
        CalcRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new CalcReply
        {
            Result = request.A + request.B
        });
    }

    // Phép trừ
    public override Task<CalcReply> Subtract(
        CalcRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new CalcReply
        {
            Result = request.A - request.B
        });
    }

    // Phép nhân
    public override Task<CalcReply> Multiply(
        CalcRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new CalcReply
        {
            Result = request.A * request.B
        });
    }

    // Phép chia
    public override Task<CalcReply> Divide(
        CalcRequest request,
        ServerCallContext context)
    {
        if (request.B == 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Khong the chia cho 0."
                )
            );
        }

        return Task.FromResult(new CalcReply
        {
            Result = request.A / request.B
        });
    }

    // Server Streaming: gửi bảng nhân về máy khách
    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        if (request.Number < 1 || request.Number > 9)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "So phai tu 1 den 9."
                )
            );
        }

        if (request.DelayMs < 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "DelayMs phai >= 0."
                )
            );
        }

        for (var i = 1; i <= 10; i++)
        {
            await responseStream.WriteAsync(
                new TableRow
                {
                    Step = i,
                    Line = $"{request.Number} x {i} = {request.Number * i}"
                },
                context.CancellationToken
            );

            Console.WriteLine($"[Server] da gui dong {i}");

            if (i < 10 && request.DelayMs > 0)
            {
                await Task.Delay(
                    request.DelayMs,
                    context.CancellationToken
                );
            }
        }
    }

    // Luyện tập Bài A: Căn bậc hai (Unary)
    public override Task<CalcReply> Sqrt(
        SqrtRequest request,
        ServerCallContext context)
    {
        if (request.Value < 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "So am khong co can bac hai."
                )
            );
        }

        return Task.FromResult(new CalcReply
        {
            Result = Math.Sqrt(request.Value)
        });
    }

    // Luyện tập Bài B: Đếm ngược từ N về 0, mỗi giây 1 phần tử (Server Streaming)
    public override async Task Countdown(
        CountdownRequest request,
        IServerStreamWriter<CountdownTick> responseStream,
        ServerCallContext context)
    {
        if (request.From < 0)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "So dem nguoc phai >= 0."
                )
            );
        }

        for (var i = request.From; i >= 0; i--)
        {
            await responseStream.WriteAsync(
                new CountdownTick { Value = i },
                context.CancellationToken
            );

            Console.WriteLine($"[Server] Countdown: {i}");

            if (i > 0)
            {
                await Task.Delay(1000, context.CancellationToken);
            }
        }
    }
}

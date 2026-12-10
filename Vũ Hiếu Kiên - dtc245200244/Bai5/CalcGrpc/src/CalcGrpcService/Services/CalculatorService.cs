using CalcGrpc;
using Grpc.Core;

namespace CalcGrpcService.Services;

/// <summary>
/// Dịch vụ máy tính gRPC cài đặt hợp đồng Calculator trong calculator.proto.
/// </summary>
public class CalculatorService : Calculator.CalculatorBase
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
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Khong the chia cho 0."));
        }

        return Task.FromResult(new CalcReply { Result = request.A / request.B });
    }

    public override async Task MultiplicationTable(
        TableRequest request,
        IServerStreamWriter<TableRow> responseStream,
        ServerCallContext context)
    {
        // Chỉ chấp nhận bảng cửu chương từ 1 đến 9
        if (request.Number < 1 || request.Number > 9)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "So phai tu 1 den 9."));
        }

        if (request.DelayMs < 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "delay_ms khong duoc am."));
        }

        for (var i = 1; i <= 10; i++)
        {
            // Dừng ngay nếu client đã hủy hoặc đã quá deadline
            context.CancellationToken.ThrowIfCancellationRequested();

            var row = new TableRow
            {
                Step = i,
                Line = $"{request.Number} x {i} = {request.Number * i}"
            };

            await responseStream.WriteAsync(row, context.CancellationToken);
            Console.WriteLine($"[Server] da gui dong {i}: {row.Line}");

            if (request.DelayMs > 0)
            {
                await Task.Delay(request.DelayMs, context.CancellationToken);
            }
        }
    }
}

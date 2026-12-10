using CalcGrpc;
using Grpc.Core;

namespace CalcGrpc.Server.Services;

public sealed class CalculatorService : Calculator.CalculatorBase
{
    public override Task<CalculationReply> Add(BinaryOperationRequest request, ServerCallContext context) =>
        Reply(request.Left + request.Right, $"{request.Left} + {request.Right}");

    public override Task<CalculationReply> Subtract(BinaryOperationRequest request, ServerCallContext context) =>
        Reply(request.Left - request.Right, $"{request.Left} - {request.Right}");

    public override Task<CalculationReply> Multiply(BinaryOperationRequest request, ServerCallContext context) =>
        Reply(request.Left * request.Right, $"{request.Left} * {request.Right}");

    public override Task<CalculationReply> Divide(BinaryOperationRequest request, ServerCallContext context)
    {
        if (request.Right == 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Không thể chia cho 0"));
        return Reply(request.Left / request.Right, $"{request.Left} / {request.Right}");
    }

    public override async Task MultiplicationTable(TableRequest request, IServerStreamWriter<CalculationReply> responseStream, ServerCallContext context)
    {
        var from = request.From == 0 ? 1 : request.From;
        var to = request.To == 0 ? 10 : request.To;
        if (from > to) throw new RpcException(new Status(StatusCode.InvalidArgument, "from phải nhỏ hơn hoặc bằng to"));

        for (var i = from; i <= to; i++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            await responseStream.WriteAsync(new CalculationReply
            {
                Value = request.Number * i,
                Expression = $"{request.Number} x {i} = {request.Number * i}"
            });
            await Task.Delay(100, context.CancellationToken);
        }
    }

    private static Task<CalculationReply> Reply(double value, string expression) =>
        Task.FromResult(new CalculationReply { Value = value, Expression = expression });
}

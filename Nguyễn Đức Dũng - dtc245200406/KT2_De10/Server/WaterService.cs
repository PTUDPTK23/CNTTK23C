using Grpc.Core;
using WaterApi;

namespace Server;

public sealed class WaterService : Water.WaterBase
{
    private readonly WaterPublisher _publisher;

    public WaterService(WaterPublisher publisher)
    {
        _publisher = publisher;
    }

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Delivery location must not be empty."));
        }

        if (request.Bottles < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Bottle count must be at least 1."));
        }

        var receipt = new WaterReceipt(
            Code: "PN-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            Location: request.Location.Trim(),
            Bottles: request.Bottles);

        // Wait for the publish to finish before replying.
        await _publisher.PublishAsync(receipt, context.CancellationToken);

        return new WaterReply { ReceiptCode = receipt.Code };
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using Grpc.Core;
using RabbitMQ.Client;
using Water;

public sealed class WaterServiceImpl(IConnection connection) : WaterService.WaterServiceBase
{
    private const string QueueName = "office.water";

    public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.Location) || request.Bottles < 1)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Địa điểm phải có nội dung và số bình phải lớn hơn 0."));
        }

        var ticketId = Guid.NewGuid().ToString();
        var body = JsonSerializer.SerializeToUtf8Bytes(new WaterOrder
        {
            TicketId = ticketId,
            Location = request.Location,
            Bottles = request.Bottles
        });

        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false);
        await channel.BasicPublishAsync("", QueueName, body);

        return new WaterReply { TicketId = ticketId };
    }

    private sealed class WaterOrder
    {
        [JsonPropertyName("ticketId")]
        public string TicketId { get; init; } = "";

        [JsonPropertyName("location")]
        public string Location { get; init; } = "";

        [JsonPropertyName("bottles")]
        public int Bottles { get; init; }
    }
}

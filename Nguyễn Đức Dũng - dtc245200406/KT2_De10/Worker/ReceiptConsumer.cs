using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Worker;

public sealed class ReceiptConsumer : IAsyncBasicConsumer
{
    public ReceiptConsumer(IChannel channel)
    {
        Channel = channel;
    }

    public IChannel Channel { get; }

    public Task HandleBasicConsumeOkAsync(string consumerTag, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task HandleBasicCancelAsync(string consumerTag, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task HandleBasicCancelOkAsync(string consumerTag, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task HandleChannelShutdownAsync(object sender, ShutdownEventArgs args)
        => Task.CompletedTask;

    public async Task HandleBasicDeliverAsync(
        string consumerTag,
        ulong deliveryTag,
        bool redelivered,
        string exchange,
        string routingKey,
        IReadOnlyBasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        WaterReceipt? receipt;
        try
        {
            receipt = JsonSerializer.Deserialize<WaterReceipt>(body.Span, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (receipt is null || string.IsNullOrWhiteSpace(receipt.Code) || string.IsNullOrWhiteSpace(receipt.Location))
            {
                throw new JsonException("Receipt is missing required fields.");
            }
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            Console.WriteLine($"Phiếu không hợp lệ, đã từ chối: {Encoding.UTF8.GetString(body.Span)} ({ex.Message})");
            await Channel.BasicNackAsync(deliveryTag, multiple: false, requeue: false, cancellationToken);
            return;
        }

        try
        {
            Console.WriteLine($"Mã phiếu: {receipt.Code} | Địa điểm giao: {receipt.Location} | Số bình: {receipt.Bottles}");
            await Channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Lỗi khi xử lý phiếu {receipt.Code}: {ex.Message}");
            await Channel.BasicNackAsync(deliveryTag, multiple: false, requeue: false, cancellationToken);
        }
    }
}

public sealed record WaterReceipt(string Code, string Location, int Bottles);

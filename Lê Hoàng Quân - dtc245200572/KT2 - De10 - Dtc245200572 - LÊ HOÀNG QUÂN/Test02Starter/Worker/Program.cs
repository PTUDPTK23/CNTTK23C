using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = new UTF8Encoding(false);

const string queueName = "office.water";
var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    try
    {
        var order = JsonSerializer.Deserialize<WaterOrder>(delivery.Body.Span);
        if (order is null || string.IsNullOrWhiteSpace(order.TicketId) ||
            string.IsNullOrWhiteSpace(order.Location) || order.Bottles is null or < 1)
        {
            throw new JsonException("Phiếu thiếu dữ liệu hợp lệ.");
        }

        Console.WriteLine($"{order.TicketId} | {order.Location} | {order.Bottles}");
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
    }
    catch (JsonException exception)
    {
        Console.Error.WriteLine($"Phiếu JSON không hợp lệ: {exception.Message}");
        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(queue: queueName, autoAck: false, consumer: consumer);
Console.WriteLine($"Đang nhận phiếu từ queue {queueName}.");
await Task.Delay(Timeout.InfiniteTimeSpan);

internal sealed class WaterOrder
{
    [JsonPropertyName("ticketId")]
    public string? TicketId { get; init; }

    [JsonPropertyName("location")]
    public string? Location { get; init; }

    [JsonPropertyName("bottles")]
    public int? Bottles { get; init; }
}

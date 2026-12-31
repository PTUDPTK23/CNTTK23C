using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string queueName = "office.water";
var host = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
var factory = new ConnectionFactory { HostName = host };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(queueName, durable: false, exclusive: false, autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    try
    {
        var ticket = JsonSerializer.Deserialize<WaterTicket>(eventArgs.Body.Span)
            ?? throw new JsonException("JSON rong");

        Console.WriteLine($"Da nhan phieu {ticket.TicketCode}, dia diem: {ticket.Location}, so binh: {ticket.BottleCount}");
        await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        Console.Error.WriteLine($"JSON khong hop le: {ex.Message}");
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(queueName, autoAck: false, consumer);
Console.WriteLine($"Worker dang lang nghe queue {queueName}. Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

public sealed record WaterTicket(string TicketCode, string Location, int BottleCount);

using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

const string QueueName = "office.water";

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// YC7: worker tu khai bao nen chay truoc may chu duoc
await channel.QueueDeclareAsync(queue: QueueName, durable: true,
    exclusive: false, autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        var ticket = JsonSerializer.Deserialize<Ticket>(json)
                     ?? throw new JsonException("JSON rong");

        // YC8: ghi ra 1 dong console cho moi phieu
        Console.WriteLine(
            $"Phieu {ticket.TicketId}: dia diem {ticket.Location}, so binh {ticket.BottleCount}");

        // YC10: ghi xong thi moi ack
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (JsonException ex)
    {
        // YC10: JSON sai thi se tu choi, khong dua lai hang doi
        Console.WriteLine($"JSON sai: {ex.Message}");
        await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false);
    }
};

// YC10: tat auto-ack
await channel.BasicConsumeAsync(queue: QueueName, autoAck: false,
    consumer: consumer);

Console.WriteLine("Worker dang cho phieu. Ctrl+C de thoat.");
await Task.Delay(Timeout.Infinite);

public record Ticket(string TicketId, string Location, int BottleCount);

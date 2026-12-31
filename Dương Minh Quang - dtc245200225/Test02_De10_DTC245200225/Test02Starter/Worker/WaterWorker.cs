using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;

namespace OfficeWater;

public class WaterWorker : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(WaterTicket.QueueName, durable: true,
            exclusive: false, autoDelete: false, arguments: null, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, message) =>
        {
            WaterTicket? ticket;
            try
            {
                ticket = JsonSerializer.Deserialize<WaterTicket>(message.Body.Span);
            }
            catch (JsonException)
            {
                ticket = null;
            }

            if (ticket == null || string.IsNullOrWhiteSpace(ticket.TicketId)
                || string.IsNullOrWhiteSpace(ticket.Location) || ticket.BottleCount < 1)
            {
                await channel.BasicRejectAsync(message.DeliveryTag, requeue: false);
                return;
            }

            string location = ticket.Location.ReplaceLineEndings(" ");
            Console.WriteLine($"Mã phiếu: {ticket.TicketId} | Địa điểm: {location} | Số bình: {ticket.BottleCount}");
            await channel.BasicAckAsync(message.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(WaterTicket.QueueName, autoAck: false,
            consumer: consumer, cancellationToken: stoppingToken);
        Console.WriteLine("Đang chờ phiếu giao nước trên office.water...");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

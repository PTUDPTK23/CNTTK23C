using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<WaterWorker>();

using var host = builder.Build();
host.Run();

public class WaterTicket
{
    public string TicketId { get; set; } = "";
    public string Location { get; set; } = "";
    public int BottleCount { get; set; }
}

public class WaterWorker : BackgroundService
{
    private const string QueueName = "office.water";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (sender, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());

            try
            {
                var ticket = JsonSerializer.Deserialize<WaterTicket>(json);
                if (ticket == null || string.IsNullOrWhiteSpace(ticket.TicketId) ||
                    string.IsNullOrWhiteSpace(ticket.Location) || ticket.BottleCount < 1)
                {
                    throw new JsonException("Du lieu phieu khong hop le.");
                }

                Console.WriteLine($"Phieu: {ticket.TicketId} - Dia diem: {ticket.Location} - So binh: {ticket.BottleCount}");

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (JsonException)
            {
                Console.WriteLine("Loi JSON, tu choi thong diep (requeue=false).");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Loi xu ly: {ex.Message}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine("Worker dang cho nhan phieu tu office.water...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }
}

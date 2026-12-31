using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Worker.Models;

namespace Worker;

public sealed class WaterConsumerWorker(IConfiguration configuration) : BackgroundService
{
    public const string QueueName = "office.water";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string _hostName = configuration["RabbitMQ:HostName"] ?? "localhost";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        await using var connection = await factory.CreateConnectionAsync("WaterDelivery.Worker", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.Span);

            WaterTicketMessage? ticket;
            try
            {
                ticket = JsonSerializer.Deserialize<WaterTicketMessage>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine($"[Loi] JSON sai cu phap ({ex.Message}). Tu choi thong diep (requeue=false).");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            if (ticket is null ||
                string.IsNullOrWhiteSpace(ticket.TicketCode) ||
                string.IsNullOrWhiteSpace(ticket.DeliveryLocation) ||
                ticket.BottleCount < 1)
            {
                Console.Error.WriteLine($"[Loi] Noi dung phieu khong hop le. Tu choi thong diep (requeue=false): {json}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            Console.WriteLine(
                $"Ma phieu: {ticket.TicketCode} | Dia diem giao: {ticket.DeliveryLocation} | So binh: {ticket.BottleCount}");

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker dang lang nghe hang doi '{QueueName}' tai {_hostName}...");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}

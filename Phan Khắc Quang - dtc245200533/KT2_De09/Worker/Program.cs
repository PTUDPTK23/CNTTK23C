using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<ExamRoomWorker>();

using var host = builder.Build();
host.Run();

sealed record ExamRoomTicket(string TicketId, string RoomCode, int DeskCount);

sealed class ExamRoomWorker : BackgroundService
{
    private const string QueueName = "exam.rooms";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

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
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var ticket = JsonSerializer.Deserialize<ExamRoomTicket>(json, JsonOptions);

                if (ticket is null || string.IsNullOrWhiteSpace(ticket.TicketId) || string.IsNullOrWhiteSpace(ticket.RoomCode))
                {
                    Console.Error.WriteLine($"Từ chối thông điệp không hợp lệ (thiếu trường): {json}");
                    await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
                    return;
                }

                Console.WriteLine($"Mã phiếu: {ticket.TicketId} | Mã phòng: {ticket.RoomCode} | Số bàn: {ticket.DeskCount}");
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                Console.Error.WriteLine($"Lỗi giải mã JSON, từ chối thông điệp (requeue=false): {ex.Message}");
                await channel.BasicRejectAsync(ea.DeliveryTag, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"Worker đang lắng nghe hàng đợi '{QueueName}'...");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

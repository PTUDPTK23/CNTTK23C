using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton<IConnectionFactory>(_ => new ConnectionFactory
{
    HostName = "localhost"
});
builder.Services.AddHostedService<ExamRoomWorker>();

using var host = builder.Build();
await host.RunAsync();

public sealed record ExamRoomTicketMessage(string TicketId, string RoomCode, int DeskCount);

public sealed class ExamRoomWorker : BackgroundService
{
    private const string QueueName = "exam.rooms";
    private readonly IConnectionFactory _connectionFactory;
    private readonly ILogger<ExamRoomWorker> _logger;

    public ExamRoomWorker(IConnectionFactory connectionFactory, ILogger<ExamRoomWorker> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using IConnection connection = await _connectionFactory.CreateConnectionAsync(stoppingToken);
        await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            string rawJson = Encoding.UTF8.GetString(ea.Body.ToArray());

            try
            {
                ExamRoomTicketMessage? message = JsonSerializer.Deserialize<ExamRoomTicketMessage>(rawJson);
                if (message is null ||
                    string.IsNullOrWhiteSpace(message.TicketId) ||
                    string.IsNullOrWhiteSpace(message.RoomCode))
                {
                    throw new JsonException("Thiếu trường dữ liệu bắt buộc trong thông điệp JSON.");
                }

                Console.WriteLine(
                    $"[Worker] Xử lý phiếu: Mã phiếu={message.TicketId} | Mã phòng={message.RoomCode} | Số bàn={message.DeskCount}");

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Thông điệp JSON sai cú pháp, từ chối với requeue=false. Nội dung: {RawJson}", rawJson);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không mong muốn khi xử lý thông điệp, từ chối với requeue=false.");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("Worker đã sẵn sàng và đang lắng nghe hàng đợi {QueueName}...", QueueName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

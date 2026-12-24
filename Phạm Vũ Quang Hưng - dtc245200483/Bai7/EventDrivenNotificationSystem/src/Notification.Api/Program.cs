// ===== Bước 6: Notification.Api - nhận sự kiện submission.graded và lưu bộ nhớ (chưa gắn SignalR) =====
// Chạy: dotnet run --project src/Notification.Api (cổng 5300, xem Properties/launchSettings.json)
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<SubmissionGradedConsumer>();

var app = builder.Build();

app.MapGet("/", () => $"Notification.Api (Bai 7) {StudentInfo.Tag} dang chay.");

// GET: tra cứu sự kiện chấm xong mà Notification.Api đã nhận được
app.MapGet("/api/submissions/{submissionId:int}/notifications", (
    int submissionId,
    NotificationStore store) =>
{
    var notification = store.GetBySubmissionId(submissionId);
    return notification is null
        ? Results.NotFound()
        : Results.Ok(notification);
});

app.Run();

// Kho lưu kết quả trong bộ nhớ (đồng thời chống xử lý trùng theo SubmissionId)
public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _notifications = new();

    public bool SaveIfNew(SubmissionNotification notification) =>
        _notifications.TryAdd(notification.SubmissionId, notification);

    public SubmissionNotification? GetBySubmissionId(int submissionId) =>
        _notifications.GetValueOrDefault(submissionId);
}

// Dịch vụ nền tự bind hàng đợi riêng vào exchange sự kiện và nhận tin
public sealed class SubmissionGradedConsumer(
    IConfiguration configuration,
    NotificationStore store,
    ILogger<SubmissionGradedConsumer> logger) : BackgroundService
{
    private readonly string _hostName =
        configuration["RabbitMq:HostName"] ?? "localhost";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            if (gradedEvent is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            var notification = new SubmissionNotification(
                gradedEvent.SubmissionId,
                gradedEvent.StudentId,
                gradedEvent.Score,
                gradedEvent.Status,
                gradedEvent.GradedAt);

            if (!store.SaveIfNew(notification))
            {
                logger.LogInformation(
                    "{Tag} Bo qua su kien trung lap: submissionId={SubmissionId}",
                    StudentInfo.Tag, notification.SubmissionId);
                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
                return;
            }

            logger.LogInformation(
                "{Tag} Da nhan su kien submission.graded: submissionId={SubmissionId}, studentId={StudentId}, score={Score}, status={Status}",
                StudentInfo.Tag, notification.SubmissionId, notification.StudentId, notification.Score, notification.Status);

            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "{Tag} Notification.Api dang lang nghe queue={Queue} (key={Key})",
            StudentInfo.Tag, MessagingNames.NotificationQueue, MessagingNames.SubmissionGradedRoutingKey);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }
}

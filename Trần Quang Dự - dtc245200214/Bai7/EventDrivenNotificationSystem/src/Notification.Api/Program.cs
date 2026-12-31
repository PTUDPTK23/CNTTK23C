// ===== Bài 7 - PI 7.3: Notification.Api (cổng 5300) =====
// Tiêu thụ sự kiện SubmissionGradedEvent từ RabbitMQ exchange, lưu kết quả và phát real-time qua SignalR.
// Chạy: dotnet run --project src/Notification.Api
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<SubmissionEventConsumer>();

var app = builder.Build();

app.MapGet("/", () => $"Notification.Api (Bai 7) {StudentInfo.Tag} dang chay.");

app.MapGet("/api/submissions/{submissionId:int}/notifications", (
    int submissionId,
    NotificationStore store) =>
{
    var items = store.GetBySubmissionId(submissionId);
    return items.Count == 0
        ? Results.NotFound()
        : Results.Ok(items);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();

public sealed class SubmissionHub : Hub;

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, ConcurrentQueue<SubmissionNotification>> _notifications = new();

    public void Add(SubmissionNotification notification)
    {
        var queue = _notifications.GetOrAdd(
            notification.SubmissionId,
            _ => new ConcurrentQueue<SubmissionNotification>());
        queue.Enqueue(notification);
    }

    public IReadOnlyList<SubmissionNotification> GetBySubmissionId(int submissionId) =>
        _notifications.TryGetValue(submissionId, out var queue)
            ? queue.ToArray()
            : Array.Empty<SubmissionNotification>();
}

public sealed class SubmissionEventConsumer(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionHub> hubContext,
    ILogger<SubmissionEventConsumer> logger) : BackgroundService
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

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
            try
            {
                var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
                var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
                if (gradedEvent is null)
                {
                    await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                    return;
                }

                var notification = new SubmissionNotification(
                    gradedEvent.SubmissionId,
                    gradedEvent.StudentId,
                    gradedEvent.Score,
                    gradedEvent.Status,
                    gradedEvent.GradedAt);

                store.Add(notification);

                await hubContext.Clients.All.SendAsync(
                    "SubmissionGraded",
                    notification,
                    stoppingToken);

                logger.LogInformation(
                    "{Tag} Nhan su kien {RoutingKey} cho submission {SubmissionId} (score={Score}) va da day SignalR.",
                    StudentInfo.Tag,
                    MessagingNames.SubmissionGradedRoutingKey,
                    notification.SubmissionId,
                    notification.Score);

                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{Tag} Loi xu ly su kien tu RabbitMQ.", StudentInfo.Tag);
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: true, stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "{Tag} Notification.Api dang lang nghe queue {Queue}.",
            StudentInfo.Tag,
            MessagingNames.NotificationQueue);

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
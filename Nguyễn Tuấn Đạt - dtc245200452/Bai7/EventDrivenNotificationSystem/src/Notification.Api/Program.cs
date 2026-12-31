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
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    status = "running"
}));

app.MapGet("/api/submissions/{submissionId:int}/notifications", (
    int submissionId,
    NotificationStore store) =>
{
    var message = store.Get(submissionId);
    return message is null ? Results.NotFound() : Results.Ok(message);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId)
    {
        Console.WriteLine($"{StudentInfo.Tag} Ket noi {Context.ConnectionId} theo doi {SubmissionGroups.ForSubmission(submissionId)}");
        return Groups.AddToGroupAsync(
            Context.ConnectionId,
            SubmissionGroups.ForSubmission(submissionId));
    }
}

public static class SubmissionGroups
{
    public static string ForSubmission(int submissionId) =>
        $"submission:{submissionId}";
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    public SubmissionNotification Save(SubmissionGradedEvent gradedEvent)
    {
        var notification = new SubmissionNotification(
            gradedEvent.SubmissionId,
            gradedEvent.StudentId,
            gradedEvent.Score,
            gradedEvent.Status,
            gradedEvent.GradedAt);
        _items[gradedEvent.SubmissionId] = notification;
        return notification;
    }

    public SubmissionNotification? Get(int submissionId) =>
        _items.GetValueOrDefault(submissionId);
}

public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionHub> hubContext,
    IHostEnvironment hostEnvironment,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    private readonly string _logFilePath = Path.Combine(hostEnvironment.ContentRootPath, "notifications.jsonl");
    private readonly SemaphoreSlim _logWriteLock = new(1, 1);

    public override void Dispose()
    {
        _logWriteLock.Dispose();
        base.Dispose();
    }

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
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            SubmissionGradedEvent? gradedEvent;
            try
            {
                gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            }
            catch (JsonException)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            if (gradedEvent is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            var logLine = JsonSerializer.Serialize(gradedEvent) + Environment.NewLine;
            await _logWriteLock.WaitAsync(stoppingToken);
            try
            {
                await File.AppendAllTextAsync(_logFilePath, logLine, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{Tag} Loi ghi notifications.jsonl cho submission {SubmissionId}",
                    StudentInfo.Tag, gradedEvent.SubmissionId);
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }
            finally
            {
                _logWriteLock.Release();
            }

            var notification = store.Save(gradedEvent);

            await hubContext.Clients
                .Group(SubmissionGroups.ForSubmission(gradedEvent.SubmissionId))
                .SendAsync("SubmissionGraded", notification, stoppingToken);

            logger.LogInformation(
                "{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} -> da luu va gui SignalR nhom submission:{SubmissionId}",
                StudentInfo.Tag, gradedEvent.SubmissionId, gradedEvent.Score, gradedEvent.SubmissionId);

            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation("{Tag} Notification.Api dang nghe event {RoutingKey}",
            StudentInfo.Tag, MessagingNames.SubmissionGradedRoutingKey);

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}

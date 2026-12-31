using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Bai 8: tu kham cho HEALTHCHECK cua Docker (image aspnet khong co curl)
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.MapHealthChecks("/health");

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName,
    status = "running"
}));

app.MapGet("/api/submissions/{submissionId:int}/notifications", (int submissionId, NotificationStore store) =>
{
    var message = store.Get(submissionId);
    return message is null ? Results.NotFound() : Results.Ok(message);
});

app.MapHub<SubmissionHub>("/hubs/submissions");
app.Run();
return 0;

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId)
    {
        Console.WriteLine($"{StudentInfo.Tag} Ket noi {Context.ConnectionId} theo doi {SubmissionGroups.ForSubmission(submissionId)}");
        return Groups.AddToGroupAsync(Context.ConnectionId, SubmissionGroups.ForSubmission(submissionId));
    }
}

public static class SubmissionGroups
{
    public static string ForSubmission(int submissionId) => $"submission:{submissionId}";
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();
    public void Save(SubmissionNotification n) => _items[n.SubmissionId] = n;
    public SubmissionNotification? Get(int submissionId) => _items.GetValueOrDefault(submissionId);
}

public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionHub> hubContext,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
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
            exchange: MessagingNames.SubmissionEventsExchange, type: ExchangeType.Topic,
            durable: true, autoDelete: false, cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue, durable: true, exclusive: false,
            autoDelete: false, arguments: null, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var e = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
            if (e is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }
            var notification = new SubmissionNotification(
                e.SubmissionId, e.StudentId, e.Score, e.Status, e.GradedAt);
            store.Save(notification);
            await hubContext.Clients
                .Group(SubmissionGroups.ForSubmission(e.SubmissionId))
                .SendAsync("SubmissionGraded", notification, stoppingToken);
            logger.LogInformation(
                "{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} -> da gui SignalR nhom submission:{GroupId}",
                StudentInfo.Tag, e.SubmissionId, e.Score, e.SubmissionId);
            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false,
                cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue, autoAck: false,
            consumer: consumer, cancellationToken: stoppingToken);
        logger.LogInformation("{Tag} Notification.Api dang nghe event {RoutingKey}",
            StudentInfo.Tag, MessagingNames.SubmissionGradedRoutingKey);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}


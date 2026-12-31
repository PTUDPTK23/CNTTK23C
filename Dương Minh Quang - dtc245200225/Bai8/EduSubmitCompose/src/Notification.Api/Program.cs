using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using static EduSubmit.Contracts.MessagingNames;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<GradedSubscriber>();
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
app.MapGet("/api/submissions/{id:int}/notifications", (int id, NotificationStore store) =>
    store.Items.TryGetValue(id, out var item) ? Results.Ok(item) : Results.NotFound());
app.MapHub<SubmissionHub>("/hubs/submissions");

if (builder.Configuration.GetValue<bool>("EnableRestDemo"))
{
    app.MapPost("/notify", async (SubmissionGradedEvent evt, NotificationStore store) =>
    {
        await store.Receive(evt, "POST /notify");
        return Results.Ok();
    });
}
app.Run();
return 0;

public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int id)
    {
        Console.WriteLine($"{StudentInfo.Tag} Theo doi submission:{id}");
        return Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{id}");
    }
}

public sealed class NotificationStore(IHubContext<SubmissionHub> hub)
{
    private readonly SemaphoreSlim fileLock = new(1, 1);
    public ConcurrentDictionary<int, SubmissionNotification> Items { get; } = new();
    public async Task Receive(SubmissionGradedEvent evt, string source = "Nhan event submission.graded")
    {
        // Hai nguồn REST và RabbitMQ dùng chung một tệp.
        await fileLock.WaitAsync();
        try
        {
            await File.AppendAllTextAsync("notifications.jsonl",
                JsonSerializer.Serialize(evt) + Environment.NewLine);
        }
        finally { fileLock.Release(); }
        var item = new SubmissionNotification(evt.SubmissionId, evt.StudentId,
            evt.Score, evt.Status, evt.GradedAt);
        Items[evt.SubmissionId] = item;
        await hub.Clients.Group($"submission:{evt.SubmissionId}").SendAsync("SubmissionGraded", item);
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {source}: submission {evt.SubmissionId} score={evt.Score} -> SignalR");
    }
}

public sealed class GradedSubscriber(IConfiguration config, NotificationStore store) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = config["RabbitMq:HostName"] ?? "localhost",
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.ExchangeDeclareAsync(SubmissionEventsExchange, ExchangeType.Topic, true, false);
        await channel.QueueDeclareAsync(NotificationQueue, true, false, false);
        await channel.QueueBindAsync(NotificationQueue, SubmissionEventsExchange, SubmissionGradedRoutingKey);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(delivery.Body.Span)
                    ?? throw new JsonException("Su kien rong");
                await store.Receive(evt);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"{StudentInfo.Tag} Khong xu ly duoc: {error.Message}");
                await channel.BasicNackAsync(delivery.DeliveryTag, false, requeue: false);
                return;
            }
            await channel.BasicAckAsync(delivery.DeliveryTag, false);
        };
        await channel.BasicConsumeAsync(NotificationQueue, autoAck: false, consumer: consumer);
        Console.WriteLine($"{StudentInfo.Tag} Dang nghe {NotificationQueue}");
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}

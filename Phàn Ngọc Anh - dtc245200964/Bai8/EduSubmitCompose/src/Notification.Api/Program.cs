using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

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
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();
builder.Services.AddHealthChecks();   // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health");       // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api (Bai 8)",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName
}));

app.MapGet("/api/submissions/{id:int}/notifications", (int id, NotificationStore store) =>
{
    return store.TryGet(id, out var graded)
        ? Results.Ok(graded)
        : Results.NotFound(new { error = $"Chua co thong bao cham diem cho bai {id}" });
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
return 0;

public sealed class SubmissionHub : Hub
{
    public Task JoinSubmissionGroup(int submissionId)
        => Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{submissionId}");
}

public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionGradedEvent> _items = new();

    public void Save(SubmissionGradedEvent evt) => _items[evt.SubmissionId] = evt;

    public bool TryGet(int id, out SubmissionGradedEvent? evt) => _items.TryGetValue(id, out evt);
}

public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionHub> hubContext,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
{
    private IConnection? _connection;
    private IModel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hostName = configuration["RabbitMq:HostName"] ?? "localhost";
        var factory = new ConnectionFactory
        {
            HostName = hostName,
            DispatchConsumersAsync = true,
            AutomaticRecoveryEnabled = true
        };

        _connection = factory.CreateConnection($"Notification.Api-{StudentInfo.Mssv}");
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(RabbitMqNames.SubmissionEventsExchange, ExchangeType.Topic, durable: true);
        _channel.QueueDeclare(RabbitMqNames.NotificationQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(RabbitMqNames.NotificationQueue, RabbitMqNames.SubmissionEventsExchange, RabbitMqNames.SubmissionGradedRoutingKey);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                var graded = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
                if (graded is not null)
                {
                    store.Save(graded);
                    await hubContext.Clients
                        .Group($"submission:{graded.SubmissionId}")
                        .SendAsync("SubmissionGraded", graded, stoppingToken);

                    logger.LogInformation("{Tag} Da day thong bao SignalR cho submission {SubmissionId}, score={Score}",
                        StudentInfo.Tag, graded.SubmissionId, graded.Score);
                }
                _channel.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{Tag} Loi xu ly su kien graded", StudentInfo.Tag);
                _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        _channel.BasicConsume(RabbitMqNames.NotificationQueue, autoAck: false, consumer: consumer);
        logger.LogInformation("{Tag} Notification.Api dang lang nghe RabbitMQ tai {Host}", StudentInfo.Tag, hostName);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }
}

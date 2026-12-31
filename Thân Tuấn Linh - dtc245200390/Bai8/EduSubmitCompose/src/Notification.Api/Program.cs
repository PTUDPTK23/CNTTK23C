// ===== Bài 8 – PI 8.3: Notification.Api trong Docker Compose (nhận sự kiện + SignalR) =====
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

var rabbitHost = builder.Configuration["RabbitMq:HostName"] ?? "localhost";
builder.Services.AddSingleton(new NotificationStore());
builder.Services.AddSignalR();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();

app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"
app.Logger.LogInformation("{Tag} Notification.Api khoi dong. RabbitMQ={Host}, May={Machine}",
    StudentInfo.Tag, rabbitHost, Environment.MachineName);

app.MapGet("/", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    machine = Environment.MachineName,
    service = "Notification.Api",
    rabbitMq = rabbitHost
}));

app.MapGet("/api/submissions/{id:int}/notifications", (int id, NotificationStore store) =>
{
    var n = store.Find(id);
    return n is null ? Results.NotFound(new { error = $"Chua co thong bao cho bai nop {id}" }) : Results.Ok(n);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
return 0;

// ---- Lưu thông báo điểm trong bộ nhớ ----
public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionGraded> _items = new();
    public void Save(SubmissionGraded n) => _items[n.SubmissionId] = n;
    public SubmissionGraded? Find(int id) => _items.TryGetValue(id, out var n) ? n : null;
}

// ---- SignalR hub: máy khách theo dõi một bài nộp ----
public sealed class SubmissionHub : Hub
{
    public Task Watch(int submissionId) => Groups.AddToGroupAsync(Context.ConnectionId, $"submission:{submissionId}");
}

// ---- Nhận sự kiện submission.graded từ RabbitMQ, đẩy cho máy khách qua SignalR ----
public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration config, NotificationStore store, IHubContext<SubmissionHub> hub, ILogger<RabbitMqGradedEventSubscriber> logger)
    : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var host = config["RabbitMq:HostName"] ?? "localhost";
        var factory = new ConnectionFactory
        {
            HostName = host,
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var conn = await factory.CreateConnectionAsync(ct);
                await using var channel = await conn.CreateChannelAsync(cancellationToken: ct);
                await channel.ExchangeDeclareAsync(RabbitTopology.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
                await channel.QueueDeclareAsync(RabbitTopology.NotificationQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
                await channel.QueueBindAsync(RabbitTopology.NotificationQueue, RabbitTopology.Exchange, RabbitTopology.SubmissionGradedKey, cancellationToken: ct);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var graded = JsonSerializer.Deserialize<SubmissionGraded>(ea.Body.Span, JsonOptions)!;
                        store.Save(graded);
                        await hub.Clients.Group($"submission:{graded.SubmissionId}")
                            .SendAsync("SubmissionGraded", graded, ct);
                        logger.LogInformation("{Tag} Nhan su kien {Event}: submission {Id}, score={Score} -> da day SignalR",
                            StudentInfo.Tag, RabbitTopology.SubmissionGradedKey, graded.SubmissionId, graded.Score);
                        await channel.BasicAckAsync(ea.DeliveryTag, false, ct);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError("{Tag} Loi xu ly su kien: {Error}", StudentInfo.Tag, ex.Message);
                        await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true, ct);
                    }
                };
                await channel.BasicConsumeAsync(RabbitTopology.NotificationQueue, autoAck: false, consumer: consumer, cancellationToken: ct);
                logger.LogInformation("{Tag} Dang cho su kien tren hang doi {Queue}", StudentInfo.Tag, RabbitTopology.NotificationQueue);

                await Task.Delay(Timeout.Infinite, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                logger.LogWarning("{Tag} Mat ket noi RabbitMQ ({Error}), thu lai sau 2 giay...", StudentInfo.Tag, ex.Message);
                try { await Task.Delay(TimeSpan.FromSeconds(2), ct); } catch (OperationCanceledException) { break; }
            }
        }
    }
}

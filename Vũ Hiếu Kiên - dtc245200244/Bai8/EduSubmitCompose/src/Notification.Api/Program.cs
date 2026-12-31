// ===== Bài 7 – PI 7.3: Notification.Api = BÊN NHẬN SỰ KIỆN + CẦU NỐI SignalR (Mã nguồn 7.10–7.12) =====
// Hai vai trò trong một tiến trình:
//   (1) BackgroundService nghe RabbitMQ (service-to-service)
//   (2) SignalR hub đẩy thông báo tới máy khách (service-to-client)
// BT3: mỗi sự kiện nhận được ghi thêm một dòng JSON vào notifications.jsonl;
//      ghi tệp lỗi -> nack requeue=false (không đưa lại hàng đợi để tránh lặp vô hạn).
// Chạy: dotnet run --project src/Notification.Api   (cổng 5300)
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// ---- Bai 8: che do tu kham cho HEALTHCHECK cua Docker (image aspnet khong co curl) ----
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
builder.Services.AddHealthChecks();   // Bai 8 - Ma nguon 8.8

var app = builder.Build();

app.MapHealthChecks("/health");      // Bai 8: Docker hoi "con song khong?"

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName,
    status = "running"
}));

// Đọc lại thông báo đã nhận (để kiểm tra bằng requests.http)
app.MapGet("/api/submissions/{submissionId:int}/notifications", (
    int submissionId,
    NotificationStore store) =>
{
    var message = store.Get(submissionId);
    return message is null ? Results.NotFound() : Results.Ok(message);
});

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
return 0;

// ===== Mã nguồn 7.12: hub nhóm kết nối theo mã bài nộp =====
public sealed class SubmissionHub : Hub
{
    // Máy khách gọi WatchSubmission(24401) -> vào nhóm "submission:24401"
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
        ForSubmission(submissionId.ToString());

    public static string ForSubmission(string submissionId) =>
        $"submission:{submissionId}";
}

// Kho trong bộ nhớ (hệ thống thật: CSDL hoặc cache dùng chung)
public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    public void Save(SubmissionGradedEvent gradedEvent)
    {
        _items[gradedEvent.SubmissionId] = new SubmissionNotification(
            gradedEvent.SubmissionId,
            gradedEvent.StudentId,
            gradedEvent.Score,
            gradedEvent.Status,
            gradedEvent.GradedAt);
    }

    public SubmissionNotification? Get(int submissionId) =>
        _items.GetValueOrDefault(submissionId);
}

// ===== Mã nguồn 7.11: dịch vụ nền subscribe sự kiện chấm xong =====
public sealed class RabbitMqGradedEventSubscriber(
    IConfiguration configuration,
    NotificationStore store,
    IHubContext<SubmissionHub> hubContext,
    IHostEnvironment hostEnvironment,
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

        // (1) cùng exchange với worker
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        // (2) hàng đợi RIÊNG, BỀN (durable) -> tắt dịch vụ vẫn giữ sự kiện chờ
        await channel.QueueDeclareAsync(
            queue: MessagingNames.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        // (3) bind với routing key submission.graded
        await channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);

            if (gradedEvent is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            var notification = new SubmissionNotification(
                gradedEvent.SubmissionId,
                gradedEvent.StudentId,
                gradedEvent.Score,
                gradedEvent.Status,
                gradedEvent.GradedAt);

            // BT3: ghi nhật ký thông báo thành một dòng JSON (JSON Lines)
            try
            {
                var logPath = Path.Combine(hostEnvironment.ContentRootPath, "notifications.jsonl");
                var logLine = JsonSerializer.Serialize(new
                {
                    receivedAt = DateTimeOffset.UtcNow,
                    notification.SubmissionId,
                    notification.StudentId,
                    notification.Score,
                    notification.Status,
                    notification.GradedAt
                });
                await File.AppendAllTextAsync(logPath, logLine + Environment.NewLine, stoppingToken);
            }
            catch (Exception ex)
            {
                // Ghi tệp lỗi -> nack requeue=false (không requeue: tránh tin độc lặp vô hạn; giữ nguyên để xử lý sau)
                logger.LogError(ex, "{Tag} Ghi notifications.jsonl loi -> nack requeue=false", StudentInfo.Tag);
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false,
                    cancellationToken: stoppingToken);
                return;
            }

            store.Save(gradedEvent);

            // Chỉ nhóm đang theo dõi bài nộp này mới nhận
            await hubContext.Clients
                .Group(SubmissionGroups.ForSubmission(gradedEvent.SubmissionId))
                .SendAsync("SubmissionGraded", notification, stoppingToken);

            logger.LogInformation(
                "{Tag} Nhan event submission.graded: submission {SubmissionId} score={Score} -> da gui SignalR nhom submission:{SubmissionId}",
                StudentInfo.Tag, gradedEvent.SubmissionId, gradedEvent.Score, gradedEvent.SubmissionId);

            // Lưu + đẩy xong mới ack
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

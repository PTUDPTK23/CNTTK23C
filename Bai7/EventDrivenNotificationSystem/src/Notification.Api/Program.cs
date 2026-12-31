using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = WebApplication.CreateBuilder(args);

// 4 dòng đăng ký: SignalR, kho đọc lại, dịch vụ nền nghe RabbitMQ, hub
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    status = "running",
}));

app.MapGet("/api/submissions/{submissionId:int}/notifications",
    (int submissionId, NotificationStore store) =>
        store.Get(submissionId) is { } m ? Results.Ok(m) : Results.NotFound());

app.MapHub<SubmissionHub>("/hubs/submissions");

Console.WriteLine($"{RabbitMqConnection.Stamp()} Notification.Api chay tai http://localhost:5300");
app.Run();

/// <summary>Hub chỉ quản lý ai nghe bài nào. Việc GỬI do BackgroundService qua IHubContext.</summary>
public sealed class SubmissionHub : Hub
{
    public Task WatchSubmission(int submissionId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, SubmissionGroups.ForSubmission(submissionId));
}

/// <summary>Kho trong bộ nhớ: vừa đọc lại qua HTTP, vừa chống đẩy trùngSignalR.</summary>
public sealed class NotificationStore
{
    private readonly ConcurrentDictionary<int, SubmissionNotification> _items = new();

    /// <summary>Trả về true nếu đây là lần nhận đầu tiên của bài nộp này.</summary>
    public bool Save(SubmissionGradedEvent evt)
    {
        var notification = new SubmissionNotification(
            evt.SubmissionId,
            evt.StudentId,
            evt.Score,
            evt.Status,
            evt.GradedAt);

        return _items.TryAdd(evt.SubmissionId, notification);
    }

    public SubmissionNotification? Get(int submissionId) =>
        _items.TryGetValue(submissionId, out var item) ? item : null;
}

/// <summary>
/// Một tiến trình, hai vai: dịch vụ nền nghe RabbitMQ (submission.graded) và hub SignalR (:5300).
/// Hàng đợi bền (durable, không autoDelete) là lời giải cho câu hỏi 3 đầu giờ / PT2.
/// </summary>
public sealed class RabbitMqGradedEventSubscriber : BackgroundService
{
    private readonly IHubContext<SubmissionHub> _hubContext;
    private readonly NotificationStore _store;

    public RabbitMqGradedEventSubscriber(
        IHubContext<SubmissionHub> hubContext,
        NotificationStore store)
    {
        _hubContext = hubContext;
        _store = store;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await RabbitMqConnection.ConnectAsync("Notification.Api", stoppingToken);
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
        consumer.ReceivedAsync += async (_, ea) =>
        {
            SubmissionGradedEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(ea.Body.Span);
            }
            catch (JsonException)
            {
                // Tin hỏng: không requeue:true (sẽ lặp vô hạn), bỏ qua
                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
                return;
            }

            if (evt is null)
            {
                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
                return;
            }

            if (!_store.Save(evt))
            {
                Console.WriteLine($"{RabbitMqConnection.Stamp()} Bo qua trung lap: submission {evt.SubmissionId}");
                await channel.BasicAckAsync(ea.DeliveryTag, false);
                return;
            }

            var notification = _store.Get(evt.SubmissionId)!;

            // (1) lưu -> (2) đẩy SignalR theo nhóm -> (3) ack
            await _hubContext.Clients
                .Group(SubmissionGroups.ForSubmission(evt.SubmissionId))
                .SendAsync("SubmissionGraded", notification, stoppingToken);

            // BT3 (tùy chọn): đặt biến môi trường NOTIFICATIONS_JSONL=notifications.jsonl để bật
            await TryWriteJsonlAsync(notification);

            Console.WriteLine($"{RabbitMqConnection.Stamp()} Nhan event " +
                              $"{MessagingNames.SubmissionGradedRoutingKey}: submission {evt.SubmissionId} " +
                              $"score={evt.Score} -> da gui SignalR nhom {SubmissionGroups.ForSubmission(evt.SubmissionId)}");

            await channel.BasicAckAsync(ea.DeliveryTag, false);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"{RabbitMqConnection.Stamp()} Notification.Api dang nghe event " +
                          $"{MessagingNames.SubmissionGradedRoutingKey} (queue: {MessagingNames.NotificationQueue})");

        // Không bắt ngoại lệ ở đây: nếu broker chết, BackgroundService ném lỗi -> host dừng
        // (đúng hiện tượng slide 54; Bài 8 sẽ xử lý kết nối lại).
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private static async Task TryWriteJsonlAsync(SubmissionNotification notification)
    {
        var path = Environment.GetEnvironmentVariable("NOTIFICATIONS_JSONL");
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            await File.AppendAllTextAsync(path, JsonSerializer.Serialize(notification) + Environment.NewLine);
        }
        catch (IOException ex)
        {
            // BT3: ghi lỗi (hết đĩa) KHÔNG nack requeue:true -> lặp vô hạn.
            // Ghi log rồi vẫn ack (thực tế dùng dead-letter queue).
            Console.WriteLine($"{RabbitMqConnection.Stamp()} Ghi notifications.jsonl that bai: {ex.Message}");
        }
    }
}

using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices(services => services.AddHostedService<GradingWorkerService>())
    .Build();

await host.RunAsync();

/// <summary>
/// Worker vừa là consumer của hàng đợi công việc (Bài 6), vừa là publisher của exchange
/// sự kiện (Bài 7). Không gọi HTTP, không gọi gRPC, không biết Notification.Api tồn tại.
/// </summary>
public sealed class GradingWorkerService : BackgroundService
{
    // PT3 (slide 53): đổi tạm dòng này thành "submission.grade" (thiếu chữ d), chạy lại,
    // chụp ảnh PT3.png rồi SỬA LẠI đúng như cũ.
    private const string RoutingKeyToPublish = MessagingNames.SubmissionGradedRoutingKey;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await RabbitMqConnection.ConnectAsync("Grading.Worker", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Vùng 1: hàng đợi job (giữ nguyên Bài 6) + exchange sự kiện (MỚI)
        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            if (stoppingToken.IsCancellationRequested) return;

            GradingJobMessage? job;
            try
            {
                job = JsonSerializer.Deserialize<GradingJobMessage>(ea.Body.Span);
            }
            catch (JsonException)
            {
                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
                return;
            }

            if (job is null)
            {
                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
                return;
            }

            var score = Grade(job.AnswerText);
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); // giả lập chấm bài 2 giây

            var gradedEvent = new SubmissionGradedEvent(
                job.SubmissionId,
                job.AssignmentId,
                job.StudentId,
                score,
                "Graded",
                DateTimeOffset.UtcNow);

            // PHÁT TRƯỚC ...
            await PublishGradedEventAsync(channel, gradedEvent, RoutingKeyToPublish, stoppingToken);
            Console.WriteLine($"{RabbitMqConnection.Stamp()} Da cham submission {job.SubmissionId} " +
                              $"-> Da phat event {MessagingNames.SubmissionGradedRoutingKey} score={score}");

            // ... ACK SAU: nếu sập ở giữa thì job được giao lại (có thể trùng sự kiện, không mất)
            await channel.BasicAckAsync(ea.DeliveryTag, false);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.GradingQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"{RabbitMqConnection.Stamp()} Grading.Worker dang nghe {MessagingNames.GradingQueue}");

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dừng bình thường khi Ctrl+C
        }
    }

    private static async Task PublishGradedEventAsync(
        IChannel channel,
        SubmissionGradedEvent gradedEvent,
        string routingKey,
        CancellationToken cancellationToken)
    {
        // Vùng 2: publish vào exchange, KHÔNG vào hàng đợi cụ thể của ai
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15],
            Type = nameof(SubmissionGradedEvent),
            Persistent = true,
        };

        await channel.BasicPublishAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    private static int Grade(string answerText)
    {
        if (string.IsNullOrWhiteSpace(answerText)) return 0;
        var hash = Math.Abs(answerText.Trim().Sum(c => c) + answerText.Length * 3);
        return hash % 11;
    }
}

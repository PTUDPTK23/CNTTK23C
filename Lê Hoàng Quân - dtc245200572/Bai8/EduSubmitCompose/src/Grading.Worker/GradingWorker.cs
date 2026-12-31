using System.Text;
using System.Text.Json;
using EventDrivenNotificationSystem.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Grading.Worker;

public sealed class GradingWorker(IConfiguration configuration, ILogger<GradingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            // Bài 8: đọc RabbitMq:HostName từ cấu hình (biến môi trường RabbitMq__HostName); mặc định localhost
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
       ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
        };

        // BT3: kết nối lần đầu thất bại thì thử lại vài lần, chờ tăng dần (1, 2, 4, 8 giây) + ngẫu nhiên
        await using var connection = await ConnectWithRetryAsync(factory, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            stoppingToken);
        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 1, false, stoppingToken);
        logger.LogInformation(
            "{StudentTag} Grading worker listening on {Queue}",
            StudentInfo.Tag,
            MessagingNames.GradingQueue);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            SubmissionGradingJob? job;
            try
            {
                job = JsonSerializer.Deserialize<SubmissionGradingJob>(
                    Encoding.UTF8.GetString(delivery.Body.Span));
                if (job is null)
                    throw new JsonException("Grading job payload was empty.");
            }
            catch (JsonException exception)
            {
                logger.LogError(
                    exception,
                    "{StudentTag} Invalid grading job; rejecting message",
                    StudentInfo.Tag);
                await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                return;
            }

            try
            {
                logger.LogInformation(
                    "{StudentTag} Received SubmissionId {SubmissionId}; grading",
                    StudentInfo.Tag,
                    job.SubmissionId);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

                var gradedEvent = new SubmissionGradedEvent(
                    job.SubmissionId,
                    job.AssignmentId,
                    job.StudentId,
                    Grade(job),
                    "Graded",
                    DateTimeOffset.UtcNow);
                await channel.BasicPublishAsync(
                    exchange: MessagingNames.SubmissionEventsExchange,
                   routingKey: MessagingNames.SubmissionGradedRoutingKey,
                    mandatory: false,
                    basicProperties: new BasicProperties { Persistent = true },
                    body: Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent)),
                    cancellationToken: stoppingToken);
                logger.LogInformation(
                    "{StudentTag} SubmissionId {SubmissionId}: Score {Score}; event published with status {Status}",
                    StudentInfo.Tag,
                    job.SubmissionId,
                    gradedEvent.Score,
                    gradedEvent.Status);

                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                await channel.BasicNackAsync(delivery.DeliveryTag, false, true);
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "{StudentTag} Failed grading/publishing SubmissionId {SubmissionId}; requeueing",
                    StudentInfo.Tag,
                    job.SubmissionId);
                await channel.BasicNackAsync(delivery.DeliveryTag, false, true);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.GradingQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private const int MaxConnectAttempts = 5; // 1 lan dau + 4 lan thu lai (cho 1, 2, 4, 8 giay)

    private async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, CancellationToken stoppingToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await factory.CreateConnectionAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException && attempt < MaxConnectAttempts)
            {
                var delayMs = 1000 * (1 << (attempt - 1)) + Random.Shared.Next(0, 250);
                logger.LogWarning(
                    "{StudentTag} Thu ket noi RabbitMQ lan {Attempt} that bai. Thu lai sau {DelayMs} ms. Ly do: {Reason}",
                    StudentInfo.Tag,
                    attempt,
                    delayMs,
                    exception.Message);
                await Task.Delay(delayMs, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogCritical(
                    exception,
                    "{StudentTag} Khong ket noi duoc RabbitMQ sau {Max} lan thu; worker thoat (ma 1) de Docker khoi dong lai",
                    StudentInfo.Tag,
                    MaxConnectAttempts);
                Environment.ExitCode = 1; // de "restart: on-failure" cua Docker khoi dong lai worker
                throw;
            }
        }
    }

    private static decimal Grade(SubmissionGradingJob job) =>
        50 + job.Content.Length % 51;
}

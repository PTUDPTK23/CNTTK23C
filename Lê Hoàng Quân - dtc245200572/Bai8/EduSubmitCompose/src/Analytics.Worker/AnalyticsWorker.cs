using System.Text;
using System.Text.Json;
using EventDrivenNotificationSystem.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Analytics.Worker;

// BT4 (Phan 5): dich vu thu 5 - hang doi rieng, bind vao exchange edusubmit.submission.events
// voi routing key submission.graded; khong sua Grading.Worker.
public sealed class AnalyticsWorker(IConfiguration configuration, ILogger<AnalyticsWorker> logger) : BackgroundService
{
    public const string QueueName = "edusubmit.analytics.events";
    private const int MaxConnectAttempts = 5;

    private int _count;
    private decimal _totalScore;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
            ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
        };

        await using var connection = await ConnectWithRetryAsync(factory, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);
        await channel.QueueBindAsync(
            queue: QueueName,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 1, false, stoppingToken);
        logger.LogInformation(
            "{StudentTag} Analytics worker listening on {Queue} (exchange {Exchange}, routing key {RoutingKey})",
            StudentInfo.Tag,
            QueueName,
            MessagingNames.SubmissionEventsExchange,
            MessagingNames.SubmissionGradedRoutingKey);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            SubmissionGradedEvent? gradedEvent;
            try
            {
                gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(
                    Encoding.UTF8.GetString(delivery.Body.Span));
                if (gradedEvent is null)
                    throw new JsonException("Graded event payload was empty.");
            }
            catch (JsonException exception)
            {
                logger.LogError(
                    exception,
                    "{StudentTag} Invalid graded event; rejecting message",
                    StudentInfo.Tag);
                await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                return;
            }

            try
            {
                _count++;
                _totalScore += gradedEvent.Score;
                logger.LogInformation(
                    "{StudentTag} Analytics nhan SubmissionId {SubmissionId}: Score {Score}, Status {Status}; tong {Count} su kien, diem trung binh {Average:0.##}",
                    StudentInfo.Tag,
                    gradedEvent.SubmissionId,
                    gradedEvent.Score,
                    gradedEvent.Status,
                    _count,
                    _totalScore / _count);
                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                await channel.BasicNackAsync(delivery.DeliveryTag, false, true);
                throw;
            }
            catch (Exception exception)
            {
                _count--;
                _totalScore -= gradedEvent.Score;
                logger.LogError(
                    exception,
                    "{StudentTag} Failed to process analytics event for SubmissionId {SubmissionId}; requeueing",
                    StudentInfo.Tag,
                    gradedEvent.SubmissionId);
                await channel.BasicNackAsync(delivery.DeliveryTag, false, true);
            }
        };

        await channel.BasicConsumeAsync(
            queue: QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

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
                Environment.ExitCode = 1;
                throw;
            }
        }
    }
}

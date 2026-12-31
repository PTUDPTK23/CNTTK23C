using System.Text;
using System.Text.Json;
using EventDrivenNotificationSystem.Contracts;
using Microsoft.AspNetCore.SignalR;
using Notification.Api.Hubs;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification.Api.Services;

public sealed class RabbitMqGradedEventSubscriber(
    NotificationStore store,
    IConfiguration configuration,
    IHubContext<SubmissionHub> hubContext,
    ILogger<RabbitMqGradedEventSubscriber> logger) : BackgroundService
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
            cancellationToken: stoppingToken);
        await channel.QueueBindAsync(
            queue: MessagingNames.NotificationQueue,
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionGradedRoutingKey,
            cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 1, false, stoppingToken);
        logger.LogInformation(
            "{StudentTag} Subscribed to durable queue {Queue}",
            StudentInfo.Tag,
            MessagingNames.NotificationQueue);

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
                var notification = new SubmissionNotification(
                    gradedEvent.SubmissionId,
                    gradedEvent.StudentId,
                    gradedEvent.Score,
                    gradedEvent.Status,
                    gradedEvent.GradedAt);
                store.Save(notification);
                var group = SubmissionGroups.ForSubmission(notification.SubmissionId);
                await hubContext.Clients.Group(group).SendAsync(
                    "SubmissionGraded",
                    notification,
                    stoppingToken);
                logger.LogInformation(
                    "{StudentTag} SubmissionId {SubmissionId}: Score {Score}; notified group {Group}",
                    StudentInfo.Tag,
                    notification.SubmissionId,
                    notification.Score,
                    group);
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
                    "{StudentTag} Failed to store/send notification for SubmissionId {SubmissionId}; requeueing",
                    StudentInfo.Tag,
                    gradedEvent.SubmissionId);
                await channel.BasicNackAsync(delivery.DeliveryTag, false, true);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}

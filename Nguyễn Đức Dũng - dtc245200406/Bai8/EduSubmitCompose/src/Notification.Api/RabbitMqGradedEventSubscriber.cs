using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification.Api;

public sealed class RabbitMqGradedEventSubscriber : BackgroundService
{
    private readonly IHubContext<SubmissionHub> _hubContext;
    private readonly NotificationStore _store;
    private readonly string _hostName;

    public RabbitMqGradedEventSubscriber(IHubContext<SubmissionHub> hubContext, NotificationStore store, IConfiguration configuration)
    {
        _hubContext = hubContext;
        _store = store;
        // Bài 8: tên máy RabbitMQ lấy từ cấu hình RabbitMq:HostName (biến môi trường RabbitMq__HostName), mặc định localhost
        _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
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
            arguments: null,
            cancellationToken: stoppingToken);

        // Hang doi BEN rieng cua Notification.Api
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

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.Span);
                var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
                if (evt is null)
                {
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                var notification = new SubmissionNotification(
                    evt.SubmissionId, evt.StudentId, evt.Score, evt.Status, evt.GradedAt);

                // (1) luu lai de GET /api/submissions/{id}/notifications doc duoc
                _store.Save(notification);

                // (2) day qua SignalR toi nhom submission:{ma}
                var group = SubmissionGroups.ForSubmission(evt.SubmissionId);
                await _hubContext.Clients.Group(group).SendAsync("SubmissionGraded", notification);

                Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Nhan event {MessagingNames.SubmissionGradedRoutingKey}: submission {evt.SubmissionId} score={evt.Score} -> da gui SignalR nhom {group}");

                // (3) ack sau khi xu ly xong
                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{StudentInfo.Tag} Loi xu ly su kien: {ex.Message}");
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
            }
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"{StudentInfo.Tag} Notification.Api dang nghe event {MessagingNames.SubmissionGradedRoutingKey}");

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}

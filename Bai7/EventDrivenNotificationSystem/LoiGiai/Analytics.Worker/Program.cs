using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices(services => services.AddHostedService<AnalyticsWorkerService>())
    .Build();

await host.RunAsync();

/// <summary>
/// Bài tập 1 (BT1): thêm một dịch vụ mới chỉ bằng cách tạo hàng đợi riêng và bind
/// vào 2 routing key. KHÔNG sửa Submission.Api, Grading.Worker hay Notification.Api.
/// </summary>
public sealed class AnalyticsWorkerService : BackgroundService
{
    private int _received;
    private int _graded;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await RabbitMqConnection.ConnectAsync("Analytics.Worker", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.AnalyticsQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        foreach (var key in new[]
                 {
                     MessagingNames.SubmissionReceivedRoutingKey,
                     MessagingNames.SubmissionGradedRoutingKey,
                 })
        {
            await channel.QueueBindAsync(
                queue: MessagingNames.AnalyticsQueue,
                exchange: MessagingNames.SubmissionEventsExchange,
                routingKey: key,
                arguments: null,
                cancellationToken: stoppingToken);
        }

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            if (stoppingToken.IsCancellationRequested) return;

            var json = System.Text.Encoding.UTF8.GetString(ea.Body.Span);
            switch (ea.RoutingKey)
            {
                case MessagingNames.SubmissionReceivedRoutingKey:
                {
                    var evt = JsonSerializer.Deserialize<SubmissionReceivedEvent>(json);
                    if (evt is null) break;
                    var count = Interlocked.Increment(ref _received);
                    Console.WriteLine($"{RabbitMqConnection.Stamp()} {json}");
                    Console.WriteLine($"{RabbitMqConnection.Stamp()} Thong ke: da nhan {count} bai, " +
                                      $"da cham {Volatile.Read(ref _graded)} bai | submission {evt.SubmissionId} (received)");
                    break;
                }
                case MessagingNames.SubmissionGradedRoutingKey:
                {
                    var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
                    if (evt is null) break;
                    var count = Interlocked.Increment(ref _graded);
                    Console.WriteLine($"{RabbitMqConnection.Stamp()} {json}");
                    Console.WriteLine($"{RabbitMqConnection.Stamp()} Thong ke: da nhan {Volatile.Read(ref _received)} bai, " +
                                      $"da cham {count} bai | submission {evt.SubmissionId} score={evt.Score}");
                    break;
                }
            }

            await channel.BasicAckAsync(ea.DeliveryTag, false);
        };

        await channel.BasicConsumeAsync(
            queue: MessagingNames.AnalyticsQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine($"{RabbitMqConnection.Stamp()} Analytics.Worker dang nghe " +
                          $"{MessagingNames.SubmissionReceivedRoutingKey} + {MessagingNames.SubmissionGradedRoutingKey} " +
                          $"(queue: {MessagingNames.AnalyticsQueue})");

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Dừng bình thường
        }
    }
}

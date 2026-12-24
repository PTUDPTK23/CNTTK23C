using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
builder.Services.AddHostedService<NotificationConsumerService>();

var app = builder.Build();

app.MapGet("/", () => $"{StudentInfo.Tag} Notification.Api dang chay tren cong 5300 (SignalR hub: /hubs/notifications).");
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();

public sealed class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        Console.WriteLine($"{StudentInfo.Tag} [SignalR] Client da ket noi: {Context.ConnectionId}");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        Console.WriteLine($"{StudentInfo.Tag} [SignalR] Client da ngat ket noi: {Context.ConnectionId}");
        await base.OnDisconnectedAsync(exception);
    }
}

public sealed class NotificationConsumerService(IHubContext<NotificationHub> hubContext) : BackgroundService
{
    private readonly ConcurrentDictionary<string, byte> _processedIds = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var rabbitHost = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";

        var factory = new ConnectionFactory
        {
            HostName = rabbitHost,
            ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: EduSubmitTopology.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: EduSubmitTopology.NotificationQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: EduSubmitTopology.NotificationQueue,
            exchange: EduSubmitTopology.Exchange,
            routingKey: EduSubmitTopology.SubmissionGraded,
            arguments: null,
            cancellationToken: stoppingToken);

        Console.WriteLine($"{StudentInfo.Tag} Notification.Api dang lang nghe queue={EduSubmitTopology.NotificationQueue} (key={EduSubmitTopology.SubmissionGraded})");

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
            var evt = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);

            if (evt is null)
            {
                await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            if (!_processedIds.TryAdd(evt.EventId, 0))
            {
                Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Bo qua trung lap: {evt.EventId}");
                await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                return;
            }

            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Nhan diem bai {evt.SubmissionId} ({evt.Score} diem) -> day qua SignalR!");

            await hubContext.Clients.All.SendAsync("ReceiveNotification", evt, cancellationToken: stoppingToken);
            await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: EduSubmitTopology.NotificationQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
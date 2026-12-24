using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
var app = builder.Build();

app.MapHub<NotificationHub>("/hubs/notifications");

var hostName = Environment.GetEnvironmentVariable("RabbitMQ_HostName") ?? "localhost";
var hubContext = app.Services.GetRequiredService<IHubContext<NotificationHub>>();

_ = Task.Run(async () =>
{
    var factory = new ConnectionFactory
    {
        HostName = hostName,
        ClientProvidedName = $"Notification.Api-{StudentInfo.Mssv}"
    };

    await using var connection = await factory.CreateConnectionAsync();
    await using var channel = await connection.CreateChannelAsync();

    await channel.ExchangeDeclareAsync(BrokerNames.Exchange, ExchangeType.Topic, durable: true, autoDelete: false);
    await channel.QueueDeclareAsync(BrokerNames.NotificationQueue, durable: true, exclusive: false, autoDelete: false);
    await channel.QueueBindAsync(BrokerNames.NotificationQueue, BrokerNames.Exchange, RoutingKeys.SubmissionGraded);

    Console.WriteLine($"{StudentInfo.Tag} [Notification.Api] Dang lang nghe ket qua cham tu {BrokerNames.NotificationQueue}...");

    var consumer = new AsyncEventingBasicConsumer(channel);
    consumer.ReceivedAsync += async (_, ea) =>
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        var graded = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
        if (graded is not null)
        {
            Console.WriteLine($"{StudentInfo.Tag} [Notification.Api] Day SignalR cho bai #{graded.SubmissionId}: {graded.Score} diem");
            await hubContext.Clients.All.SendAsync("SubmissionGraded", graded);
        }

        await channel.BasicAckAsync(ea.DeliveryTag, false);
    };

    await channel.BasicConsumeAsync(BrokerNames.NotificationQueue, autoAck: false, consumer: consumer);
    await Task.Delay(Timeout.InfiniteTimeSpan);
});

app.Run("http://localhost:5002");

public sealed class NotificationHub : Hub { }
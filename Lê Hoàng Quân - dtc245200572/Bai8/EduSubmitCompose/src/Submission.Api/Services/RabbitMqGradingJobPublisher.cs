using System.Text;
using System.Text.Json;
using EventDrivenNotificationSystem.Contracts;
using RabbitMQ.Client;

namespace Submission.Api.Services;

public sealed class RabbitMqGradingJobPublisher(
    IConfiguration configuration,
    ILogger<RabbitMqGradingJobPublisher> logger) : IGradingJobPublisher, IHostedService, IAsyncDisposable
{
    private readonly SemaphoreSlim _publishLock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            // Bài 8: đọc RabbitMq:HostName từ cấu hình (biến môi trường RabbitMq__HostName); mặc định localhost
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
      ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"  };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await _channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
        logger.LogInformation(
            "{StudentTag} Connected to RabbitMQ; durable queue {Queue} is ready",
            StudentInfo.Tag,
            MessagingNames.GradingQueue);
    }

    public async Task PublishAsync(SubmissionGradingJob job, CancellationToken cancellationToken)
    {
        var channel = _channel ?? throw new InvalidOperationException("RabbitMQ publisher is not started.");
        await _publishLock.WaitAsync(cancellationToken);
        try
        {
            var properties = new BasicProperties { Persistent = true };
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: MessagingNames.GradingQueue,
                mandatory: true,
                basicProperties: properties,
                body: Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job)),
                cancellationToken: cancellationToken);
            logger.LogInformation(
                "{StudentTag} Published grading job for SubmissionId {SubmissionId}",
                StudentInfo.Tag,
                job.SubmissionId);
        }
        finally
        {
            _publishLock.Release();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync();
        if (_connection is not null)
            await _connection.DisposeAsync();
        _publishLock.Dispose();
    }
}

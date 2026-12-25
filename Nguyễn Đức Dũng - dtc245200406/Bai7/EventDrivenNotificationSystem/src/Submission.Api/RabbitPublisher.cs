using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

namespace Submission.Api;

public sealed class RabbitPublisher : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    private async Task<IChannel> EnsureChannelAsync()
    {
        if (_channel is not null && _channel.IsOpen) return _channel;

        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };
        _connection = await factory.CreateConnectionAsync();
        _channel = await _connection.CreateChannelAsync();

        // Hang doi cong viec cua Bai 6 (giu nguyen)
        await _channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        // Exchange su kien (BT1: phat them submission.received)
        await _channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null);

        return _channel;
    }

    public async Task PublishJobAsync(GradingJobMessage job)
    {
        await _gate.WaitAsync();
        try
        {
            var channel = await EnsureChannelAsync();
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = $"JOB-{StudentInfo.Last4}-{job.SubmissionId}",
                Type = nameof(GradingJobMessage),
                Persistent = true
            };
            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: MessagingNames.GradingQueue,
                mandatory: false,
                basicProperties: properties,
                body: body);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task PublishReceivedAsync(SubmissionReceivedEvent evt)
    {
        await _gate.WaitAsync();
        try
        {
            var channel = await EnsureChannelAsync();
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15],
                Type = nameof(SubmissionReceivedEvent),
                Persistent = true
            };
            await channel.BasicPublishAsync(
                exchange: MessagingNames.SubmissionEventsExchange,
                routingKey: MessagingNames.SubmissionReceivedRoutingKey,
                mandatory: false,
                basicProperties: properties,
                body: body);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        _gate.Dispose();
    }
}

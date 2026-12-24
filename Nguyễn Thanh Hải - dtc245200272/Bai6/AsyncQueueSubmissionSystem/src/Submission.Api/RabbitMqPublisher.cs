using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

namespace Submission.Api;

public sealed class RabbitMqPublisher(string hostName)
{
    public async Task PublishAsync(GradingJobMessage message, CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory { HostName = hostName };
        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = message.SubmissionId.ToString(),
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}

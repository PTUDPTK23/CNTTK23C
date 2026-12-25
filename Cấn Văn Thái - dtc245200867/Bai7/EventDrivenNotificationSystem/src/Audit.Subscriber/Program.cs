using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "192.168.119.128";
const string AuditQueueName = "edusubmit.audit.submission-graded";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Audit.Subscriber-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

await channel.QueueDeclareAsync(
    queue: AuditQueueName,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.QueueBindAsync(
    queue: AuditQueueName,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var gradedEvent = JsonSerializer.Deserialize<SubmissionGradedEvent>(json);
    if (gradedEvent is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    Console.WriteLine(
        $"{StudentInfo.Tag} [AUDIT] [{DateTime.Now:HH:mm:ss}] Ghi log: submission={gradedEvent.SubmissionId}, student={gradedEvent.StudentId}, score={gradedEvent.Score}, status={gradedEvent.Status}");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: AuditQueueName,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Audit.Subscriber dang nghe event {MessagingNames.SubmissionGradedRoutingKey} tren queue {AuditQueueName}.");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

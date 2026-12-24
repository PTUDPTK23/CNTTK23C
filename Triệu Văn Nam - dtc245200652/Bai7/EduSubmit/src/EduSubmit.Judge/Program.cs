using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

var eventId = $"GRD-{StudentInfo.Last4}-{Guid.NewGuid().ToString("N")[..6]}";
var evt = new SubmissionGradedEvent(
    EventId: eventId,
    SubmissionId: "SUB-1001",
    StudentId: StudentInfo.Mssv,
    ProblemCode: "EDUSUB-73",
    Score: 100,
    Verdict: "AC",
    Version: "1.0",
    GradedAt: DateTimeOffset.UtcNow
);

var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
var props = new BasicProperties
{
    MessageId = evt.EventId,
    Type = MessagingNames.SubmissionGraded,
    ContentType = "application/json",
    Persistent = true
};

await channel.BasicPublishAsync(
    exchange: MessagingNames.Exchange,
    routingKey: MessagingNames.SubmissionGraded,
    mandatory: false,
    basicProperties: props,
    body: body);

Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da phat {evt.EventId} ({evt.SubmissionId} -> {evt.Verdict} {evt.Score})");
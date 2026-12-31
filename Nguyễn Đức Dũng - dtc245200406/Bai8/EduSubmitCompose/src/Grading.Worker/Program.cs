using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Bài 8: tên máy RabbitMQ lấy từ biến môi trường RabbitMq__HostName (chữ RabbitMq đúng hoa thường)
var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost",
    Port = 5672,
    UserName = "guest",
    Password = "guest",
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Vung 1: hang doi job (giu nguyen Bai 6) + exchange su kien (MOI)
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);
Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang cho job trong queue {MessagingNames.GradingQueue}...");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.Span);
        var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
        if (job is null)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        int score = Grade(job.AnswerText);
        await Task.Delay(TimeSpan.FromSeconds(2));   // gia lap cham bai

        var gradedEvent = new SubmissionGradedEvent(
            job.SubmissionId, job.AssignmentId, job.StudentId,
            score, "Graded", DateTimeOffset.UtcNow);

        // Vung 2: PHAT su kien vao exchange (khong vao hang doi cu the)
        await PublishGradedEventAsync(channel, gradedEvent);

        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event {MessagingNames.SubmissionGradedRoutingKey}.");

        // Chi ACK sau khi da phat xong su kien
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{StudentInfo.Tag} Loi cham bai: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
    }
};

await channel.BasicConsumeAsync(queue: MessagingNames.GradingQueue, autoAck: false, consumer: consumer);
await Task.Delay(Timeout.InfiniteTimeSpan);

static int Grade(string answerText)
{
    if (string.IsNullOrWhiteSpace(answerText)) return 0;
    return Math.Clamp(answerText.Trim().Length / 20, 0, 10);
}

static async Task PublishGradedEventAsync(IChannel channel, SubmissionGradedEvent gradedEvent)
{
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = $"EVT-{StudentInfo.Last4}-{Guid.NewGuid():N}"[..15],
        Type = nameof(SubmissionGradedEvent),
        Persistent = true
    };
    await channel.BasicPublishAsync(
        exchange: MessagingNames.SubmissionEventsExchange,
        routingKey: MessagingNames.SubmissionGradedRoutingKey,
        mandatory: false,
        basicProperties: properties,
        body: body);
}

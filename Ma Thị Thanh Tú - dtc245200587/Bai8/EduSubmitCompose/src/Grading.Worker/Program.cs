using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};

// BT3: Retry kết nối RabbitMQ với exponential backoff (1, 2, 4, 8 giây) + jitter ngẫu nhiên
await using var connection = await ConnectWithRetryAsync(factory, rabbitMqHostName);
await using var channel = await connection.CreateChannelAsync();

// Hàng đợi CÔNG VIỆC - giữ nguyên Bài 6
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Vùng 1b: MỚI - exchange SỰ KIỆN kiểu Topic (worker không khai báo hàng đợi nào của bên nhận)
await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    var job = JsonSerializer.Deserialize<GradingJobMessage>(json);

    if (job is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var score = Grade(job.AnswerText);
    await Task.Delay(TimeSpan.FromSeconds(2));   // giả lập chấm 2 giây

    var gradedEvent = new SubmissionGradedEvent(
        job.SubmissionId,
        job.AssignmentId,
        job.StudentId,
        score,
        "Graded",
        DateTimeOffset.UtcNow);

    // PHÁT sự kiện TRƯỚC, ACK job SAU: nếu sập ở giữa, job được giao lại -> không mất kết quả
    await PublishGradedEventAsync(channel, gradedEvent);

    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event submission.graded.");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang nghe job va se phat event submission.graded.");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung worker.");
await Task.Delay(Timeout.InfiniteTimeSpan);

// Vùng 2: publish sự kiện vào EXCHANGE (không phải vào hàng đợi cụ thể)
static async Task PublishGradedEventAsync(IChannel channel, SubmissionGradedEvent gradedEvent)
{
    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
    var properties = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = gradedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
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

static int Grade(string answerText)
{
    var normalized = answerText.Trim();
    return normalized.Length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
}

// BT3: kỹ thuật retry tăng dần (1s, 2s, 4s, 8s) + jitter ngẫu nhiên khi kết nối RabbitMQ ban đầu thất bại
static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, string hostName, int maxRetries = 4)
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            var conn = await factory.CreateConnectionAsync();
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da ket noi RabbitMQ ({hostName}) o lan thu {attempt}.");
            return conn;
        }
        catch (Exception ex) when (attempt <= maxRetries)
        {
            var baseMs = (1 << (attempt - 1)) * 1000;          // 1000, 2000, 4000, 8000 ms
            var jitterMs = Random.Shared.Next(100, 500);       // cộng nhiễu ngẫu nhiên (jitter)
            var delayMs = baseMs + jitterMs;
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Ket noi RabbitMQ ({hostName}) that bai lan {attempt}/{maxRetries + 1}. Thu lai sau {delayMs} ms. Ly do: {ex.GetType().Name}");
            await Task.Delay(delayMs);
        }
    }
}
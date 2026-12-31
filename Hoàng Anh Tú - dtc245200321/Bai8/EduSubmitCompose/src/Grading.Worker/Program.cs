// ===== Bài 7 – PI 7.3: Grading.Worker – nhận JOB (như Bài 6) rồi PHÁT SỰ KIỆN khi chấm xong (Mã nguồn 7.9) =====
// Worker KHÔNG gọi Notification.Api (không HTTP, không gRPC). Worker chỉ publish "submission.graded"
// lên topic exchange; ai quan tâm thì tự bind hàng đợi của mình vào.
// Chạy: dotnet run --project src/Grading.Worker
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

// ===== Bài 8 – BT3: thử lại kết nối RabbitMQ lần đầu với backoff tăng dần (1, 2, 4, 8 s) + jitter =====
await using var connection = await ConnectWithRetryAsync(factory, rabbitMqHostName);
await using var channel = await connection.CreateChannelAsync();

// Vùng 1a: hàng đợi CÔNG VIỆC – giữ nguyên Bài 6
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Vùng 1b: MỚI – exchange SỰ KIỆN kiểu Topic (worker không khai báo hàng đợi nào của bên nhận)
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
    await Task.Delay(TimeSpan.FromSeconds(2)); // giả lập chấm 2 giây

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

static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, string hostName)
{
    const int maxRetries = 4; // 1 lần đầu + 4 lần thử lại (chờ ~1s, ~2s, ~4s, ~8s + jitter)
    for (var attempt = 0; ; attempt++)
    {
        try
        {
            var conn = await factory.CreateConnectionAsync();
            if (attempt > 0)
                Console.WriteLine($"{StudentInfo.Tag} Ket noi RabbitMQ ({hostName}) thanh cong o lan thu {attempt + 1}.");
            return conn;
        }
        catch (Exception ex) when (attempt < maxRetries)
        {
            var baseDelayMs = (int)Math.Pow(2, attempt) * 1000; // 1000, 2000, 4000, 8000
            var jitterMs = Random.Shared.Next(-baseDelayMs / 4, baseDelayMs / 4 + 1);
            var delayMs = baseDelayMs + jitterMs;
            Console.WriteLine(
                $"{StudentInfo.Tag} Ket noi RabbitMQ ({hostName}) that bai (lan {attempt + 1}/{maxRetries + 1}). Thu lai sau {delayMs} ms. Ly do: {ex.GetType().Name}");
            await Task.Delay(delayMs);
        }
    }
}

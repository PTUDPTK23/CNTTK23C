// ===== Bài 8 – BT4: Analytics.Worker – dịch vụ thống kê đăng ký cùng exchange sự kiện (không sửa Grading.Worker) =====
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory
{
    HostName = rabbitMqHostName,
    ClientProvidedName = $"Analytics.Worker-{StudentInfo.Mssv}"
};

await using var connection = await ConnectWithRetryAsync(factory, rabbitMqHostName);
await using var channel = await connection.CreateChannelAsync();

// Khai báo cùng exchange Topic với Grading.Worker và Notification.Api
await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

// Hàng đợi RIÊNG, BỀN (durable) cho dịch vụ thống kê Analytics
await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// Bind vào exchange edusubmit.submission.events với routing key submission.graded
await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey);

var totalCount = 0;
var totalScore = 0;
var minScore = int.MaxValue;
var maxScore = int.MinValue;
var statsLock = new Lock();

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

    int count, min, max;
    double avg;
    lock (statsLock)
    {
        totalCount++;
        totalScore += gradedEvent.Score;
        if (gradedEvent.Score < minScore) minScore = gradedEvent.Score;
        if (gradedEvent.Score > maxScore) maxScore = gradedEvent.Score;
        count = totalCount;
        avg = (double)totalScore / totalCount;
        min = minScore;
        max = maxScore;
    }

    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Analytics: nhan submission {gradedEvent.SubmissionId} (student={gradedEvent.StudentId}, score={gradedEvent.Score}) | Tong={count}, DiemTB={avg:F2}, CaoNhat={max}, ThapNhat={min}");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe event {MessagingNames.SubmissionGradedRoutingKey} tren hang doi {MessagingNames.AnalyticsQueue}.");
await Task.Delay(Timeout.InfiniteTimeSpan);

static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, string hostName, int maxRetries = 4)
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            var conn = await factory.CreateConnectionAsync();
            Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Analytics da ket noi RabbitMQ ({hostName}) o lan thu {attempt}.");
            return conn;
        }
        catch (Exception ex) when (attempt <= maxRetries)
        {
            var baseMs = (1 << (attempt - 1)) * 1000;
            var jitterMs = Random.Shared.Next(100, 500);
            var delayMs = baseMs + jitterMs;
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Analytics ket noi RabbitMQ ({hostName}) that bai lan {attempt}/{maxRetries + 1}. Thu lai sau {delayMs} ms. Ly do: {ex.GetType().Name}");
            await Task.Delay(delayMs);
        }
    }
}

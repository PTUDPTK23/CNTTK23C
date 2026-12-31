using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// Grading.Worker — CONSUMER của EduSubmit (Mã nguồn 6.12 + lời giải mở rộng + BT1/BT4).
// Console, KHÔNG mở cổng HTTP, KHÔNG dùng Host; nối ra RabbitMQ và chấm bài ở nền.
// Cấu hình qua biến môi trường:
//   RabbitMQ__HostName     (mặc định localhost)
//   WORKER_NAME            (mặc định W1)
//   GRADING_DELAY_SECONDS  (mặc định 2)
//   API_BASE_URL           (mặc định http://localhost:5000) — báo kết quả PUT .../result
//   PUBLISH_EVENTS         (mặc định true) — phát SubmissionGraded vào fanout exchange (BT4)

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var parsedDelay) && parsedDelay >= 0
    ? parsedDelay
    : 2;
var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL") ?? "http://localhost:5000";
var publishEvents = (Environment.GetEnvironmentVariable("PUBLISH_EVENTS") ?? "true") is not ("false" or "0");

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

// Khai báo hàng đợi bền vững, cùng tham số với Submission.Api.
await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

// BT4: fanout exchange để phát sự kiện SubmissionGraded cho các dịch vụ quan tâm (Bài 7).
if (publishEvents)
{
    await channel.ExchangeDeclareAsync(
        exchange: MessagingNames.EventsExchange,
        type: ExchangeType.Fanout,
        durable: true,
        autoDelete: false,
        arguments: null);
}

using var http = new HttpClient
{
    BaseAddress = new Uri(apiBaseUrl),
    Timeout = TimeSpan.FromSeconds(5)
};

var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // không thoát ngay: đóng kênh gọn để thông điệp chưa ack quay lại hàng đợi
    stopping.Cancel();
};

var consumer = new AsyncEventingBasicConsumer(channel);
var totalDone = 0;

consumer.ReceivedAsync += async (_, ea) =>
{
    var bodyText = Encoding.UTF8.GetString(ea.Body.Span);
    var job = TryDeserialize(bodyText);
    if (job is null)
    {
        Console.WriteLine($"[{Now()}] [{workerName}] Thong diep hong, tu choi (nack, requeue=false): {bodyText}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    var redelivered = ea.Redelivered ? " GIAO LAI" : string.Empty;
    Console.WriteLine($"[{Now()}] [{workerName}] Nhan #{job.SubmissionId} (priority={job.Priority}){redelivered}, cham {delaySeconds}s...");

    // Chấm bài: giả lập thời gian xử lý dài (mặc định 2 giây).
    var score = Grade(job.AnswerText);
    try
    {
        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stopping.Token);
    }
    catch (OperationCanceledException)
    {
        // Đang chấm thì worker bị tắt: CHƯA ack -> đóng kênh, broker trả thông điệp về Ready để giao lại.
        Console.WriteLine($"[{Now()}] [{workerName}] Dung giua chung #{job.SubmissionId} (chua ack) -> thong diep quay lai hang doi.");
        return;
    }

    // Lời giải mở rộng: báo kết quả về API. API tắt -> nack requeue=true để thử lại sau.
    try
    {
        var payload = JsonSerializer.Serialize(new GradeResultRequest(score, workerName));
        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var response = await http.PutAsync($"/api/submissions/{job.SubmissionId}/result", content, stopping.Token);
        response.EnsureSuccessStatusCode();
    }
    catch (OperationCanceledException)
    {
        return; // chưa ack, thông điệp sẽ được giao lại
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[{Now()}] [{workerName}] Khong bao duoc ket qua #{job.SubmissionId} cho API ({ex.Message}) -> nack, requeue=true");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
        return;
    }

    var done = Interlocked.Increment(ref totalDone);
    Console.WriteLine($"[{Now()}] [{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority} (tong {done})");

    // Chỉ ack SAU KHI chấm xong và báo được kết quả.
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);

    // BT4 / Bài 7: phát sự kiện vào fanout exchange (best-effort, lỗi không làm mất việc đã ack).
    if (publishEvents)
    {
        try
        {
            var evt = new SubmissionGradedEvent(
                job.SubmissionId, job.AssignmentId, job.StudentId, score, workerName, job.Priority, DateTimeOffset.UtcNow);
            var evtBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
            var props = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = $"graded-{job.SubmissionId}",
                Persistent = true
            };
            await channel.BasicPublishAsync(
                exchange: MessagingNames.EventsExchange,
                routingKey: string.Empty,
                mandatory: false,
                basicProperties: props,
                body: evtBody);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{Now()}] [{workerName}] Khong phat duoc su kien #{job.SubmissionId}: {ex.Message}");
        }
    }
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Grading.Worker ({workerName}) dang lang nghe hang doi {MessagingNames.GradingQueue} tai {hostName}.");
Console.WriteLine($"Bao ket qua ve {apiBaseUrl}; phat su kien fanout: {publishEvents}.");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, stopping.Token);
}
catch (OperationCanceledException)
{
    // Dừng gọn: thoát khỏi using -> đóng channel/connection; thông điệp chưa ack tự quay lại hàng đợi.
}

Console.WriteLine($"[{workerName}] Dung worker: da cham {Volatile.Read(ref totalDone)} bai.");

static GradingJobMessage? TryDeserialize(string json)
{
    try
    {
        return JsonSerializer.Deserialize<GradingJobMessage>(json);
    }
    catch (JsonException)
    {
        return null;
    }
}

// Quy tắc chấm của giáo trình: độ dài câu trả lời quyết định điểm.
static int Grade(string? answerText)
{
    var length = answerText?.Length ?? 0;
    return length >= 80 ? 10 : length >= 40 ? 8 : length >= 12 ? 6 : 3;
}

static string Now() => DateTime.Now.ToString("HH:mm:ss");

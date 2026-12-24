using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var workerName = Environment.GetEnvironmentVariable("WORKER_NAME") ?? "W1";
// Mặc định dùng đúng tên hàng đợi trong hợp đồng; có thể ghi đè để làm thí nghiệm "gõ sai tên hàng đợi".
var queueName = Environment.GetEnvironmentVariable("GRADING_QUEUE") ?? MessagingNames.GradingQueue;
var delaySeconds = int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var parsedDelay)
    && parsedDelay >= 0 ? parsedDelay : 2;
var prefetch = int.TryParse(Environment.GetEnvironmentVariable("PREFETCH_COUNT"), out var parsedPrefetch)
    && parsedPrefetch >= 0 ? parsedPrefetch : 1;
var autoAck = string.Equals(Environment.GetEnvironmentVariable("AUTO_ACK"), "true", StringComparison.OrdinalIgnoreCase);

var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL");
if (string.IsNullOrWhiteSpace(apiBaseUrl))
{
    apiBaseUrl = "http://localhost:5000";
}
var reportResult = !string.Equals(apiBaseUrl, "off", StringComparison.OrdinalIgnoreCase);

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(queueName, durable: true,
    exclusive: false, autoDelete: false, arguments: null);

// Chia việc công bằng giữa nhiều worker: mỗi worker chỉ giữ tối đa 1 thông điệp chưa ack.
if (!autoAck && prefetch > 0)
{
    await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: (ushort)Math.Min(prefetch, ushort.MaxValue), global: false);
}

using var http = new HttpClient
{
    Timeout = TimeSpan.FromSeconds(3)
};
if (reportResult)
{
    http.BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/");
}

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // không thoát ngay để kịp nhả thông điệp chưa ack
    cts.Cancel();
};

var totalDone = 0;
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    GradingJobMessage? job;
    try
    {
        job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    }
    catch (JsonException)
    {
        job = null;
    }

    if (job is null)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Thong diep hong, tu choi (nack, requeue=false): {json}");
        if (!autoAck)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        }
        return;
    }

    var redelivered = ea.Redelivered ? " GIAO LAI," : string.Empty;
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Nhan #{job.SubmissionId} (priority={job.Priority}){redelivered} cham {delaySeconds}s...");

    try
    {
        if (delaySeconds > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token);
        }
    }
    catch (OperationCanceledException)
    {
        // Worker bị dừng giữa chừng khi chưa ack: không ack -> đóng kênh, broker giao lại cho worker khác.
        var consequence = autoAck
            ? "autoAck=true nen thong diep da bi xoa khoi hang doi -> MAT BAI!"
            : "KHONG ack, thong diep se duoc giao lai.";
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Dung giua chung khi dang cham #{job.SubmissionId} -> {consequence}");
        return;
    }

    // Chấm xong MỚI ack (đặt ack trước Task.Delay là rủi ro mất bài nếu worker sập).
    var score = Grade(job.AnswerText);
    var total = Interlocked.Increment(ref totalDone);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority} (tong {total})");

    if (reportResult && !cts.IsCancellationRequested)
    {
        try
        {
            using var response = await http.PutAsJsonAsync($"api/submissions/{job.SubmissionId}/result",
                new GradingResultRequest(score, workerName), cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Khong bao duoc ket qua ve API (HTTP {(int)response.StatusCode}); van ack.");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Khong bao duoc ket qua ve API ({ex.GetType().Name}); van ack.");
        }
    }

    if (!autoAck)
    {
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
};

await channel.BasicConsumeAsync(queueName, autoAck: autoAck, consumer: consumer, cancellationToken: cts.Token);

Console.WriteLine($"Grading.Worker {workerName} dang lang nghe hang doi {queueName} (prefetch={prefetch}, delay={delaySeconds}s, autoAck={autoAck}).");
Console.WriteLine("Nhan Ctrl+C de dung worker.");

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    // Host dừng theo Ctrl+C.
}

// Chờ handler đang dở (nếu có) kịp ghi log / nhả thông điệp trước khi đóng kết nối.
await Task.Delay(TimeSpan.FromMilliseconds(300));

Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Dung worker. Tong da cham: {totalDone}");
Console.WriteLine($"Grading.Worker {workerName} da dung.");

static int Grade(string answerText) => answerText.Length switch
{
    >= 80 => 10,
    >= 40 => 8,
    >= 12 => 6,
    _ => 3
};

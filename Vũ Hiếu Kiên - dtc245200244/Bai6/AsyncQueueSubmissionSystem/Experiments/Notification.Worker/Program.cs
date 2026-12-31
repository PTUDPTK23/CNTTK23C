using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// BT4: Notification.Worker nghe CÙNG hàng đợi edusubmit.grading.jobs với Grading.Worker.
// Vì một hàng đợi chỉ chia việc cho các consumer (competing consumers), nó sẽ LẤY MẤT
// một phần thông điệp chấm bài, ghi nhật ký rồi ack mà không chấm -> bài kẹt Processing.
var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("Notification.Worker");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true,
    exclusive: false, autoDelete: false, arguments: null);
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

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
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [Notification] Thong diep hong, tu choi (nack, requeue=false): {json}");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [Notification] Ghi nhat ky: submission {job.SubmissionId} cua {job.StudentId}");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer: consumer, cancellationToken: cts.Token);
Console.WriteLine($"Notification.Worker dang lang nghe CUNG hang doi {MessagingNames.GradingQueue}.");
Console.WriteLine("Canh bao: no la competing consumer, se lay mat mot phan bai cham! Nhan Ctrl+C de dung.");

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    // Dừng bình thường.
}

Console.WriteLine("Notification.Worker da dung.");

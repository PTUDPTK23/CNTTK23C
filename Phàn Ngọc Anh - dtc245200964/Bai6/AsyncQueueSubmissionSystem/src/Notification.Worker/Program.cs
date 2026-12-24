using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

// BT4: Minh hoa tinh huong Notification.Worker nghe CHUNG hang doi voi Grading.Worker
// Ket qua: hai ben se CHIA NHAU thong diep (competing consumers), khien cac bai ma Notification.Worker
// lay mat se khong bao gio duoc Grading.Worker cham.

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";

var factory = new ConnectionFactory { HostName = rabbitMqHostName };
await using var connection = await factory.CreateConnectionAsync("Notification.Worker");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var job = JsonSerializer.Deserialize<GradingJobMessage>(Encoding.UTF8.GetString(ea.Body.Span));
    if (job is null)
    {
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [Notification] Ghi nhat ky submission {job.SubmissionId} cua {job.StudentId} (priority={job.Priority})");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Notification.Worker dang lang nghe CUNG hang doi {MessagingNames.GradingQueue} (BT4).");
Console.WriteLine("Nhan Ctrl+C de dung.");

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("[Notification] Da dung.");
}

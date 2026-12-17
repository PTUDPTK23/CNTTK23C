using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

var factory = new ConnectionFactory { HostName = rabbitMqHostName };
await using var connection = await factory.CreateConnectionAsync("Notification.Worker");
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var job = JsonSerializer.Deserialize<GradingJobMessage>(Encoding.UTF8.GetString(ea.Body.Span));
    if (job is not null)
    {
        Console.WriteLine($"[Notification] Ghi nhat ky: submission {job.SubmissionId} cua {job.StudentId}");
    }
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"Notification.Worker dang lang nghe cung hang doi '{MessagingNames.GradingQueue}'.");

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
}

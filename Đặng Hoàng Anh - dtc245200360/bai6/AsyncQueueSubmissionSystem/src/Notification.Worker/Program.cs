// BT4: co tinh nghe CUNG hang doi voi Grading.Worker de quan sat competing consumers
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync("Notification.Worker");
await using var channel = await connection.CreateChannelAsync();
await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true,
    exclusive: false, autoDelete: false, arguments: null);
await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var job = JsonSerializer.Deserialize<GradingJobMessage>(Encoding.UTF8.GetString(ea.Body.Span));
    Console.WriteLine($"[Notification] Ghi nhat ky: submission {job?.SubmissionId} cua {job?.StudentId}");
    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(MessagingNames.GradingQueue, autoAck: false, consumer: consumer);
Console.WriteLine("[Notification] Dang lang nghe. Nhan Ctrl+C de dung.");
await Task.Delay(Timeout.InfiniteTimeSpan);

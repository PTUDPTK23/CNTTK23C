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

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdown.Cancel(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => shutdown.Cancel();

await using var connection = await ConnectWithRetryAsync(factory, rabbitMqHostName, shutdown.Token);
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: MessagingNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false);

await channel.QueueDeclareAsync(
    queue: MessagingNames.AnalyticsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionReceivedRoutingKey);

await channel.QueueBindAsync(
    queue: MessagingNames.AnalyticsQueue,
    exchange: MessagingNames.SubmissionEventsExchange,
    routingKey: MessagingNames.SubmissionGradedRoutingKey);

var receivedCount = 0;
var gradedCount = 0;

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);
    if (string.IsNullOrWhiteSpace(json))
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    try
    {
        using var document = JsonDocument.Parse(json);
    }
    catch (JsonException)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (eventArgs.RoutingKey == MessagingNames.SubmissionReceivedRoutingKey)
    {
        Interlocked.Increment(ref receivedCount);
    }
    else if (eventArgs.RoutingKey == MessagingNames.SubmissionGradedRoutingKey)
    {
        Interlocked.Increment(ref gradedCount);
    }

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] {eventArgs.RoutingKey}  {json}");
    Console.WriteLine($"{StudentInfo.Tag}     Thong ke: da nhan {Volatile.Read(ref receivedCount)} bai, da cham {Volatile.Read(ref gradedCount)} bai");

    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.AnalyticsQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"{StudentInfo.Tag} Analytics.Worker dang nghe {MessagingNames.SubmissionReceivedRoutingKey} + {MessagingNames.SubmissionGradedRoutingKey}");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de dung worker.");
try { await Task.Delay(Timeout.InfiniteTimeSpan, shutdown.Token); }
catch (OperationCanceledException) { }

static async Task<IConnection> ConnectWithRetryAsync(ConnectionFactory factory, string hostName, CancellationToken ct)
{
    int[] baseDelaysSeconds = [1, 2, 4, 8];
    for (var attempt = 0; ; attempt++)
    {
        try
        {
            var conn = await factory.CreateConnectionAsync(ct);
            if (attempt > 0)
            {
                Console.WriteLine(
                    $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Analytics.Worker ket noi RabbitMQ ({hostName}) thanh cong sau {attempt} lan thu lai.");
            }
            return conn;
        }
        catch (Exception ex) when (attempt < baseDelaysSeconds.Length && ex is not OperationCanceledException)
        {
            var jitterMs = Random.Shared.Next(0, 500);
            var delayMs = baseDelaysSeconds[attempt] * 1000 + jitterMs;
            Console.WriteLine(
                $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Analytics.Worker ket noi RabbitMQ ({hostName}) that bai (lan {attempt + 1}/{baseDelaysSeconds.Length}): {ex.GetType().Name}. Thu lai sau {delayMs} ms...");
            await Task.Delay(delayMs, ct);
        }
    }
}

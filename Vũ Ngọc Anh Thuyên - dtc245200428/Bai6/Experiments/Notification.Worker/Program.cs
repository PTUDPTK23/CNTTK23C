using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [Notification] Nhan Ctrl+C, dang dung...");
    cts.Cancel();
};

var handledCount = 0;

try
{
    var factory = new ConnectionFactory
    {
        HostName = hostName,
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };

    await using var connection = await factory.CreateConnectionAsync("Notification.Worker", cts.Token);
    await using var channel = await connection.CreateChannelAsync(cancellationToken: cts.Token);

    await channel.QueueDeclareAsync(
        queue: MessagingNames.GradingQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null,
        cancellationToken: cts.Token);

    await channel.BasicQosAsync(
        prefetchSize: 0,
        prefetchCount: 1,
        global: false,
        cancellationToken: cts.Token);

    var consumer = new AsyncEventingBasicConsumer(channel);
    consumer.ReceivedAsync += async (_, ea) =>
    {
        var rawJson = Encoding.UTF8.GetString(ea.Body.Span);
        GradingJobMessage? job;

        try
        {
            job = JsonSerializer.Deserialize<GradingJobMessage>(rawJson);
        }
        catch (JsonException)
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [Notification] Thong diep JSON hong -> NACK (requeue=false): {rawJson}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        if (job is null)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        var count = Interlocked.Increment(ref handledCount);
        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss}] [Notification] Ghi nhat ky: submission {job.SubmissionId} cua {job.StudentId} (priority={job.Priority}) -> ACK (tong {count})");

        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    };

    var consumerTag = await channel.BasicConsumeAsync(
        queue: MessagingNames.GradingQueue,
        autoAck: false,
        consumer: consumer,
        cancellationToken: cts.Token);

    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] [Notification] THI NGHIEM BT4: dang nghe CUNG hang doi '{MessagingNames.GradingQueue}' tai {hostName}.");
    Console.WriteLine("Nhan Ctrl+C de dung Notification.Worker sau khi thu nghiem.");

    try
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
    }
    catch (OperationCanceledException)
    {
        // Graceful shutdown
    }
    finally
    {
        try
        {
            if (channel.IsOpen)
            {
                await channel.BasicCancelAsync(consumerTag);
            }
        }
        catch
        {
            // Ignore shutdown cancel errors
        }

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss}] [Notification] Da dung. Tong so thong diep da lay mat va ACK: {Volatile.Read(ref handledCount)}.");
    }

    return 0;
}
catch (BrokerUnreachableException ex)
{
    Console.Error.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] [Notification] [LOI] {ex.GetType().Name}: Khong the ket noi RabbitMQ tai '{hostName}': {ex.Message}");
    return 1;
}

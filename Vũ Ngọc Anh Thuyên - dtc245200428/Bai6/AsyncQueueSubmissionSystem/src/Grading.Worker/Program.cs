using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName")
    ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
    ?? "localhost";

var workerName = Environment.GetEnvironmentVariable("WORKER_NAME");
if (string.IsNullOrWhiteSpace(workerName))
{
    workerName = "W1";
}

var delaySeconds = 2;
if (int.TryParse(Environment.GetEnvironmentVariable("GRADING_DELAY_SECONDS"), out var parsedDelay) && parsedDelay >= 0)
{
    delaySeconds = parsedDelay;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{workerName}] Nhan tin hieu dung (Ctrl+C)...");
    cts.Cancel();
};

var gradedCount = 0;

try
{
    var factory = new ConnectionFactory
    {
        HostName = hostName,
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
        TopologyRecoveryEnabled = true
    };

    await using var connection = await factory.CreateConnectionAsync($"Grading.Worker-{workerName}", cts.Token);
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
                $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Thong diep JSON hong -> NACK (requeue=false): {rawJson}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        if (job is null || string.IsNullOrWhiteSpace(job.StudentId) || string.IsNullOrWhiteSpace(job.AnswerText))
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Thong diep thieu du lieu -> NACK (requeue=false): {rawJson}");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        var redeliveredText = ea.Redelivered ? " GIAO LAI" : string.Empty;
        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Nhan #{job.SubmissionId} (student={job.StudentId}, priority={job.Priority}){redeliveredText}, cham {delaySeconds}s...");

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token);

            var score = Grade(job.AnswerText);
            var total = Interlocked.Increment(ref gradedCount);

            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, priority={job.Priority}{(ea.Redelivered ? ", GIAO LAI" : string.Empty)} (tong {total})");

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Dung giua chung khi dang cham #{job.SubmissionId} -> chua ACK, broker se giao lai.");
        }
        catch (Exception ex)
        {
            var shouldRequeue = !ea.Redelivered;
            Console.Error.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Loi cham #{job.SubmissionId}: {ex.Message} -> NACK (requeue={shouldRequeue})");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: shouldRequeue);
        }
    };

    var consumerTag = await channel.BasicConsumeAsync(
        queue: MessagingNames.GradingQueue,
        autoAck: false,
        consumer: consumer,
        cancellationToken: cts.Token);

    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Grading.Worker dang lang nghe hang doi '{MessagingNames.GradingQueue}' tai {hostName} (delay={delaySeconds}s, prefetch=1).");
    Console.WriteLine("Nhan Ctrl+C de dung worker.");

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
            $"[{DateTime.Now:HH:mm:ss}] [{workerName}] Da dung Grading.Worker. Tong so bai da cham: {Volatile.Read(ref gradedCount)}.");
    }

    return 0;
}
catch (BrokerUnreachableException ex)
{
    Console.Error.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] [{workerName}] [LOI] {ex.GetType().Name}: Khong the ket noi RabbitMQ tai '{hostName}': {ex.Message}");
    return 1;
}

static int Grade(string answerText)
{
    var length = answerText.Trim().Length;
    return length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
}

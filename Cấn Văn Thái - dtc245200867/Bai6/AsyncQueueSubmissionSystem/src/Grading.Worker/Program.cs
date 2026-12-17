using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "192.168.119.128";
var workerName = Environment.GetEnvironmentVariable("Worker__Name") ?? "G1";

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true,
    NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: EduSubmitQueues.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false);

Console.WriteLine($"[{workerName}] Grading.Worker dang cho viec tai '{EduSubmitQueues.GradingQueue}' ({hostName})...");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    try
    {
        var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
        if (job is null)
        {
            Console.WriteLine($"[{workerName}] Thong diep rong -> nack (bo qua)");
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        Console.WriteLine($"[{workerName}] Nhan bai #{job.SubmissionId} (SV: {job.StudentId}, Bai: {job.AssignmentId}) -> dang cham 3s...");
        await Task.Delay(3000);

        var score = string.IsNullOrWhiteSpace(job.AnswerText) ? 0 : Math.Min(10, 5 + job.AnswerText.Length / 10.0);
        Console.WriteLine($"[{workerName}] Cham xong bai #{job.SubmissionId}: {score:0.0} diem -> ack");

        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[{workerName}] Loi xu ly message: {ex.Message} -> nack");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: EduSubmitQueues.GradingQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine("Nhan Enter de dung worker.");
Console.ReadLine();

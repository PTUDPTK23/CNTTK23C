using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var rabbitMqHostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "192.168.119.128";

var factory = new ConnectionFactory { HostName = rabbitMqHostName };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: EduSubmitQueues.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

Console.WriteLine($"Grading.Worker dang lang nghe '{EduSubmitQueues.GradingQueue}' tai {rabbitMqHostName}...");

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.Span);
    try
    {
        var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
        if (job is null)
        {
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        var score = Grade(job.AnswerText);
        await Task.Delay(TimeSpan.FromSeconds(2)); // gia lap cham
        Console.WriteLine($"Da cham submission {job.SubmissionId}: score={score}, student={job.StudentId}, assignment={job.AssignmentId}");
        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi xu ly message: {ex.Message} -> nack");
        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
    }
};

await channel.BasicConsumeAsync(
    queue: EduSubmitQueues.GradingQueue,
    autoAck: false,
    consumer: consumer);

await Task.Delay(Timeout.InfiniteTimeSpan);

static int Grade(string? answerText)
{
    var len = answerText?.Trim().Length ?? 0;
    if (len >= 80) return 10;
    if (len >= 40) return 8;
    if (len >= 12) return 6;
    return 3;
}

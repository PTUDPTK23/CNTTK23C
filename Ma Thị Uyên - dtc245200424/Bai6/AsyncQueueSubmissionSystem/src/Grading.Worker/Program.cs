
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    UserName = "guest",
    Password = "guest"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync(
    queue: MessagingNames.GradingQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

Console.WriteLine("Grading Worker dang cho bai nop...");

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (_, ea) =>
{
    try
    {
        var json = Encoding.UTF8.GetString(ea.Body.ToArray());

        var job = JsonSerializer.Deserialize<GradingJobMessage>(json);

        if (job is null)
            throw new Exception("Thong diep khong hop le.");

        Console.WriteLine($"Dang cham bai: {job.SubmissionId}");
        Console.WriteLine($"Sinh vien: {job.StudentId}");
        Console.WriteLine($"Bai tap: {job.AssignmentId}");

        await Task.Delay(2000);

        int score = job.AnswerText.Length >= 80 ? 10 :
                    job.AnswerText.Length >= 40 ? 8 :
                    job.AnswerText.Length >= 12 ? 6 : 3;

        Console.WriteLine($"Ket qua: {score}/10");
        Console.WriteLine($"Da cham xong bai: {job.SubmissionId}");
        Console.WriteLine("--------------------------------");

        await channel.BasicAckAsync(ea.DeliveryTag, false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Loi xu ly: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, false, false);
    }
};

await channel.BasicConsumeAsync(
    queue: MessagingNames.GradingQueue,
    autoAck: false,
    consumer: consumer);

await Task.Delay(Timeout.Infinite);

// ===== Bài 8 – PI 8.3: Grading.Worker trong Docker Compose =====
// Chấm bài bất đồng bộ: nhận job từ hàng đợi edusubmit.grading.jobs, chấm, phát sự kiện submission.graded.
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    static async Task<int> Main()
    {
        var host = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
        Console.WriteLine($"{StudentInfo.Tag} Grading.Worker khoi dong. RabbitMQ={host}, May={Environment.MachineName}");

        var factory = new ConnectionFactory
        {
            HostName = host,
            ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
        };

        while (true)
        {
            try
            {
                await using var conn = await factory.CreateConnectionAsync();
                await using var channel = await conn.CreateChannelAsync();
                await channel.ExchangeDeclareAsync(RabbitTopology.Exchange, ExchangeType.Topic, durable: true);
                await channel.QueueDeclareAsync(RabbitTopology.GradingQueue, durable: true, exclusive: false, autoDelete: false);
                await channel.QueueBindAsync(RabbitTopology.GradingQueue, RabbitTopology.Exchange, RabbitTopology.SubmissionCreatedKey);
                await channel.BasicQosAsync(0, 1, false);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var job = JsonSerializer.Deserialize<GradingJob>(ea.Body.Span, JsonOptions)!;
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {StudentInfo.Tag} Nhan job submission {job.SubmissionId} (assignment {job.AssignmentId}), bat dau cham...");
                        await Task.Delay(TimeSpan.FromSeconds(2)); // giả lập chấm bài ~2 giây
                        var score = Score(job.AnswerText);
                        var graded = new SubmissionGraded(job.SubmissionId, job.StudentId, job.AssignmentId, score, "Graded", DateTimeOffset.Now);
                        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(graded, JsonOptions));
                        var props = new BasicProperties { DeliveryMode = DeliveryModes.Persistent, ContentType = "application/json" };
                        await channel.BasicPublishAsync(RabbitTopology.Exchange, RabbitTopology.SubmissionGradedKey, mandatory: true, basicProperties: props, body: body);
                        await channel.BasicAckAsync(ea.DeliveryTag, false);
                        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {StudentInfo.Tag} Da cham xong submission {job.SubmissionId}: score={score}, phat su kien {RabbitTopology.SubmissionGradedKey}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"{StudentInfo.Tag} Loi cham bai: {ex.Message}");
                        await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true);
                    }
                };
                await channel.BasicConsumeAsync(RabbitTopology.GradingQueue, autoAck: false, consumer: consumer);
                Console.WriteLine($"{StudentInfo.Tag} Dang cho job tren hang doi {RabbitTopology.GradingQueue}");

                await Task.Delay(Timeout.Infinite);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{StudentInfo.Tag} Mat ket noi RabbitMQ ({ex.Message}), thu lai sau 2 giay...");
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }

    // Điểm đơn giản, ổn định: câu trả lời càng đủ ý càng cao (5–10), câu mẫu 9 từ -> 8 điểm.
    private static int Score(string answer) => 5 + Math.Min(5, answer.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 3);
}

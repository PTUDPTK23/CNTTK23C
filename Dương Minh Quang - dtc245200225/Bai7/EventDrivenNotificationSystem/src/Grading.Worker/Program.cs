using System.Net.Http.Json;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using static EduSubmit.Contracts.MessagingNames;

var factory = new ConnectionFactory
{
    HostName = Environment.GetEnvironmentVariable("RabbitMQ__HostName") ?? "localhost",
    ClientProvidedName = $"Grading.Worker-{StudentInfo.Mssv}"
};
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true));
await channel.QueueDeclareAsync(GradingQueue, true, false, false);
await channel.BasicQosAsync(0, 1, false);
await channel.ExchangeDeclareAsync(SubmissionEventsExchange, ExchangeType.Topic, true, false);

var key = args.Contains("--wrong-key") ? "submission.grade" : SubmissionGradedRoutingKey;
var direct = args.Contains("--rest");
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, delivery) =>
{
    GradingJobMessage? job;
    try { job = JsonSerializer.Deserialize<GradingJobMessage>(delivery.Body.Span); }
    catch (JsonException) { job = null; }
    if (job is null || string.IsNullOrWhiteSpace(job.AnswerText))
    {
        await channel.BasicNackAsync(delivery.DeliveryTag, false, false);
        return;
    }

    int score = job.AnswerText.Trim().Length switch
    {
        >= 80 => 10, >= 40 => 8, >= 12 => 6, _ => 3
    };
    await Task.Delay(2000);
    var result = new SubmissionGradedEvent(job.SubmissionId, job.AssignmentId,
        job.StudentId, score, "Graded", DateTimeOffset.UtcNow);
    if (direct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("http://localhost:5300/notify", result);
            response.EnsureSuccessStatusCode();
            Console.WriteLine($"{StudentInfo.Tag} POST /notify -> {(int)response.StatusCode}, submission {job.SubmissionId}");
            await channel.BasicAckAsync(delivery.DeliveryTag, false);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            Console.Error.WriteLine($"{StudentInfo.Tag} POST /notify loi: {error.Message}. Tu choi job {job.SubmissionId}.");
            await channel.BasicNackAsync(delivery.DeliveryTag, false, requeue: false);
        }
        return;
    }

    // Chờ RabbitMQ xác nhận đã nhận sự kiện rồi mới ack job.
    var props = new BasicProperties
    {
        ContentType = "application/json", Persistent = true,
        MessageId = job.SubmissionId.ToString(), Type = nameof(SubmissionGradedEvent)
    };
    try
    {
        await channel.BasicPublishAsync(SubmissionEventsExchange, key, false,
            props, JsonSerializer.SerializeToUtf8Bytes(result));
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"{StudentInfo.Tag} Phat that bai: {error.Message}");
        if (channel.IsOpen) await channel.BasicNackAsync(delivery.DeliveryTag, false, true);
        return;
    }
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da cham submission {job.SubmissionId}: score={score}. Da phat event {key}.");
    await channel.BasicAckAsync(delivery.DeliveryTag, false);
};
await channel.BasicConsumeAsync(GradingQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Grading.Worker dang nghe {GradingQueue} -> {(direct ? "POST /notify" : key)}");
await Task.Delay(Timeout.Infinite);

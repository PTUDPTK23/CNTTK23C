using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    student = StudentInfo.Mssv,
    status = "running",
}));

app.MapPost("/api/submissions", async (SubmitSubmissionRequest? request, SubmissionStore store) =>
{
    if (request is null
        || request.AssignmentId <= 0
        || string.IsNullOrWhiteSpace(request.StudentId)
        || string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "AssignmentId, StudentId, AnswerText are required." });
    }

    var submission = store.Create(request);
    await PublishSubmissionAsync(submission, request.AnswerText);

    Console.WriteLine($"{RabbitMqConnection.Stamp()} Da nhan submission {submission.SubmissionId} " +
                      $"-> da dua job vao {MessagingNames.GradingQueue} va phat {MessagingNames.SubmissionReceivedRoutingKey}");

    return Results.Accepted($"/api/submissions/{submission.SubmissionId}", new SubmissionAcceptedResponse(
        submission.SubmissionId,
        submission.AssignmentId,
        submission.StudentId,
        submission.Status));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.Get(submissionId) is { } item
        ? Results.Ok(item)
        : Results.NotFound(new { error = $"Submission {submissionId} not found." }));

Console.WriteLine($"{RabbitMqConnection.Stamp()} Submission.Api chay tai http://localhost:5200");
app.Run();

/// <summary>
/// API giữ nguyên Bài 6: bỏ job vào hàng đợi công việc, không biết Notification.Api tồn tại.
/// Ngoài ra phát thêm một sự kiện submission.received để BT1 (Analytics.Worker) có thể nghe
/// (slide 55: "Submission.Api: +1 sự kiện submission.received").
/// </summary>
static async Task PublishSubmissionAsync(SubmissionStatusResponse submission, string answerText)
{
    await using var connection = await RabbitMqConnection.ConnectAsync("Submission.Api");
    await using var channel = await connection.CreateChannelAsync();

    await channel.QueueDeclareAsync(
        queue: MessagingNames.GradingQueue,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null);

    await channel.ExchangeDeclareAsync(
        exchange: MessagingNames.SubmissionEventsExchange,
        type: ExchangeType.Topic,
        durable: true,
        autoDelete: false,
        arguments: null);

    var job = new GradingJobMessage(
        submission.SubmissionId,
        submission.AssignmentId,
        submission.StudentId,
        answerText,
        submission.SubmittedAt);

    var jobBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: MessagingNames.GradingQueue,
        mandatory: false,
        basicProperties: new BasicProperties
        {
            ContentType = "application/json",
            MessageId = $"JOB-{StudentInfo.Last4}-{submission.SubmissionId}",
            Type = nameof(GradingJobMessage),
            Persistent = true,
        },
        body: jobBody);

    var received = new SubmissionReceivedEvent(
        submission.SubmissionId,
        submission.AssignmentId,
        submission.StudentId,
        submission.SubmittedAt);

    var receivedBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(received));
    await channel.BasicPublishAsync(
        exchange: MessagingNames.SubmissionEventsExchange,
        routingKey: MessagingNames.SubmissionReceivedRoutingKey,
        mandatory: false,
        basicProperties: new BasicProperties
        {
            ContentType = "application/json",
            MessageId = $"EVT-{StudentInfo.Last4}-rcv{submission.SubmissionId}",
            Type = nameof(SubmissionReceivedEvent),
            Persistent = true,
        },
        body: receivedBody);
}

/// <summary>Kho trạng thái trong bộ nhớ: API luôn trả Processing (nhất quán cuối cùng).</summary>
public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, SubmissionStatusResponse> _items = new();
    private readonly object _sync = new();
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase;

    public SubmissionStatusResponse Create(SubmitSubmissionRequest request)
    {
        int id;
        lock (_sync)
        {
            id = _nextSubmissionId++;
        }

        var item = new SubmissionStatusResponse(
            id,
            request.AssignmentId,
            request.StudentId,
            "Processing",
            DateTimeOffset.UtcNow);

        _items[id] = item;
        return item;
    }

    public SubmissionStatusResponse? Get(int submissionId) =>
        _items.TryGetValue(submissionId, out var item) ? item : null;
}

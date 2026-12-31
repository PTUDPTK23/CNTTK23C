using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
var app = builder.Build();

app.MapGet("/", () => Results.Ok(new { service = "Submission.Api", status = "running" }));

app.MapPost("/api/submissions", async (SubmitAssignmentRequest request,
    SubmissionStore store, RabbitMqPublisher publisher, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    if (request.Priority is < 1 or > 3)
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });

    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(submissionId, request.AssignmentId, request.StudentId,
        request.AnswerText, DateTimeOffset.UtcNow, request.Priority);
    await publisher.PublishAsync(job, ct);

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.GetStatus(submissionId) is { } status
        ? Results.Ok(new SubmissionStatusResponse(submissionId, status))
        : Results.NotFound());

app.Run();

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, string> _items = new();
    private int _lastId = 1000;

    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _lastId);
        _items[id] = "Processing";
        return id;
    }

    public string? GetStatus(int id) => _items.GetValueOrDefault(id);
}

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        var factory = new ConnectionFactory { HostName = _hostName };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true,
            exclusive: false, autoDelete: false, arguments: null, cancellationToken: ct);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(),
            Persistent = true
        };
        await channel.BasicPublishAsync(string.Empty, MessagingNames.GradingQueue,
            false, properties, body, ct);
    }
}

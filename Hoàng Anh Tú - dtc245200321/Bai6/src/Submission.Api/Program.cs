using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5000");
var rabbitHost = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = rabbitHost };
var connection = await factory.CreateConnectionAsync("Submission.Api");
builder.Services.AddSingleton<IConnection>(connection);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();
app.MapGet("/", () => Results.Ok(new { service = "Submission.Api", status = "running" }));

app.MapPost("/api/submissions", async (SubmitAssignmentRequest? request, SubmissionStore store,
    RabbitMqPublisher publisher, CancellationToken cancellationToken) =>
{
    if (request is null || string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    if (request.AssignmentId <= 0)
        return Results.BadRequest(new { error = "assignmentId phai lon hon 0." });
    if (request.Priority is < 1 or > 3)
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });

    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(submissionId, request.AssignmentId, request.StudentId,
        request.AnswerText, DateTimeOffset.UtcNow, request.Priority);
    try
    {
        await publisher.PublishAsync(job, cancellationToken);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        store.Remove(submissionId);
        app.Logger.LogError(ex, "Khong gui duoc bai {SubmissionId} vao RabbitMQ", submissionId);
        return Results.Problem("RabbitMQ hien khong kha dung; bai chua duoc chap nhan.", statusCode: 503);
    }

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.GetStatus(submissionId) is { } status
        ? Results.Ok(new SubmissionStatusResponse(submissionId, status))
        : Results.NotFound(new { error = "Khong tim thay submission." }));

app.Lifetime.ApplicationStopping.Register(() => connection.DisposeAsync().AsTask().GetAwaiter().GetResult());
app.Run();

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, string> _statuses = new();
    private int _lastId = 1000;

    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _lastId);
        _statuses[id] = "Processing";
        return id;
    }

    public string? GetStatus(int id) => _statuses.GetValueOrDefault(id);
    public void Remove(int id) => _statuses.TryRemove(id, out _);
}

public sealed class RabbitMqPublisher(IConnection connection)
{
    public async Task PublishAsync(GradingJobMessage job, CancellationToken cancellationToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true, exclusive: false,
            autoDelete: false, arguments: null, cancellationToken: cancellationToken);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(),
            Persistent = true
        };
        await channel.BasicPublishAsync(string.Empty, MessagingNames.GradingQueue, mandatory: false,
            basicProperties: properties, body: body, cancellationToken: cancellationToken);
    }
}

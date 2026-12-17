using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

var rabbitHost = builder.Configuration["RabbitMQ:HostName"] ?? "localhost";
var factory = new ConnectionFactory
{
    HostName = rabbitHost,
    AutomaticRecoveryEnabled = true
};

// Bat container Docker RabbitMQ truoc khi chay Submission.Api
await using var rabbitConnection = await factory.CreateConnectionAsync();

builder.Services.AddSingleton(rabbitConnection);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit Submission.Api",
    queue = MessagingNames.GradingQueue,
    endpoints = new[]
    {
        "GET /",
        "POST /api/submissions",
        "GET /api/submissions/{id}"
    }
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken ct) =>
{
    if (request.AssignmentId <= 0 ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            error = "assignmentId > 0, studentId va answerText la bat buoc."
        });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new
        {
            error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."
        });
    }

    var submissionId = store.CreateProcessing();
    var message = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId.Trim(),
        request.AnswerText.Trim(),
        DateTimeOffset.UtcNow,
        request.Priority);

    try
    {
        await publisher.PublishAsync(message, ct);
    }
    catch (Exception ex)
    {
        store.SetStatus(submissionId, "PublishFailed");
        app.Logger.LogError(ex, "Khong the day bai nop {SubmissionId} vao RabbitMQ.", submissionId);
        return Results.Problem(
            title: "Khong the gui cong viec vao hang doi RabbitMQ.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(
        statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{id:int}", (int id, SubmissionStore store) =>
{
    var status = store.GetStatus(id);
    if (status is null)
    {
        return Results.NotFound(new { error = $"Khong tim thay bai nop {id}." });
    }

    return Results.Ok(new SubmissionStatusResponse(id, status));
});

await app.RunAsync();

sealed class SubmissionStore
{
    private int _nextId;
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessing()
    {
        var id = Interlocked.Increment(ref _nextId);
        _statuses[id] = "Processing";
        return id;
    }

    public void SetStatus(int id, string status) => _statuses[id] = status;

    public string? GetStatus(int id) =>
        _statuses.TryGetValue(id, out var status) ? status : null;
}

sealed class RabbitMqPublisher(IConnection connection)
{
    public async Task PublishAsync(GradingJobMessage message, CancellationToken ct)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        var body = JsonSerializer.SerializeToUtf8Bytes(message);
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = message.SubmissionId.ToString()
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: ct);
    }
}
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    message = "Submission REST API is running."
}));

app.MapPost("/api/submissions", async (
    CreateSubmissionRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher) =>
{
    // BT1: validate dau vao va chuan hoa chuoi
    if (string.IsNullOrWhiteSpace(request.AssignmentId) ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            message = "assignmentId, studentId va answerText khong duoc de trong."
        });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new
        {
            message = "priority phai nam trong khoang 1..3."
        });
    }

    var message = new SubmissionMessage(
        Guid.NewGuid().ToString("N"),
        request.AssignmentId.Trim(),
        request.StudentId.Trim(),
        request.AnswerText.Trim(),
        request.Priority,
        DateTimeOffset.UtcNow);

    var status = new SubmissionRecord(
        message.SubmissionId,
        message.AssignmentId,
        message.StudentId,
        SubmissionStatus.Pending,
        null,
        null,
        message.SubmittedAt);

    store.Add(status);

    // De BrokerUnreachableException vang ra HTTP 500 khi tat RabbitMQ (PT2)
    await publisher.PublishAsync(message);

    return Results.Accepted(
        $"/api/submissions/{message.SubmissionId}",
        new
        {
            message = "Submission accepted for grading.",
            submissionId = message.SubmissionId,
            status = SubmissionStatus.Pending,
            priority = message.Priority
        });
});

app.MapGet("/api/submissions/{id}", (
    string id,
    SubmissionStore store) =>
{
    var submission = store.Get(id);

    return submission is null
        ? Results.NotFound(new { message = "Submission not found." })
        : Results.Ok(submission);
});

app.MapPost("/api/submissions/{id}/result", (
    string id,
    SubmissionResult result,
    SubmissionStore store) =>
{
    if (result.SubmissionId != id)
        return Results.BadRequest(new { message = "SubmissionId khong khop." });

    var updated = store.Update(id, SubmissionStatus.Completed, result.Score, result.Feedback);

    return updated
        ? Results.Ok(new
        {
            message = "Grading result updated.",
            submissionId = id,
            status = SubmissionStatus.Completed,
            score = result.Score,
            feedback = result.Feedback
        })
        : Results.NotFound(new { message = "Submission not found." });
});

app.Run();

public sealed record CreateSubmissionRequest(
    string AssignmentId,
    string StudentId,
    string AnswerText,
    int Priority = 1);

public sealed record SubmissionRecord(
    string SubmissionId,
    string AssignmentId,
    string StudentId,
    string Status,
    int? Score,
    string? Feedback,
    DateTimeOffset SubmittedAt);

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<string, SubmissionRecord> _items = new();

    public void Add(SubmissionRecord item) => _items[item.SubmissionId] = item;
    public SubmissionRecord? Get(string id) => _items.TryGetValue(id, out var item) ? item : null;

    public bool Update(string id, string status, int? score, string? feedback)
    {
        if (!_items.TryGetValue(id, out var old)) return false;
        _items[id] = old with { Status = status, Score = score, Feedback = feedback };
        return true;
    }
}

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    public async Task PublishAsync(SubmissionMessage message)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"] ?? "localhost",
            UserName = configuration["RabbitMq:UserName"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: QueueNames.SubmissionQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = message.SubmissionId
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueNames.SubmissionQueue,
            mandatory: true,
            basicProperties: properties,
            body: body);
    }
}
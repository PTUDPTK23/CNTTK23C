using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit Submission.Api",
    queue = MessagingNames.GradingQueue,
    status = "Running",
    endpoints = new[]
    {
        "GET /",
        "POST /api/submissions",
        "GET /api/submissions/{id}"
    }
}));

app.MapPost("/api/submissions", async (
    HttpContext httpContext,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    SubmitAssignmentRequest? request;
    try
    {
        request = await httpContext.Request.ReadFromJsonAsync<SubmitAssignmentRequest>(jsonOptions, ct);
    }
    catch (JsonException)
    {
        return Results.BadRequest(new { error = "Du lieu JSON khong hop le." });
    }
    catch (InvalidOperationException)
    {
        return Results.BadRequest(new { error = "Content-Type phai la application/json va than yeu cau la JSON hop le." });
    }
    catch (BadHttpRequestException)
    {
        return Results.BadRequest(new { error = "Du lieu yeu cau khong hop le." });
    }

    if (request is null)
    {
        return Results.BadRequest(new { error = "Than yeu cau JSON khong duoc rong." });
    }

    if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc, khong duoc de trong." });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "priority chi nhan gia tri tu 1 den 3 (1: thuong, 2: cao, 3: khan)." });
    }

    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(
        SubmissionId: submissionId,
        AssignmentId: request.AssignmentId,
        StudentId: request.StudentId.Trim(),
        AnswerText: request.AnswerText.Trim(),
        SubmittedAt: DateTimeOffset.UtcNow,
        Priority: request.Priority);

    try
    {
        await publisher.PublishAsync(job, ct);
    }
    catch (Exception ex)
    {
        store.Remove(submissionId);
        logger.LogError(ex, "Khong the gui submission {SubmissionId} vao RabbitMQ.", submissionId);
        return Results.Json(
            new
            {
                error = "Khong the gui viec cham bai toi RabbitMQ.",
                exception = ex.GetType().Name,
                detail = ex.Message
            },
            statusCode: StatusCodes.Status500InternalServerError);
    }

    var statusUrl = $"/api/submissions/{submissionId}";
    logger.LogInformation(
        "Da nhan submission {SubmissionId} cua {StudentId} (priority={Priority}) -> dua vao '{Queue}'",
        submissionId, job.StudentId, job.Priority, MessagingNames.GradingQueue);

    return Results.Accepted(
        statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{id:int}", (int id, SubmissionStore store) =>
{
    var status = store.GetStatus(id);
    return status is not null
        ? Results.Ok(new SubmissionStatusResponse(id, status))
        : Results.NotFound(new { error = $"Khong tim thay submission {id}." });
});

app.Run();

public sealed class SubmissionStore
{
    private int _nextId = 1000;
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _nextId);
        _statuses[id] = "Processing";
        return id;
    }

    public string? GetStatus(int submissionId)
    {
        return _statuses.TryGetValue(submissionId, out var status) ? status : null;
    }

    public void Remove(int submissionId)
    {
        _statuses.TryRemove(submissionId, out _);
    }
}

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName = configuration["RabbitMq:HostName"]
        ?? configuration["RabbitMQ:HostName"]
        ?? "localhost";

    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName
        };

        await using var connection = await factory.CreateConnectionAsync("Submission.Api", ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: ct);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var props = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(),
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: ct);
    }
}

using System.Collections.Concurrent;
using System.Diagnostics;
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
    service = "EduSubmit Submission.Api",
    queue = MessagingNames.GradingQueue,
    endpoints = new[]
    {
        "GET /",
        "POST /api/submissions",
        "GET /api/submissions/{submissionId}",
        "PUT /api/submissions/{submissionId}/result",
        "POST /api/submissions/sync-demo"
    }
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });
    }

    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(
        SubmissionId: submissionId,
        AssignmentId: request.AssignmentId,
        StudentId: request.StudentId,
        AnswerText: request.AnswerText,
        SubmittedAt: DateTimeOffset.UtcNow,
        Priority: request.Priority);

    await publisher.PublishAsync(job, ct);

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(
        statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.GetStatus(submissionId) is { } status
        ? Results.Ok(status)
        : Results.NotFound(new { error = $"Khong tim thay submission {submissionId}." }));

app.MapPut("/api/submissions/{submissionId:int}/result", (
    int submissionId,
    UpdateGradingResultRequest result,
    SubmissionStore store) =>
{
    if (!store.UpdateGraded(submissionId, result.Score, result.GradedBy))
    {
        return Results.NotFound(new { error = $"Khong tim thay submission {submissionId}." });
    }

    return Results.Ok(store.GetStatus(submissionId));
});

app.MapPost("/api/submissions/sync-demo", async (SubmitAssignmentRequest request, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    }

    var sw = Stopwatch.StartNew();
    await Task.Delay(TimeSpan.FromSeconds(2), ct);
    sw.Stop();

    var len = request.AnswerText.Trim().Length;
    var score = len >= 80 ? 10 : len >= 40 ? 8 : len >= 12 ? 6 : 3;

    return Results.Ok(new
    {
        status = "Graded",
        score,
        elapsedMs = sw.ElapsedMilliseconds
    });
});

app.Run();

public sealed class SubmissionStore
{
    private int _nextId = 1000;
    private readonly ConcurrentDictionary<int, SubmissionStatusResponse> _items = new();

    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _nextId);
        _items[id] = new SubmissionStatusResponse(id, "Processing");
        return id;
    }

    public SubmissionStatusResponse? GetStatus(int submissionId) =>
        _items.TryGetValue(submissionId, out var status) ? status : null;

    public bool UpdateGraded(int submissionId, int score, string gradedBy)
    {
        if (!_items.ContainsKey(submissionId))
        {
            return false;
        }

        _items[submissionId] = new SubmissionStatusResponse(submissionId, "Graded", score, gradedBy);
        return true;
    }
}

public sealed class RabbitMqPublisher(IConfiguration configuration) : IAsyncDisposable
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    private readonly SemaphoreSlim _connLock = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connLock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            var factory = new ConnectionFactory
            {
                HostName = _hostName,
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
            };
            _connection = await factory.CreateConnectionAsync("Submission.Api", ct);
            return _connection;
        }
        finally
        {
            _connLock.Release();
        }
    }

    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        var connection = await GetConnectionAsync(ct);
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

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _connLock.Dispose();
    }
}

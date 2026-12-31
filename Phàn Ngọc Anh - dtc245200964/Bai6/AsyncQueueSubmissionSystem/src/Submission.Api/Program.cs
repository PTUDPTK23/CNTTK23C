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
    service = "EduSubmit Submission.Api (Bai 6 - Async Queue)",
    queue = MessagingNames.GradingQueue,
    status = "Running"
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken ct) =>
{
    // BT1 + Validation o cua vao: tu choi du lieu thieu/sai truoc khi day vao hang doi
    if (string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            error = "studentId va answerText la bat buoc."
        });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new
        {
            error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)."
        });
    }

    // 1. Cap ma bai nop voi trang thai Processing
    var submissionId = store.CreateProcessingSubmission();

    // 2. Dong goi thong diep tu du va gui vao RabbitMQ
    var job = new GradingJobMessage(
        SubmissionId: submissionId,
        AssignmentId: request.AssignmentId,
        StudentId: request.StudentId,
        AnswerText: request.AnswerText,
        SubmittedAt: DateTimeOffset.UtcNow,
        Priority: request.Priority);

    await publisher.PublishAsync(job, ct);

    // 3. Tra 202 Accepted kem Location va statusUrl
    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(
        statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.GetStatus(submissionId) is { } state
        ? Results.Ok(new SubmissionStatusResponse(submissionId, state.Status, state.Score, state.GradedBy))
        : Results.NotFound(new { error = $"Khong tim thay submission {submissionId}." }));

// Endpoint tuy chon de worker bao ket qua cham (neu bat bien moi truong API_BASE_URL)
app.MapPut("/api/submissions/{submissionId:int}/result", (
    int submissionId,
    GradingResultRequest result,
    SubmissionStore store) =>
{
    if (!store.UpdateGraded(submissionId, result.Score, result.GradedBy))
    {
        return Results.NotFound(new { error = $"Khong tim thay submission {submissionId}." });
    }

    return Results.Ok(new SubmissionStatusResponse(submissionId, "Graded", result.Score, result.GradedBy));
});

app.Run();

public sealed record SubmissionState(string Status, int? Score = null, string? GradedBy = null);

public sealed class SubmissionStore
{
    private int _nextId = 1000;
    private readonly ConcurrentDictionary<int, SubmissionState> _states = new();

    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _nextId);
        _states[id] = new SubmissionState("Processing");
        return id;
    }

    public SubmissionState? GetStatus(int submissionId) =>
        _states.TryGetValue(submissionId, out var state) ? state : null;

    public bool UpdateGraded(int submissionId, int score, string gradedBy)
    {
        if (!_states.ContainsKey(submissionId))
        {
            return false;
        }

        _states[submissionId] = new SubmissionState("Graded", score, gradedBy);
        return true;
    }
}

public sealed class RabbitMqPublisher(IConfiguration configuration) : IAsyncDisposable
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connectionLock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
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
            _connectionLock.Release();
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
        _connectionLock.Dispose();
    }
}

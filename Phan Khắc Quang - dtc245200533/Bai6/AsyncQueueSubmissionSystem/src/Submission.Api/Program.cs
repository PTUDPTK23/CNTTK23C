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

app.MapGet("/", () =>
    $"Submission.Api dang chay. POST /api/submissions -> RabbitMQ queue '{MessagingNames.GradingQueue}'");

app.MapPost("/api/submissions/sync-demo", async (SubmitAssignmentRequest request, CancellationToken ct) =>
{
    var sw = Stopwatch.StartNew();
    var text = request.AnswerText?.Trim() ?? string.Empty;
    var score = text.Length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
    await Task.Delay(TimeSpan.FromSeconds(2), ct);
    sw.Stop();
    return Results.Ok(new { status = "Graded", score, elapsedMs = sw.ElapsedMilliseconds });
});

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
        submissionId,
        request.AssignmentId,
        request.StudentId.Trim(),
        request.AnswerText,
        DateTimeOffset.UtcNow,
        request.Priority);

    await publisher.PublishAsync(job, ct);

    var statusUrl = $"/api/submissions/{submissionId}";
    return Results.Accepted(
        statusUrl,
        new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.Get(submissionId) is { } item
        ? Results.Ok(item)
        : Results.NotFound(new { error = $"Khong tim thay submission {submissionId}." }));

app.MapPut("/api/submissions/{submissionId:int}/result", (
    int submissionId,
    SubmissionResultUpdateRequest update,
    SubmissionStore store) =>
    store.CompleteGrading(submissionId, update.Score, update.GradedBy)
        ? Results.Ok(store.Get(submissionId))
        : Results.NotFound(new { error = $"Khong tim thay submission {submissionId}." }));

app.Run();

public sealed class SubmissionStore
{
    private readonly ConcurrentDictionary<int, SubmissionStatusResponse> _items = new();
    private int _nextId = 1000;

    public int CreateProcessingSubmission()
    {
        var id = Interlocked.Increment(ref _nextId);
        _items[id] = new SubmissionStatusResponse(id, "Processing");
        return id;
    }

    public SubmissionStatusResponse? Get(int submissionId) =>
        _items.TryGetValue(submissionId, out var item) ? item : null;

    public bool CompleteGrading(int submissionId, int score, string gradedBy)
    {
        if (!_items.ContainsKey(submissionId))
            return false;

        _items[submissionId] = new SubmissionStatusResponse(submissionId, "Graded", score, gradedBy);
        return true;
    }
}

public sealed class RabbitMqPublisher(IConfiguration configuration) : IAsyncDisposable
{
    private readonly string _hostName =
        configuration["RabbitMq:HostName"]
        ?? Environment.GetEnvironmentVariable("RabbitMq__HostName")
        ?? "localhost";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
            return _connection;

        await _gate.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
                return _connection;

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = _hostName,
                AutomaticRecoveryEnabled = true
            };
            _connection = await factory.CreateConnectionAsync("Submission.Api", ct);
            return _connection;
        }
        finally
        {
            _gate.Release();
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
            await _connection.DisposeAsync();
        _gate.Dispose();
    }
}

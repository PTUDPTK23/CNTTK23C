using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGet("/", () => "Submission.Api (RabbitMQ) dang chay. POST /api/submissions -> 202 Accepted.");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken ct) =>
{
    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });
    }

    var submissionId = store.CreateProcessingSubmission();
    var job = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        DateTimeOffset.UtcNow,
        request.Priority);

    await publisher.PublishAsync(job, ct);

    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(submissionId, "Processing", $"/api/submissions/{submissionId}"));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.GetStatus(submissionId) is { } st
        ? Results.Ok(new SubmissionStatusResponse(submissionId, st))
        : Results.NotFound());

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
        => _statuses.TryGetValue(submissionId, out var status) ? status : null;
}

public sealed class RabbitMqPublisher(IConfiguration configuration) : IAsyncDisposable
{
    private readonly string _hostName = configuration["RabbitMq:HostName"]
        ?? Environment.GetEnvironmentVariable("RabbitMQ__HostName")
        ?? "localhost";
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
            return _connection;

        await _initLock.WaitAsync(ct);
        try
        {
            if (_connection is not { IsOpen: true })
            {
                var factory = new ConnectionFactory { HostName = _hostName };
                _connection = await factory.CreateConnectionAsync("Submission.Api", ct);
            }
            return _connection;
        }
        finally
        {
            _initLock.Release();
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
        _initLock.Dispose();
    }
}

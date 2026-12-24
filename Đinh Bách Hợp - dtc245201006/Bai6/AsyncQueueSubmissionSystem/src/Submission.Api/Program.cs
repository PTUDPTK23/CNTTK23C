using System.Collections.Concurrent;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

var builder = WebApplication.CreateBuilder(args);

var phaThu = Environment.GetEnvironmentVariable("PHA_THU") == "1";

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

if (phaThu)
{
    app.Logger.LogWarning("[CHE DO PHA THU] PHA_THU=1: bo kiem tra studentId/answerText (tai hien ban goc giao trinh)");
}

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
    if (!phaThu && (
        request.AssignmentId <= 0 ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText)))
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
        request.StudentId?.Trim() ?? "",
        request.AnswerText?.Trim()!,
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
        throw;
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

sealed class RabbitMqPublisher(IConfiguration configuration) : IAsyncDisposable
{
    private readonly ConnectionFactory _factory = new()
    {
        HostName = configuration["RabbitMQ:HostName"] ?? "localhost",
        AutomaticRecoveryEnabled = false,
        ClientProvidedName = "Submission.Api"
    };

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    private async Task<IConnection> GetConnectionAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _lock.WaitAsync(ct);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                try
                {
                    await _connection.DisposeAsync();
                }
                catch
                {
                    // Bo qua loi dong ket noi cu
                }

                _connection = null;
            }

            _connection = await _factory.CreateConnectionAsync(ct);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task ResetConnectionAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_connection is not null)
            {
                try
                {
                    await _connection.DisposeAsync();
                }
                catch
                {
                    // Bo qua loi dong ket noi cu
                }

                _connection = null;
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task PublishAsync(GradingJobMessage message, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var connection = await GetConnectionAsync(ct);

            try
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
                return;
            }
            catch (Exception ex) when (attempt == 0 && ex is not BrokerUnreachableException && ex is not OperationCanceledException)
            {
                await ResetConnectionAsync(ct);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            try
            {
                await _connection.DisposeAsync();
            }
            catch
            {
                // Bo qua loi khi shutdown
            }

            _connection = null;
        }

        _lock.Dispose();
    }
}
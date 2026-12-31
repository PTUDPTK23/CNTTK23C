using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHealthChecks();   // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health");       // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

app.MapPost("/api/submissions", (CreateSubmissionRequest req, SubmissionStore store, RabbitMqPublisher publisher, ILogger<Program> log) =>
{
    if (string.IsNullOrWhiteSpace(req.StudentId) || string.IsNullOrWhiteSpace(req.AnswerText))
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc" });

    var record = store.Add(req);
    publisher.PublishGradingJob(new GradingJobMessage(
        record.SubmissionId,
        record.AssignmentId,
        record.StudentId,
        record.AnswerText,
        record.SubmittedAt));

    log.LogInformation("{Tag} Nhan bai nop {SubmissionId} cua {StudentId}, da day vao RabbitMQ",
        StudentInfo.Tag, record.SubmissionId, record.StudentId);

    return Results.Accepted($"/api/submissions/{record.SubmissionId}", record);
});

app.MapGet("/api/submissions/{id:int}", (int id, SubmissionStore store) =>
{
    return store.TryGet(id, out var record)
        ? Results.Ok(record)
        : Results.NotFound(new { error = $"Khong tim thay bai nop {id}" });
});

app.Run();
return 0;

public sealed class SubmissionStore
{
    private int _nextId = StudentInfo.IdBase;
    private readonly ConcurrentDictionary<int, SubmissionRecord> _items = new();

    public SubmissionRecord Add(CreateSubmissionRequest req)
    {
        var id = Interlocked.Increment(ref _nextId);
        var record = new SubmissionRecord(id, req.AssignmentId, req.StudentId, req.AnswerText, "Processing", DateTimeOffset.UtcNow);
        _items[id] = record;
        return record;
    }

    public bool TryGet(int id, out SubmissionRecord? record) => _items.TryGetValue(id, out record);
}

public sealed class RabbitMqPublisher : IDisposable
{
    private readonly string _hostName;
    private readonly object _lock = new();
    private IConnection? _connection;
    private IModel? _channel;

    public RabbitMqPublisher(IConfiguration configuration)
    {
        _hostName = configuration["RabbitMq:HostName"] ?? "localhost";
    }

    private IModel EnsureChannel()
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
            return _channel;

        _channel?.Dispose();
        _connection?.Dispose();

        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            AutomaticRecoveryEnabled = true
        };
        _connection = factory.CreateConnection($"Submission.Api-{StudentInfo.Mssv}");
        _channel = _connection.CreateModel();
        _channel.QueueDeclare(
            queue: RabbitMqNames.GradingJobsQueue,
            durable: true,
            exclusive: false,
            autoDelete: false);
        return _channel;
    }

    public void PublishGradingJob(GradingJobMessage message)
    {
        lock (_lock)
        {
            var channel = EnsureChannel();
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
            var props = channel.CreateBasicProperties();
            props.Persistent = true;
            props.ContentType = "application/json";

            channel.BasicPublish(
                exchange: "",
                routingKey: RabbitMqNames.GradingJobsQueue,
                basicProperties: props,
                body: body);
        }
    }

    public void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
    }
}

using System.Collections.Concurrent;
using System.Globalization;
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
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.MapHealthChecks("/health");     // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken cancellationToken) =>
{
    var submissionId = store.CreateProcessingSubmission();
    var submittedAt = DateTimeOffset.UtcNow;

    var job = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText ?? string.Empty,
        submittedAt);

    var receivedEvent = new SubmissionReceivedEvent(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        submittedAt);

    try
    {
        await publisher.PublishSubmissionAsync(job, receivedEvent, cancellationToken);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        store.MarkFailed(submissionId);
        app.Logger.LogError(
            ex,
            "{Tag} Khong gui duoc submission {SubmissionId} sang RabbitMQ -> danh dau Failed",
            StudentInfo.Tag,
            submissionId);

        return Results.Problem(
            title: "Khong gui duoc bai nop sang RabbitMQ",
            detail: $"Submission {submissionId} da duoc danh dau Failed. Loi: {ex.GetType().Name} - {ex.Message}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job va phat event submission.received", StudentInfo.Tag, submissionId);

    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            SubmissionStatuses.Processing,
            $"/api/submissions/{submissionId}"));
});

app.MapGet("/api/submissions/{submissionId:int}", (
    int submissionId,
    SubmissionStore store) =>
{
    var status = store.GetStatus(submissionId);

    return status is null
        ? Results.NotFound()
        : Results.Ok(new SubmissionStatusResponse(submissionId, status));
});

app.Run();
return 0;

public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase;
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);
        _statuses[submissionId] = SubmissionStatuses.Processing;
        return submissionId;
    }

    public void MarkFailed(int submissionId) =>
        _statuses[submissionId] = SubmissionStatuses.Failed;

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName =
        configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishSubmissionAsync(
        GradingJobMessage job,
        SubmissionReceivedEvent receivedEvent,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection =
            await factory.CreateConnectionAsync(cancellationToken);
        await using var channel =
            await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await PublishJsonAsync(
            channel,
            string.Empty,
            MessagingNames.GradingQueue,
            job,
            job.SubmissionId.ToString(CultureInfo.InvariantCulture),
            null,
            cancellationToken);

        await PublishJsonAsync(
            channel,
            MessagingNames.SubmissionEventsExchange,
            MessagingNames.SubmissionReceivedRoutingKey,
            receivedEvent,
            receivedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
            nameof(SubmissionReceivedEvent),
            cancellationToken);
    }

    private static async Task PublishJsonAsync<T>(
        IChannel channel,
        string exchange,
        string routingKey,
        T payload,
        string messageId,
        string? messageType,
        CancellationToken cancellationToken)
    {
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = messageId,
            Type = messageType,
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}

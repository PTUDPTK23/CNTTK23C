// ===== Bai 7 - PI 7.3: Submission.Api - GIU NGUYEN nhu Bai 6.3, chi doi cong 5200 va ma
// bai nop theo MSSV (va BT1: phat them su kien submission.received) =====
// API van chi biet HANG DOI CONG VIEC va exchange SU KIEN. API KHONG biet Notification.Api
// hay Analytics.Worker ton tai.
// Chay: dotnet run --project src/Submission.Api   (cong 5200, xem Properties/launchSettings.json)
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGet("/", () => $"Submission.Api (Bai 7) {StudentInfo.Tag} dang chay.");

// POST: nhan bai -> trang thai Processing -> publish job -> 202 Accepted (KHONG cho cham)
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken cancellationToken) =>
{
    var submissionId = store.CreateProcessingSubmission();

    var job = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        DateTimeOffset.UtcNow);

    await publisher.PublishAsync(job, cancellationToken);
    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job vao hang doi",
        StudentInfo.Tag, submissionId);

    // 202 = "da tiep nhan, ket qua chua co" (khac 200 = "day la ket qua")
    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            "Processing",
            $"/api/submissions/{submissionId}"));
});

// GET: hoi trang thai (van Processing: ket qua cham di theo SU KIEN toi Notification.Api,
// khong quay ve day)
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

// Kho trang thai trong bo nho (he thong that: CSDL)
public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase;   // MSSV ...0637 -> 63701, 63702...
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);   // an toan khi nhieu request cung luc
        _statuses[submissionId] = "Processing";
        return submissionId;
    }

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

// Gui thong diep vao RabbitMQ. Ban hoc tap: moi lan gui mo connection + channel moi cho de doc
// (he thong that: mot connection singleton - xem Ma nguon 6.8 va TaskQueueDemo).
public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName =
        configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishAsync(
        GradingJobMessage job,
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

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Persistent = true
        };

        // Bai 6: job di thang vao hang doi cong viec
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        // BT1: sau khi day job, phat them su kien "da nhan bai" len exchange su kien.
        // API van KHONG biet ai nhan (Analytics.Worker tu tao hang doi va bind).
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var receivedEvent = new SubmissionReceivedEvent(
            job.SubmissionId,
            job.AssignmentId,
            job.StudentId,
            DateTimeOffset.UtcNow);

        var receivedBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receivedEvent));
        var receivedProperties = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Type = nameof(SubmissionReceivedEvent),
            Persistent = true
        };

        await channel.BasicPublishAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionReceivedRoutingKey,
            mandatory: false,
            basicProperties: receivedProperties,
            body: receivedBody,
            cancellationToken: cancellationToken);
    }
}

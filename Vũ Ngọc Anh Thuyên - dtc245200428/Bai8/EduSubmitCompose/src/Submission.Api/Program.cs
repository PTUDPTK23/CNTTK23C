// ===== Bai 7 - PI 7.3: Submission.Api - GIU NGUYEN nhu Bai 6.3, chi doi cong 5200 va ma bai nop theo MSSV =====
// API van chi biet HANG DOI CONG VIEC. API KHONG biet Notification.Api ton tai.
// Chay: dotnet run --project src/Submission.Api   (cong 5200, xem Properties/launchSettings.json)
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
app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

Console.WriteLine($"{StudentInfo.Tag} Submission.Api dang chay tai http://localhost:5200");

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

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

    var receivedEvent = new SubmissionReceivedEvent(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        DateTimeOffset.UtcNow);

    try
    {
        await publisher.PublishJobAndReceivedAsync(job, receivedEvent, cancellationToken);
    }
    catch (Exception ex)
    {
        store.MarkFailed(submissionId);
        Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Loi gui job {submissionId} toi RabbitMQ -> Failed: {ex.GetType().Name}");
        return Results.Problem(
            title: "Khong gui duoc job toi RabbitMQ",
            detail: $"Bai {submissionId} da danh dau Failed. Loi: {ex.GetType().Name}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Nhan bai {submissionId}, da day job va phat submission.received");

    // 202 = "da tiep nhan, ket qua chua co" (khac 200 = "day la ket qua")
    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            "Processing",
            $"/api/submissions/{submissionId}"));
});

// GET: hoi trang thai (van Processing: ket qua cham di theo SU KIEN toi Notification.Api, khong quay ve day)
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

// Kho trang thai trong bo nho (he thong that: CSDL)
public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase; // MSSV ...0428 -> 42801, 42802...
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId); // an toan khi nhieu request cung luc
        _statuses[submissionId] = "Processing";
        return submissionId;
    }

    public void MarkFailed(int submissionId) =>
        _statuses[submissionId] = "Failed";

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

// Gui thong diep vao RabbitMQ. Ban hoc tap: moi lan gui mo connection + channel moi cho de doc
public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName =
        configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishJobAndReceivedAsync(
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

        // 1. Day job cham bai vao hang doi cong viec TRUOC (dung yeu cau BT1 trang 38)
        var jobBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var jobProps = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Persistent = true
        };
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: jobProps,
            body: jobBody,
            cancellationToken: cancellationToken);

        // 2. Sau khi day job thanh cong, phat su kien submission.received tren cung ket noi de tranh tre 202
        var eventBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(receivedEvent));
        var eventProps = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = receivedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
            Type = nameof(SubmissionReceivedEvent),
            Persistent = true
        };
        await channel.BasicPublishAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            routingKey: MessagingNames.SubmissionReceivedRoutingKey,
            mandatory: false,
            basicProperties: eventProps,
            body: eventBody,
            cancellationToken: cancellationToken);
    }
}

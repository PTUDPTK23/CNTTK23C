// ===== Bài 7 – PI 7.3: Submission.Api – GIỮ NGUYÊN như Bài 6.3, chỉ đổi cổng 5200 và mã bài nộp theo MSSV =====
// API vẫn chỉ biết HÀNG ĐỢI CÔNG VIỆC. API KHÔNG biết Notification.Api tồn tại.
// BT1: sau khi đẩy job, API phát thêm sự kiện submission.received lên exchange edusubmit.submission.events.
// Chạy: dotnet run --project src/Submission.Api   (cổng 5200, xem Properties/launchSettings.json)
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// ---- Bai 8: che do tu kham cho HEALTHCHECK cua Docker (image aspnet khong co curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHealthChecks();   // Bai 8 - Ma nguon 8.8

var app = builder.Build();

app.MapHealthChecks("/health");      // Bai 8: Docker hoi "con song khong?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

// POST: nhận bài -> trạng thái Processing -> publish job -> 202 Accepted (KHÔNG chờ chấm)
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

    // Bai 8 - BT3: bat loi khong gui duoc job -> danh dau Failed, tra 503 kem ly do ro rang
    try
    {
        await publisher.PublishAsync(job, cancellationToken);
    }
    catch (Exception ex)
    {
        store.MarkFailed(submissionId);
        app.Logger.LogError(ex, "{Tag} Khong gui duoc job cho bai {SubmissionId}: {Error}", StudentInfo.Tag, submissionId, ex.GetType().Name);
        return Results.Problem(
            title: "Khong gui duoc job toi RabbitMQ",
            detail: $"Bai {submissionId} da duoc danh dau Failed. Loi: {ex.GetType().Name}: {ex.Message}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    app.Logger.LogInformation("{Tag} Nhan bai {SubmissionId}, da day job vao hang doi", StudentInfo.Tag, submissionId);

    // 202 = "đã tiếp nhận, kết quả chưa có" (khác 200 = "đây là kết quả")
    return Results.Accepted(
        $"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(
            submissionId,
            "Processing",
            $"/api/submissions/{submissionId}"));
});

// GET: hỏi trạng thái (vẫn Processing: kết quả chấm đi theo SỰ KIỆN tới Notification.Api, không quay về đây)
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

// Kho trạng thái trong bộ nhớ (hệ thống thật: CSDL)
public sealed class SubmissionStore
{
    private int _nextSubmissionId = StudentInfo.SubmissionIdBase;   // MSSV ...0244 -> 24401, 24402...
    private readonly ConcurrentDictionary<int, string> _statuses = new();

    public int CreateProcessingSubmission()
    {
        var submissionId = Interlocked.Increment(ref _nextSubmissionId);   // an toàn khi nhiều request cùng lúc
        _statuses[submissionId] = "Processing";
        return submissionId;
    }

    public void MarkFailed(int submissionId) =>
        _statuses[submissionId] = "Failed";

    public string? GetStatus(int submissionId) =>
        _statuses.GetValueOrDefault(submissionId);
}

// Gửi thông điệp vào RabbitMQ. Bản học tập: mỗi lần gửi mở connection + channel mới cho dễ đọc
// (hệ thống thật: một connection singleton – xem Mã nguồn 6.8 và TaskQueueDemo).
public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishAsync(
        GradingJobMessage job,
        CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _hostName,
            ClientProvidedName = $"Submission.Api-{StudentInfo.Mssv}"
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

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

        // (1) Job chấm bài: gửi thẳng vào hàng đợi như Bài 6 (exchange mặc định)
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: MessagingNames.GradingQueue,
            mandatory: false,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        // (2) BT1: phát sự kiện submission.received lên topic exchange (API không biết ai nhận)
        await channel.ExchangeDeclareAsync(
            exchange: MessagingNames.SubmissionEventsExchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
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
            MessageId = receivedEvent.SubmissionId.ToString(CultureInfo.InvariantCulture),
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

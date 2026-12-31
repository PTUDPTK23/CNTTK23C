using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

// Ghi log ngắn gọn từng request để dễ theo dõi khi demo (console của API).
app.Use(async (context, next) =>
{
    await next();
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {context.Request.Method} {context.Request.Path} -> {context.Response.StatusCode}");
});

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit.Submission.Api",
    queue = MessagingNames.GradingQueue,
    endpoints = new[]
    {
        "GET /",
        "POST /api/submissions",
        "GET /api/submissions/{submissionId}",
        "GET /api/submissions",
        "PUT /api/submissions/{submissionId}/result"
    }
}));

// POST /api/submissions: chỉ 3 việc – cấp mã, gửi việc vào hàng đợi, trả 202 Accepted.
app.MapPost("/api/submissions", async (SubmitAssignmentRequest request, SubmissionStore store,
    RabbitMqPublisher publisher, CancellationToken ct) =>
{
    // BT1: kiểm tra dữ liệu ở cửa vào, sai thì trả 400 và KHÔNG đưa vào hàng đợi.
    if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });
    }

    var submissionId = store.CreateProcessingSubmission(request.Priority); // 1. cấp mã
    var job = new GradingJobMessage(submissionId, request.AssignmentId, request.StudentId,
        request.AnswerText, DateTimeOffset.UtcNow, request.Priority);

    try
    {
        await publisher.PublishAsync(job, ct); // 2. gửi việc vào RabbitMQ
    }
    catch (Exception ex)
    {
        store.Remove(submissionId); // RabbitMQ lỗi -> không giữ bản ghi "mồ côi"
        return Results.Problem(statusCode: StatusCodes.Status500InternalServerError,
            title: ex.GetType().Name, detail: ex.Message);
    }

    // 3. trả 202 + Location + statusUrl, việc chấm do worker làm sau.
    return Results.Accepted($"/api/submissions/{submissionId}",
        new SubmissionAcceptedResponse(submissionId, "Processing", $"/api/submissions/{submissionId}"));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.Get(submissionId) is { } state
        ? Results.Ok(new SubmissionStatusResponse(submissionId, state.Status, state.Score, state.GradedBy))
        : Results.NotFound());

// Tiện cho việc quan sát BT2/BT3: liệt kê toàn bộ bài đã nhận trong bộ nhớ.
app.MapGet("/api/submissions", (SubmissionStore store) =>
    Results.Ok(store.All().Select(item => new
    {
        submissionId = item.Id,
        status = item.State.Status,
        priority = item.State.Priority,
        score = item.State.Score,
        gradedBy = item.State.GradedBy
    })));

// Lời giải mở rộng: worker báo kết quả sau khi chấm xong (best-effort) để GET thấy Graded.
app.MapPut("/api/submissions/{submissionId:int}/result", (int submissionId, GradingResultRequest result, SubmissionStore store) =>
{
    if (string.IsNullOrWhiteSpace(result.GradedBy))
    {
        return Results.BadRequest(new { error = "gradedBy la bat buoc." });
    }

    return store.MarkGraded(submissionId, result.Score, result.GradedBy)
        ? Results.Ok(new { submissionId, status = "Graded", score = result.Score, gradedBy = result.GradedBy })
        : Results.NotFound();
});

app.Run();

public sealed class RabbitMqPublisher(IConfiguration configuration)
{
    private readonly string _hostName = configuration["RabbitMq:HostName"] ?? "localhost";

    public async Task PublishAsync(GradingJobMessage job, CancellationToken ct)
    {
        var factory = new ConnectionFactory { HostName = _hostName };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        await channel.QueueDeclareAsync(MessagingNames.GradingQueue, durable: true,
            exclusive: false, autoDelete: false, arguments: null, cancellationToken: ct);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job));
        var props = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = job.SubmissionId.ToString(),
            Persistent = true
        };

        await channel.BasicPublishAsync(string.Empty, MessagingNames.GradingQueue,
            false, props, body, ct);
    }
}

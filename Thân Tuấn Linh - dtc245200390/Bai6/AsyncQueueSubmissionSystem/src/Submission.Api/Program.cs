using System.Diagnostics;
using System.Text.Json;
using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

// GET / — kiểm tra dịch vụ sống.
app.MapGet("/", () =>
    Results.Text($"Submission.Api dang chay (Bai 6 - hang doi RabbitMQ). POST /api/submissions de nop bai. Hang doi: {MessagingNames.GradingQueue}"));

// POST /api/submissions — chỉ ba việc: cấp mã, gửi việc vào hàng đợi, trả 202 (Mã nguồn 6.11, phần 1 + BT1).
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken ct) =>
{
    // BT1: kiểm tra dữ liệu đầu vào ở cửa vào, sai -> 400, KHÔNG đưa vào hàng đợi.
    if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "studentId va answerText la bat buoc." });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "priority chi nhan 1 (thuong), 2 (cao), 3 (khan)." });
    }

    // 1. Cấp mã
    var submissionId = store.CreateProcessingSubmission();

    var job = new GradingJobMessage(
        SubmissionId: submissionId,
        AssignmentId: request.AssignmentId,
        StudentId: request.StudentId,
        AnswerText: request.AnswerText,
        SubmittedAt: DateTimeOffset.UtcNow,
        Priority: request.Priority);

    // 2. Gửi việc vào hàng đợi. Broker tắt -> 500 (phụ thuộc chuyển sang broker).
    try
    {
        await publisher.PublishAsync(job, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return Results.Json(
            new { error = "Khong gui duoc vao RabbitMQ: " + ex.GetType().Name + ": " + ex.Message },
            statusCode: StatusCodes.Status500InternalServerError);
    }

    // 3. Trả 202 Accepted: đã nhận, chưa xử lý xong, hỏi lại theo statusUrl.
    return Results.Accepted(
        uri: $"/api/submissions/{submissionId}",
        value: new SubmissionAcceptedResponse(submissionId, "Processing", $"/api/submissions/{submissionId}"));
});

// GET /api/submissions/{id} — máy khách hỏi lại trạng thái theo statusUrl.
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
    store.Get(submissionId) is { } state
        ? Results.Ok(new SubmissionStatusResponse(state.SubmissionId, state.Status, state.Score, state.GradedBy))
        : Results.NotFound());

// Lời giải mở rộng: Grading.Worker báo kết quả; bài chuyển Processing -> Graded.
app.MapPut("/api/submissions/{submissionId:int}/result", (
    int submissionId,
    GradeResultRequest request,
    SubmissionStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.GradedBy) || request.Score is < 0 or > 10)
    {
        return Results.BadRequest(new { error = "score phai 0..10 va gradedBy la bat buoc." });
    }

    return store.MarkGraded(submissionId, request.Score, request.GradedBy)
        ? Results.Ok(new { submissionId, status = "Graded", score = request.Score, gradedBy = request.GradedBy })
        : Results.NotFound();
});

// Đối chứng đồng bộ (Bài 5): 200 OK sau ~2 giây — thời gian chấm nằm trong phản hồi HTTP.
app.MapPost("/api/submissions/sync-demo", async () =>
{
    var sw = Stopwatch.StartNew();
    await Task.Delay(2000);
    return Results.Ok(new { status = "Graded", score = 8, elapsedMs = sw.ElapsedMilliseconds });
});

app.Run();

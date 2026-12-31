using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://localhost:5000");

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit Submission.Api",
    status = "Running",
    queue = MessagingNames.GradingQueue,
    timestamp = DateTimeOffset.UtcNow
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    HttpContext httpContext,
    CancellationToken ct) =>
{
    var errors = new List<string>();
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        errors.Add("studentId khong duoc de trong.");
    }
    if (string.IsNullOrWhiteSpace(request.AnswerText))
    {
        errors.Add("answerText khong duoc de trong.");
    }
    if (request.Priority < 1 || request.Priority > 3)
    {
        errors.Add("priority chi nhan gia tri tu 1 den 3.");
    }

    if (errors.Count > 0)
    {
        return Results.BadRequest(new
        {
            message = "Du lieu nop bai khong hop le.",
            errors
        });
    }

    var submittedAt = DateTimeOffset.UtcNow;
    var record = store.CreatePending(request, submittedAt);

    var job = new GradingJobMessage(
        SubmissionId: record.SubmissionId,
        StudentId: record.StudentId,
        AssignmentCode: record.AssignmentCode,
        AnswerText: request.AnswerText.Trim(),
        SubmittedAt: submittedAt,
        Priority: request.Priority);

    try
    {
        await publisher.PublishGradingJobAsync(job, ct);
    }
    catch
    {
        store.Remove(record.SubmissionId);
        throw;
    }

    var statusUrl = $"/api/submissions/{record.SubmissionId}";
    httpContext.Response.Headers.Location = statusUrl;

    return Results.Accepted(
        uri: statusUrl,
        value: new SubmissionAcceptedResponse(
            SubmissionId: record.SubmissionId,
            Status: record.Status,
            StatusUrl: statusUrl,
            SubmittedAt: submittedAt));
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
{
    if (!store.TryGet(submissionId, out var status) || status is null)
    {
        return Results.NotFound(new
        {
            message = $"Khong tim thay submissionId={submissionId}."
        });
    }

    return Results.Ok(status);
});

app.Run();

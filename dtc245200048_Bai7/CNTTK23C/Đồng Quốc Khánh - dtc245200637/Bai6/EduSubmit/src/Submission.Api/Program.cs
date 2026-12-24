using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

var store = app.Services.GetRequiredService<SubmissionStore>();
var publisher = app.Services.GetRequiredService<RabbitMqPublisher>();

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    status = "running",
    queue = MessagingNames.GradingQueue
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest? request,
    HttpContext http,
    CancellationToken cancellationToken) =>
{
    if (request is null)
    {
        return Results.BadRequest(new { error = "Request body không hợp lệ." });
    }

    if (string.IsNullOrWhiteSpace(request.StudentId)
        || string.IsNullOrWhiteSpace(request.AssignmentId)
        || string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            error = "StudentId, AssignmentId và AnswerText là bắt buộc."
        });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new
        {
            error = "Priority phải nằm trong khoảng từ 1 đến 3."
        });
    }

    var submissionId = store.Create("/api/submissions");
    var statusUrl = $"/api/submissions/{submissionId}";

    var message = new GradingJobMessage(
        submissionId,
        request.StudentId.Trim(),
        request.AssignmentId.Trim(),
        request.AnswerText,
        DateTimeOffset.Now,
        request.Priority);

    try
    {
        await publisher.PublishAsync(message, cancellationToken);
    }
    catch (Exception)
    {
        store.Remove(submissionId);
        return Results.Json(
            new { error = "RabbitMQ không khả dụng. Kiểm tra RabbitMQ và thử lại." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var response = new SubmissionAcceptedResponse(
        submissionId,
        "Processing",
        statusUrl);

    return Results.Accepted(statusUrl, response);
});

app.MapGet("/api/submissions/{submissionId:long}", (long submissionId) =>
{
    var status = store.Get(submissionId);
    return status is null
        ? Results.NotFound(new { error = $"Không tìm thấy submissionId {submissionId}." })
        : Results.Ok(status);
});

await app.RunAsync();

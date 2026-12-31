using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);

var hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST")
    ?? builder.Configuration["RabbitMQ:HostName"]
    ?? "localhost";

builder.Services.AddSingleton<SubmissionStore>();
builder.Services.AddSingleton(new RabbitMqPublisher(hostName));

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "EduSubmit Submission API",
    status = "Running",
    timestamp = DateTime.UtcNow
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
        return Results.BadRequest(new { error = "StudentId is required." });
    if (string.IsNullOrWhiteSpace(request.AssignmentId))
        return Results.BadRequest(new { error = "AssignmentId is required." });
    if (string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "AnswerText is required." });
    if (request.Priority is < 1 or > 3)
        return Results.BadRequest(new { error = "Priority must be between 1 and 3." });

    var submissionId = store.Create();
    var job = new GradingJobMessage(
        submissionId,
        request.StudentId.Trim(),
        request.AssignmentId.Trim(),
        request.AnswerText.Trim(),
        request.Priority);

    try
    {
        await publisher.PublishAsync(job, cancellationToken);
    }
    catch (Exception ex)
    {
        store.Remove(submissionId);
        app.Logger.LogWarning(ex, "Khong the publish SubmissionId={SubmissionId}", submissionId);
        return Results.Json(
            new { error = "RabbitMQ is unavailable. Submission was not queued." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var response = new SubmissionAcceptedResponse(
        submissionId,
        "Processing",
        $"/api/submissions/{submissionId}");
    return Results.Accepted(response.StatusUrl, response);
});

app.MapGet("/api/submissions/{submissionId:int}",
    (int submissionId, SubmissionStore store) =>
    {
        var status = store.Get(submissionId);
        return status is null
            ? Results.NotFound(new { error = "Submission not found.", submissionId })
            : Results.Ok(status);
    });

await app.RunAsync();

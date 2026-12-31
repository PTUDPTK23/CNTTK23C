using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5000");

var hostName =
    Environment.GetEnvironmentVariable("RabbitMq_HostName") ??
    Environment.GetEnvironmentVariable("RabbitMQ:HostName") ??
    builder.Configuration["RabbitMQ:HostName"] ??
    "localhost";

builder.Services.AddSingleton(new RabbitMqPublisher(hostName));
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "AsyncQueueSubmissionSystem",
    description = "Asynchronous assignment submission and grading API"
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest? request,
    SubmissionStore store,
    RabbitMqPublisher publisher,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    if (request is null)
    {
        return Results.BadRequest(new { error = "Request body is required." });
    }

    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { error = "StudentId is required." });
    }

    if (string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "AnswerText is required." });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new { error = "Priority must be between 1 and 3." });
    }

    var submissionId = store.Create();
    var statusUrl = $"/api/submissions/{submissionId}";
    var message = new GradingJobMessage(
        submissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        DateTimeOffset.UtcNow,
        request.Priority);

    try
    {
        await publisher.PublishAsync(message, cancellationToken);
    }
    catch (Exception exception)
    {
        store.SetStatus(submissionId, "Failed");
        logger.LogError(exception, "Could not publish submission {SubmissionId}.", submissionId);
        return Results.Problem(
            title: "Unable to queue submission",
            detail: "The grading service is unavailable. Please try again later.",
            statusCode: StatusCodes.Status500InternalServerError);
    }

    var response = new SubmissionAcceptedResponse(submissionId, "Processing", statusUrl);
    return Results.Accepted(statusUrl, response);
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
{
    var status = store.GetStatus(submissionId);
    return status is null
        ? Results.NotFound()
        : Results.Ok(new SubmissionStatusResponse(submissionId, status));
});

await app.RunAsync();

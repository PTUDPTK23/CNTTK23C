
using System.Collections.Concurrent;
using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

var submissions = new ConcurrentDictionary<int, string>();
var nextId = 1000;

app.MapGet("/", () => "EduSubmit Submission API is running!");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    RabbitMqPublisher publisher) =>
{
    if (request.AssignmentId <= 0 ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            error = "studentId va answerText la bat buoc."
        });
    }

    if (request.Priority is < 1 or > 3)
    {
        return Results.BadRequest(new
        {
            error = "priority chi nhan 1..3"
        });
    }

    var id = Interlocked.Increment(ref nextId);

    var job = new GradingJobMessage(
        id,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        DateTimeOffset.UtcNow,
        request.Priority);

    try
    {
        await publisher.PublishAsync(job);

        submissions[id] = "Queued";

        return Results.Accepted(
            $"/api/submissions/{id}",
            new SubmissionAcceptedResponse(
                id,
                "Queued",
                $"/api/submissions/{id}"));
    }
    catch (Exception ex)
    {
        return Results.Problem(
            title: "Khong the gui bai nop vao RabbitMQ",
            detail: ex.Message,
            statusCode: 503);
    }
});

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId) =>
{
    if (!submissions.TryGetValue(submissionId, out var status))
    {
        return Results.NotFound(new
        {
            message = "Khong tim thay bai nop."
        });
    }

    return Results.Ok(new SubmissionStatusResponse(
        submissionId,
        status));
});

app.Run();

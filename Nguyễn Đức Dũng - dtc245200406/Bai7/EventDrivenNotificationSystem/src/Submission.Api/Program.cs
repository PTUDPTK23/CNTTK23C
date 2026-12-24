using System.Collections.Concurrent;
using EduSubmit.Contracts;
using Submission.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<RabbitPublisher>();

var app = builder.Build();

Console.WriteLine($"{StudentInfo.Tag} Submission.Api dang chay tai http://localhost:5200");

var store = new ConcurrentDictionary<int, SubmissionRecord>();
int nextSubmissionId = StudentInfo.SubmissionIdBase;

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    student = StudentInfo.Mssv,
    status = "running"
}));

app.MapGet("/api/submissions/{submissionId:int}", (int submissionId) =>
    store.TryGetValue(submissionId, out var submission)
        ? Results.Ok(submission)
        : Results.NotFound());

app.MapPost("/api/submissions", async (SubmitRequest request, RabbitPublisher publisher) =>
{
    if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "AssignmentId, StudentId va AnswerText la bat buoc." });
    }

    int submissionId = Interlocked.Increment(ref nextSubmissionId) - 1;
    var submission = new SubmissionRecord(submissionId, request.AssignmentId, request.StudentId, "Processing");
    store[submissionId] = submission;

    // Bai 6: day job vao hang doi; Bai 7 (BT1): phat them submission.received
    var now = DateTimeOffset.UtcNow;
    await publisher.PublishJobAsync(new GradingJobMessage(
        submissionId, request.AssignmentId, request.StudentId, request.AnswerText, now));
    await publisher.PublishReceivedAsync(new SubmissionReceivedEvent(
        submissionId, request.AssignmentId, request.StudentId, now));

    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da nhan submission {submissionId} -> day job {MessagingNames.GradingQueue}");
    return Results.Json(new SubmissionAcceptedResponse(submissionId, "Processing"), statusCode: 202);
});

app.Run();

public sealed record SubmissionRecord(int SubmissionId, int AssignmentId, string StudentId, string Status);

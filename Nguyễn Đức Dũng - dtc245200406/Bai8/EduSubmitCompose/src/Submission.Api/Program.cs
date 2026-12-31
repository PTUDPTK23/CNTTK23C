using System.Collections.Concurrent;
using EduSubmit.Contracts;
using Submission.Api;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<RabbitPublisher>();
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();

app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

Console.WriteLine($"{StudentInfo.Tag} Submission.Api dang chay tai http://localhost:5200");

var store = new ConcurrentDictionary<int, SubmissionRecord>();
int nextSubmissionId = StudentInfo.SubmissionIdBase;

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.Api",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName,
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
return 0;

public sealed record SubmissionRecord(int SubmissionId, int AssignmentId, string StudentId, string Status);

using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var nextSubmissionId = 1000;

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext httpContext) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.Problem(
            title: "Du lieu khong hop le",
            detail: "Truong studentId khong duoc de trong.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    if (request.AnswerText is null)
    {
        return Results.Problem(
            title: "Du lieu khong hop le",
            detail: "Truong answerText khong duoc thieu.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    var submission = new StoredSubmission(
        submissionId,
        request.AssignmentId,
        request.StudentId.Trim(),
        request.AnswerText);

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submission.SubmissionId,
                AssignmentId = submission.AssignmentId,
                StudentId = submission.StudentId,
                AnswerText = submission.AnswerText ?? string.Empty
            },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: httpContext.RequestAborted);

        return Results.Ok(new SubmissionResult(
            submission.SubmissionId,
            reply.Score,
            reply.Feedback,
            reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// BT3: Diem cuoi REST co cung logic cham bai de so sanh 100 lan goi voi gRPC
app.MapPost("/api/grading", (RestGradeRequest request) =>
{
    var (score, feedback) = EvaluateAnswer(request.AnswerText);
    return Results.Ok(new SubmissionResult(
        request.SubmissionId,
        score,
        feedback,
        "Submission.GrpcApi"));
});

app.Run();

static (int Score, string Feedback) EvaluateAnswer(string? answerText)
{
    var normalizedAnswer = (answerText ?? string.Empty).Trim();
    var score = normalizedAnswer.Length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
    var feedback = score >= 8
        ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
        : "Bai nop can bo sung lap luan va vi du cu the hon.";

    return (score, feedback);
}

public sealed record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
public sealed record RestGradeRequest(int SubmissionId, int AssignmentId, string? StudentId, string? AnswerText);
public sealed record StoredSubmission(int SubmissionId, int AssignmentId, string StudentId, string AnswerText);
public sealed record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);

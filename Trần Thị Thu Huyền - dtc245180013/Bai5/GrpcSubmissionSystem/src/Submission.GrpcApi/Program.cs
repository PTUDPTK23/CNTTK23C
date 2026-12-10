using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

// BT3: REST endpoint voi cung quy tac cham diem de so sanh voi gRPC.
app.MapPost("/api/grading", (GradeViaRestRequest request) =>
{
    var answer = request.AnswerText ?? "";
    var score = answer.Trim().Length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
    return Results.Ok(new GradeViaRestReply(request.SubmissionId, score,
        score >= 8 ? "Bai nop co cau tra loi ro rang, du thong tin chinh." : "Bai nop can bo sung lap luan va vi du cu the hon.",
        "Submission.GrpcApi (REST)"));
});

var nextSubmissionId = 1001;

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken cancellationToken) =>
{
    var id = Interlocked.Increment(ref nextSubmissionId) - 1;
    var submission = new StoredSubmission(
        id,
        request.AssignmentId,
        request.StudentId ?? "",
        request.AnswerText ?? "");

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submission.SubmissionId,
                AssignmentId = submission.AssignmentId,
                StudentId = submission.StudentId,
                AnswerText = submission.AnswerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: cancellationToken);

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
            statusCode: 503);
    }
});

app.Run();

public record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
public record StoredSubmission(int SubmissionId, int AssignmentId, string StudentId, string AnswerText);
public record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);
public record GradeViaRestRequest(int SubmissionId, int AssignmentId, string StudentId, string? AnswerText);
public record GradeViaRestReply(int SubmissionId, int Score, string Feedback, string Grader);

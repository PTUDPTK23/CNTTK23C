using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(
        provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var submissionCounter = 1000;

app.MapGet("/", () => "Submission.GrpcApi dang chay.");

app.MapPost("/api/grading", (GradeRestRequest request) =>
{
    var answerText = request.AnswerText ?? string.Empty;
    var normalizedAnswer = answerText.Trim();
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

    return Results.Ok(new
    {
        submissionId = request.SubmissionId,
        score,
        feedback,
        grader = "Submission.GrpcApi.REST"
    });
});

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { error = "studentId is required." });
    }

    if (request.AssignmentId <= 0)
    {
        return Results.BadRequest(new { error = "assignmentId must be greater than 0." });
    }

    if (string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "answerText is required." });
    }

    var submissionId = Interlocked.Increment(ref submissionCounter);
    var answerText = request.AnswerText ?? string.Empty;

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId,
                AnswerText = answerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3));

        return Results.Ok(new SubmissionResult(
            submissionId,
            reply.Score,
            reply.Feedback,
            reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Json(
            new
            {
                title = "Dich vu cham bai khong phan hoi",
                detail = $"gRPC {ex.StatusCode}: {ex.Status.Detail}"
            },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/submissions/history/{studentId}",
    async (
        string studentId,
        GradingService.GradingServiceClient gradingClient) =>
{
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new { error = "studentId is required." });
    }

    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3));

        return Results.Ok(new
        {
            studentId = reply.StudentId,
            records = reply.Records.Select(record => new
            {
                submissionId = record.SubmissionId,
                assignmentId = record.AssignmentId,
                studentId = record.StudentId,
                score = record.Score,
                feedback = record.Feedback,
                gradedAt = record.GradedAt
            })
        });
    }
    catch (RpcException ex)
    {
        return Results.Json(
            new
            {
                title = "Dich vu cham bai khong phan hoi",
                detail = $"gRPC {ex.StatusCode}: {ex.Status.Detail}"
            },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();

public sealed record SubmitAssignmentRequest(
    int AssignmentId,
    string StudentId,
    string? AnswerText);

public sealed record SubmissionResult(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader);

public sealed record GradeRestRequest(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string? AnswerText);

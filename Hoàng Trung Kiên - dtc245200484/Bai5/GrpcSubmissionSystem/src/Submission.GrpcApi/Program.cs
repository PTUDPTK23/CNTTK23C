
using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"]
                 ?? "http://localhost:5101";

builder.Services.AddSingleton(_ =>
    GrpcChannel.ForAddress(gradingUrl));

builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(
        provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () =>
    "Submission.GrpcApi dang chay. POST /api/submissions va GET /api/submissions/history/{studentId}");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient) =>
{
    var answerText = request.AnswerText ?? string.Empty;

    var submission = new StoredSubmission(
        1001,
        request.AssignmentId,
        request.StudentId ?? string.Empty,
        answerText);

    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submission.SubmissionId,
                AssignmentId = submission.AssignmentId,
                StudentId = submission.StudentId,
                AnswerText = answerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3));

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

// BT1: Lay lich su nop bai theo ma sinh vien
app.MapGet("/api/submissions/history/{studentId}", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient) =>
{
    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest
            {
                StudentId = studentId
            },
            deadline: DateTime.UtcNow.AddSeconds(3));

        var result = new
        {
            StudentId = reply.StudentId,
            Records = reply.Records.Select(record => new
            {
                record.SubmissionId,
                record.AssignmentId,
                record.StudentId,
                record.Score,
                record.Feedback,
                record.GradedAt
            })
        };

        return Results.Ok(result);
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Khong the lay lich su nop bai",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503);
    }
});

app.Run();

public record SubmitAssignmentRequest(
    int AssignmentId,
    string StudentId,
    string AnswerText);

public record StoredSubmission(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText);

public record SubmissionResult(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader);

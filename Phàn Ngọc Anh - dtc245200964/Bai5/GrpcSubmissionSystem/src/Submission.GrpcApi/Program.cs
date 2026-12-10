using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var nextId = 1000;

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) || request.AnswerText is null)
        return Results.BadRequest(new { error = "Thieu studentId hoac answerText." });

    var submissionId = Interlocked.Increment(ref nextId);
    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId,
                AnswerText = request.AnswerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: ct);

        return Results.Ok(new SubmissionResult(
            reply.SubmissionId, reply.Score, reply.Feedback, reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503);
    }
});

// Endpoint REST tra cuu lich su cham bai qua gRPC (BT1)
app.MapGet("/api/submissions/history/{studentId}", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken ct) =>
{
    try
    {
        var history = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: ct);

        return Results.Ok(new
        {
            studentId = history.StudentId,
            records = history.Records.Select(r => new
            {
                submissionId = r.SubmissionId,
                assignmentId = r.AssignmentId,
                studentId = r.StudentId,
                score = r.Score,
                feedback = r.Feedback,
                gradedAt = r.GradedAt
            })
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
    {
        return Results.BadRequest(new { error = ex.Status.Detail });
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503);
    }
});

// Endpoint REST cham diem truc tiep cung logic de so sanh 100 lan voi gRPC (BT3)
app.MapPost("/api/grading", (GradeRestRequest request) =>
{
    var normalized = (request.AnswerText ?? string.Empty).Trim();
    var score = normalized.Length switch
    {
        >= 80 => 10,
        >= 40 => 8,
        >= 12 => 6,
        _ => 3
    };
    var feedback = score >= 8
        ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
        : "Bai nop can bo sung lap luan va vi du cu the hon.";

    return Results.Ok(new SubmissionResult(
        request.SubmissionId, score, feedback, "Grading.RestEndpoint"));
});

app.Run();

record SubmitAssignmentRequest(int AssignmentId, string StudentId, string? AnswerText);
record GradeRestRequest(int SubmissionId, int AssignmentId, string StudentId, string? AnswerText);
record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);

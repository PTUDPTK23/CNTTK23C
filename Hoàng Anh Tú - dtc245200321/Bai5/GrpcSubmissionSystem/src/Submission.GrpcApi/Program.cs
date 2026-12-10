using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;
using Submission.GrpcApi.Contracts;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider => new GradingService.GradingServiceClient(
    provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var nextSubmissionId = 1000;

app.MapGet("/", () => Results.Ok(new
{
    service = "Submission.GrpcApi",
    message = "REST API dang chay.",
    submit = "POST /api/submissions",
    history = "GET /api/submissions/history/{studentId}",
    gradingUrl
}));

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken cancellationToken) =>
{
    if (request.AssignmentId <= 0)
        return Results.BadRequest(new { error = "assignmentId phải lớn hơn 0." });
    if (string.IsNullOrWhiteSpace(request.StudentId))
        return Results.BadRequest(new { error = "studentId không được để trống." });
    if (request.AnswerText is null)
        return Results.BadRequest(new { error = "answerText không được để trống." });

    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId.Trim(),
                AnswerText = request.AnswerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: cancellationToken);

        return Results.Ok(new SubmissionResult(
            reply.SubmissionId,
            request.AssignmentId,
            request.StudentId.Trim(),
            reply.Score,
            reply.Feedback,
            reply.Grader));
    }
    catch (RpcException ex)
    {
        var statusCode = ex.StatusCode == StatusCode.InvalidArgument ? 400 : 503;
        return Results.Problem(
            title: "Dịch vụ chấm bài không xử lý được yêu cầu",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: statusCode);
    }
});

app.MapGet("/api/submissions/history/{studentId}", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(studentId))
        return Results.BadRequest(new { error = "studentId không được để trống." });

    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: cancellationToken);
        var records = reply.Records.Select(record => new HistoryRecord(
            record.SubmissionId,
            record.AssignmentId,
            record.Score,
            record.Feedback,
            record.GradedAt.ToDateTime().ToUniversalTime())).ToArray();
        return Results.Ok(new HistoryResult(reply.StudentId, records));
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Không lấy được lịch sử chấm bài",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503);
    }
});

app.MapPost("/api/grading", (SubmitAssignmentRequest request) =>
{
    if (request.AssignmentId <= 0 || string.IsNullOrWhiteSpace(request.StudentId) || request.AnswerText is null)
        return Results.BadRequest(new { error = "Cần assignmentId, studentId và answerText hợp lệ." });

    var answer = request.AnswerText.Trim();
    var score = answer.Length switch { >= 80 => 10, >= 40 => 8, >= 12 => 6, _ => 3 };
    var feedback = score >= 8
        ? "Bài nộp có câu trả lời rõ ràng, đủ thông tin chính."
        : "Bài nộp cần bổ sung lập luận và ví dụ cụ thể hơn.";
    return Results.Ok(new SubmissionResult(
        0, request.AssignmentId, request.StudentId.Trim(), score, feedback, "REST baseline"));
});

app.Run();

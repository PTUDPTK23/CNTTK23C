using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

// Mot kenh dung chung cho ca ung dung (kenh giu ket noi HTTP/2)
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

var lastSubmissionId = 1000; // 1001, 1002, ... (chua luu that)

app.MapGet("/", () =>
    $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

// REST/JSON (cua truoc) -> gRPC/Protobuf (cua sau) -> REST/JSON
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext http) =>
{
    // Sua loi cua giao trinh: JSON thieu answerText/studentId -> 400 thay vi 500
    if (string.IsNullOrWhiteSpace(request.StudentId) || request.AnswerText is null)
    {
        return Results.Problem(
            title: "Du lieu nop bai khong hop le",
            detail: "Can co studentId va answerText.",
            statusCode: 400);
    }

    var submission = new StoredSubmission(
        Interlocked.Increment(ref lastSubmissionId),
        request.AssignmentId,
        request.StudentId,
        request.AnswerText);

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
            cancellationToken: http.RequestAborted);

        return Results.Ok(new SubmissionResult(
            submission.SubmissionId, reply.Score, reply.Feedback, reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503);
    }
});

// BT1 qua REST: GET /api/submissions/{studentId}/history
app.MapGet("/api/submissions/{studentId}/history", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient,
    HttpContext http) =>
{
    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: http.RequestAborted);

        return Results.Ok(new
        {
            studentId = reply.StudentId,
            records = reply.Records.Select(r => new
            {
                submissionId = r.SubmissionId,
                assignmentId = r.AssignmentId,
                score = r.Score,
                feedback = r.Feedback,
                gradedAt = r.GradedAt
            })
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
    {
        return Results.Problem(title: "Yeu cau khong hop le", detail: ex.Status.Detail, statusCode: 400);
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

record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
record StoredSubmission(int SubmissionId, int AssignmentId, string StudentId, string AnswerText);
record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);

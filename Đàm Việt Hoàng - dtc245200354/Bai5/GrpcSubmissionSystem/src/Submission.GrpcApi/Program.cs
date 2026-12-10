using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"]
                 ?? "http://localhost:5101";

// Dang ky kenh gRPC (dung chung mot ket noi HTTP/2)
builder.Services.AddSingleton(_ =>
    GrpcChannel.ForAddress(gradingUrl));

// Dang ky gRPC Client
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(
        provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var nextSubmissionId = 1000;

// GET kiem tra API
app.MapGet("/", () =>
    "Submission.GrpcApi dang chay. POST /api/submissions -> gRPC http://localhost:5101");

// POST nhan bai nop va goi gRPC cham diem
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext httpContext) =>
{
    var submissionId = Interlocked.Increment(ref nextSubmissionId);
    var studentId = request.StudentId ?? "";
    var answerText = request.AnswerText ?? "";

    var submission = new StoredSubmission(
        submissionId,
        request.AssignmentId,
        studentId,
        answerText
    );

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
            cancellationToken: httpContext.RequestAborted
        );

        return Results.Ok(
            new SubmissionResult(
                submission.SubmissionId,
                reply.Score,
                reply.Feedback,
                reply.Grader
            )
        );
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503
        );
    }
});

// GET xem lich su cham bai qua gRPC GetSubmissionHistory (BT1)
app.MapGet("/api/submissions/history/{studentId}", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient,
    HttpContext httpContext) =>
{
    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: httpContext.RequestAborted
        );

        return Results.Ok(new
        {
            studentId = reply.StudentId,
            records = reply.Records.Select(r => new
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
            statusCode: 503
        );
    }
});

app.Run();

// Request nhan tu REST Client (cho phep thieu answerText de xu ly an toan)
record SubmitAssignmentRequest(
    int AssignmentId,
    string? StudentId,
    string? AnswerText
);

// Du lieu bai nop
record StoredSubmission(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string AnswerText
);

// Ket qua tra ve cho Client
record SubmissionResult(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader
);

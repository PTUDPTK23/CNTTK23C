using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;
using Submission.GrpcApi;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

// Mot kenh dung chung cho ca ung dung: kenh giu ket noi HTTP/2.
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();

app.MapGet("/", () => Results.Text(
    $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}"));

// ---------------------------------------------------------------- POST bai nop
// JSON -> C# record -> Protobuf -> gRPC -> JSON
app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    SubmissionStore store,
    HttpContext http) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { error = "Thieu studentId." });
    }

    // Sua loi that cua ma giao trinh: answerText null lam Protobuf nem ArgumentNullException.
    if (request.AnswerText is null)
    {
        return Results.BadRequest(new { error = "Thieu answerText." });
    }

    var submissionId = store.NextId();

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
            cancellationToken: http.RequestAborted);

        var result = new SubmissionResult(
            submissionId, reply.Score, reply.Feedback, reply.Grader);
        store.Save(result);

        return Results.Ok(result);
    }
    catch (RpcException ex)
    {
        // Dich vu noi bo chet / qua han -> API bien bao 503 ro rang, khong de 500.
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// Xem lai mot bai da nop.
app.MapGet("/api/submissions/{submissionId:int}", (int submissionId, SubmissionStore store) =>
{
    var result = store.Find(submissionId);
    return result is null
        ? Results.NotFound(new { error = $"Khong tim thay bai nop {submissionId}." })
        : Results.Ok(result);
});

// BT1 qua duong REST: API goi GetSubmissionHistory roi doi sang JSON.
app.MapGet("/api/students/{studentId}/history", async (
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

        var items = reply.Records.Select(r => new HistoryItem(
            r.SubmissionId, r.AssignmentId, r.StudentId, r.Score, r.Feedback, r.GradedAt));

        return Results.Ok(new { studentId, total = reply.Records.Count, records = items });
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// BT3: cung logic cham nhung chay hoan toan trong API (REST thuan), de do byte.
app.MapPost("/api/grading", (RestGradeRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId))
    {
        return Results.BadRequest(new { error = "Thieu studentId." });
    }

    if (request.AnswerText is null)
    {
        return Results.BadRequest(new { error = "Thieu answerText." });
    }

    var (score, feedback) = GradingRules.Evaluate(request.AnswerText);
    return Results.Ok(new SubmissionResult(
        request.SubmissionId, score, feedback, "Grading.GrpcService"));
});

app.Run();

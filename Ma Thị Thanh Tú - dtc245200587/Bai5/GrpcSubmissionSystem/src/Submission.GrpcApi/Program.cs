using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

// Dia chi dich vu cham doc tu cau hinh, khong ghi cung trong code
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

// Mot kenh dung chung cho ca ung dung (kenh giu ket noi HTTP/2)
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
// Client sinh tu .proto, dang ky vao DI de tiem vao endpoint
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

var nextId = 1000;

app.MapGet("/", () =>
    $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext http) =>
{
    // Sua loi cua giao trinh: thieu answerText -> tra 400 thay vi 500 (ArgumentNullException)
    if (request.AnswerText is null || string.IsNullOrWhiteSpace(request.StudentId))
        return Results.Problem(title: "Du lieu khong hop le",
            detail: "Can co studentId va answerText.", statusCode: 400);

    var submission = new StoredSubmission(Interlocked.Increment(ref nextId),
        request.AssignmentId, request.StudentId, request.AnswerText);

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

app.Run();

record SubmitAssignmentRequest(int AssignmentId, string StudentId, string? AnswerText);
record StoredSubmission(int SubmissionId, int AssignmentId, string StudentId, string AnswerText);
record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);

using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
int nextId = 1001;

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.MapPost("/api/submissions", async (
    SubmitAssignmentRequest request,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new { error = "answerText khong duoc de trong." });

    var id = Interlocked.Increment(ref nextId) - 1;
    try
    {
        var reply = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = id,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId ?? "UNKNOWN",
                AnswerText = request.AnswerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: ct);

        return Results.Ok(new SubmissionResult(id, reply.Score, reply.Feedback, reply.Grader));
    }
    catch (RpcException ex)
    {
        return Results.Problem(
            title: "Dich vu cham bai khong phan hoi",
            detail: $"gRPC {ex.StatusCode}: {ex.Status.Detail}",
            statusCode: 503);
    }
});

app.MapGet("/api/submissions/history/{studentId}", async (
    string studentId,
    GradingService.GradingServiceClient gradingClient,
    CancellationToken ct) =>
{
    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: ct);
        return Results.Ok(reply);
    }
    catch (RpcException ex)
    {
        return Results.Problem(detail: ex.Status.Detail, statusCode: 503);
    }
});

app.Run();

public record SubmitAssignmentRequest(int AssignmentId, string? StudentId, string? AnswerText);
public record SubmissionResult(int SubmissionId, int Score, string Feedback, string Grader);
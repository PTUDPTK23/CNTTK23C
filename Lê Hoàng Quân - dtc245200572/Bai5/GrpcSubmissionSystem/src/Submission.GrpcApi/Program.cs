using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(sp =>
    new GradingService.GradingServiceClient(sp.GetRequiredService<GrpcChannel>()));

var app = builder.Build();
var submissionId = 1000;

app.MapGet("/", () =>
    "Submission.GrpcApi dang chay. POST /api/submissions -> gRPC http://localhost:5101");

app.MapPost("/api/submissions", async (
    [FromBody] SubmissionRequest request,
    GradingService.GradingServiceClient gradingClient,
    HttpContext httpContext) =>
{
    if (request is null)
    {
        return Results.BadRequest(new { error = "Payload JSON khong hop le." });
    }

    if (request.AssignmentId <= 0 ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            error = "assignmentId, studentId va answerText la bat buoc."
        });
    }

    var id = Interlocked.Increment(ref submissionId);
    var grpcRequest = new GradeSubmissionRequest
    {
        SubmissionId = id,
        AssignmentId = request.AssignmentId,
        StudentId = request.StudentId.Trim(),
        AnswerText = request.AnswerText
    };

    try
    {
        using var deadlineCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            httpContext.RequestAborted,
            deadlineCts.Token);
        var reply = await gradingClient.GradeSubmissionAsync(
            grpcRequest,
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: linkedCts.Token);

        return Results.Ok(new
        {
            submissionId = reply.SubmissionId,
            score = reply.Score,
            feedback = reply.Feedback,
            grader = reply.Grader
        });
    }
    catch (OperationCanceledException) when (httpContext.RequestAborted.IsCancellationRequested)
    {
        return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
        return Results.Json(
            new { error = "Dich vu cham bai qua han 3 giay.", detail = ex.Status.Detail },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (RpcException ex)
    {
        return Results.Json(
            new { error = "Khong the goi dich vu cham bai.", detail = ex.Status.Detail },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/submissions/{studentId}/history",
    async (string studentId, GradingService.GradingServiceClient gradingClient,
        HttpContext httpContext) =>
{
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return Results.BadRequest(new { error = "studentId khong duoc de trong." });
    }

    try
    {
        var reply = await gradingClient.GetSubmissionHistoryAsync(
            new HistoryRequest { StudentId = studentId },
            deadline: DateTime.UtcNow.AddSeconds(3),
            cancellationToken: httpContext.RequestAborted);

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
            new { error = "Khong the lay lich su cham bai.", detail = ex.Status.Detail },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();

public sealed class SubmissionRequest
{
    public int AssignmentId { get; set; }
    public string? StudentId { get; set; }
    public string? AnswerText { get; set; }
}

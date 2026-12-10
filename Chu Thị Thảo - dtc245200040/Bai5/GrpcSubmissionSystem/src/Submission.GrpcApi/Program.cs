
using Grading;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Submission.GrpcApi.Models;

var builder = WebApplication.CreateBuilder(args);

// REST API su dung HTTP tren cong 5000.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000);
});

// Dang ky OpenAPI.
builder.Services.AddOpenApi();

// Tao kenh ket noi den Grading gRPC Server.
var gradingUrl = builder.Configuration["GradingUrl"]
    ?? "http://localhost:5101";

builder.Services.AddSingleton(
    _ => GrpcChannel.ForAddress(gradingUrl));

// Dang ky gRPC Client.
builder.Services.AddSingleton(sp =>
    new GradingService.GradingServiceClient(
        sp.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Tao ma bai nop tu tang.
int submissionCounter = 1000;

// REST API: Nhan bai nop va gui sang Grading Server cham diem.
app.MapPost("/api/submissions", async (
    SubmissionRequest request,
    GradingService.GradingServiceClient gradingClient) =>
{
    // Kiem tra du lieu dau vao.
    if (string.IsNullOrWhiteSpace(request.AssignmentId) ||
        string.IsNullOrWhiteSpace(request.StudentId) ||
        string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new
        {
            message = "AssignmentId, StudentId va AnswerText khong duoc de trong."
        });
    }

    int submissionId = Interlocked.Increment(ref submissionCounter);

    try
    {
        // Goi Grading gRPC Server de cham diem.
        var gradingResult = await gradingClient.GradeSubmissionAsync(
            new GradeSubmissionRequest
            {
                SubmissionId = submissionId,
                AssignmentId = request.AssignmentId,
                StudentId = request.StudentId,
                AnswerText = request.AnswerText
            },
            deadline: DateTime.UtcNow.AddSeconds(3));

        // Tra ket qua ve cho REST Client.
        return Results.Ok(new
        {
            submissionId = gradingResult.SubmissionId,
            assignmentId = request.AssignmentId,
            studentId = request.StudentId,
            score = gradingResult.Score,
            feedback = gradingResult.Feedback,
            grader = gradingResult.Grader
        });
    }
    catch (RpcException ex)
    {
        // Grading Server loi hoac khong truy cap duoc.
        return Results.Problem(
            title: "Grading service unavailable",
            detail: ex.Status.Detail,
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/", () => "Submission REST API is running on port 5000.");

app.Run();

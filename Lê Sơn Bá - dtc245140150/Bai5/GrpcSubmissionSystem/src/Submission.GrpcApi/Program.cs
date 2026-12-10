using EduSubmit.Grpc;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);
var gradingUrl = builder.Configuration["GradingUrl"]
    ?? throw new InvalidOperationException("Configuration value 'GradingUrl' is required.");

builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(serviceProvider =>
    new GradingService.GradingServiceClient(serviceProvider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapPost("/api/submissions", async (SubmissionRequest? request, GradingService.GradingServiceClient client) =>
{
    if (request is null || string.IsNullOrWhiteSpace(request.AnswerText))
    {
        return Results.BadRequest(new { error = "answerText is required." });
    }

    var grpcRequest = new GradeSubmissionRequest
    {
        StudentId = request.StudentId ?? string.Empty,
        AnswerText = request.AnswerText
    };

    try
    {
        var reply = await client.GradeSubmissionAsync(
            grpcRequest,
            deadline: DateTime.UtcNow.AddSeconds(3));
        return Results.Ok(new { reply.Score, reply.Feedback });
    }
    catch (Grpc.Core.RpcException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/", () => "Submission REST API is running.");
app.Run();

public sealed record SubmissionRequest(string? StudentId, string? AnswerText);

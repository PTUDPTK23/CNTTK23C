using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();
app.MapGrpcService<GradingService>();
app.MapGet("/", () => "Grading.GrpcService dang chay (HTTP/2 gRPC).");

// BT3: REST endpoint cung logic cham de so sanh cong bang voi gRPC
app.MapPost("/api/grading", (RestGradeRequest request) =>
{
    var (score, feedback) = GradingRules.Evaluate(request.AnswerText);
    return Results.Ok(new RestGradeReply(
        request.SubmissionId,
        score,
        feedback,
        "Grading.RestEndpoint"));
});

app.Run();

public record RestGradeRequest(int SubmissionId, int AssignmentId, string StudentId, string? AnswerText);
public record RestGradeReply(int SubmissionId, int Score, string Feedback, string Grader);

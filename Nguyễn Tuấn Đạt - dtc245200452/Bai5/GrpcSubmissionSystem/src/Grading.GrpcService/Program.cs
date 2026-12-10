using Grading.GrpcService.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();
app.MapGrpcService<GradingService>();

app.MapPost("/api/grading", (RestGradeRequest request) =>
{
    var (score, feedback) = GradingLogic.Grade(request.AnswerText);
    return Results.Ok(new RestGradeReply(
        request.SubmissionId,
        score,
        feedback,
        GradingLogic.GraderName));
});

var restBenchUrl = builder.Configuration["RestBenchUrl"];
WebApplication? restBenchApp = null;
if (!string.IsNullOrWhiteSpace(restBenchUrl))
{
    var restBuilder = WebApplication.CreateBuilder();
    restBuilder.Logging.ClearProviders();
    restBuilder.WebHost.ConfigureKestrel(options =>
    {
        options.ConfigureEndpointDefaults(lo => lo.Protocols = HttpProtocols.Http1);
    });
    restBuilder.WebHost.UseUrls(restBenchUrl);

    restBenchApp = restBuilder.Build();
    restBenchApp.MapPost("/api/grading", (RestGradeRequest request) =>
    {
        var (score, feedback) = GradingLogic.Grade(request.AnswerText);
        return Results.Ok(new RestGradeReply(
            request.SubmissionId,
            score,
            feedback,
            GradingLogic.GraderName));
    });

    try
    {
        await restBenchApp.StartAsync();
        Console.WriteLine($"[BT3] REST benchmark endpoint dang nghe tai: {restBenchUrl}/api/grading (HTTP/1.1)");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[BT3] Bo qua cong REST phu {restBenchUrl}: {ex.Message}");
        await restBenchApp.DisposeAsync();
        restBenchApp = null;
    }
}

try
{
    await app.RunAsync();
}
finally
{
    if (restBenchApp is not null)
    {
        await restBenchApp.StopAsync();
        await restBenchApp.DisposeAsync();
    }
}

public sealed record RestGradeRequest(
    int SubmissionId,
    int AssignmentId,
    string? StudentId,
    string? AnswerText);

public sealed record RestGradeReply(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader);

using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

var hasCustomUrls = args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase))
                    || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"));

if (!hasCustomUrls)
{
    builder.WebHost.ConfigureKestrel(options =>
    {
        options.ListenLocalhost(5101, o => o.Protocols = HttpProtocols.Http2);
        options.ListenLocalhost(5102, o => o.Protocols = HttpProtocols.Http1);
    });
}

builder.Services.AddGrpc();
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();

app.MapGrpcService<GradingService>();

// BT3: Diem cuoi REST tuong duong de so sanh byte/thoi gian voi gRPC
app.MapPost("/api/grading", (RestGradingRequest request, SubmissionStore store) =>
{
    var record = store.EvaluateAndRecord(
        request.SubmissionId,
        request.AssignmentId,
        request.StudentId,
        request.AnswerText,
        "Grading.RestEndpoint"
    );

    return Results.Ok(new RestGradingReply(
        record.SubmissionId,
        record.Score,
        record.Feedback,
        "Grading.RestEndpoint"
    ));
});

app.Run();

record RestGradingRequest(
    int SubmissionId,
    int AssignmentId,
    string StudentId,
    string? AnswerText
);

record RestGradingReply(
    int SubmissionId,
    int Score,
    string Feedback,
    string Grader
);

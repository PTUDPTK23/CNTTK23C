using Grading.GrpcService.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

var protocolsConfig = builder.Configuration["Kestrel:EndpointDefaults:Protocols"];
var grpcProtocols = Enum.TryParse<HttpProtocols>(protocolsConfig, ignoreCase: true, out var parsed)
    ? parsed
    : HttpProtocols.Http1AndHttp2;

var urlsSetting = builder.Configuration["urls"];
var parsedUris = string.IsNullOrWhiteSpace(urlsSetting)
    ? [new Uri("http://localhost:5101")]
    : urlsSetting
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(u => new Uri(u.Replace("+", "localhost").Replace("*", "localhost")))
        .ToArray();

builder.WebHost.ConfigureKestrel(options =>
{
    var hasPort5101 = false;
    var hasPort5102 = false;

    foreach (var uri in parsedUris)
    {
        var port = uri.Port;
        if (port == 5101) hasPort5101 = true;
        if (port == 5102) hasPort5102 = true;

        options.ListenLocalhost(port, listenOptions =>
        {
            listenOptions.Protocols = grpcProtocols;
        });
    }

    // Mo them cong HTTP/1.1 5102 cho endpoint REST BT3 (/api/grading) khi chay o cong mac dinh 5101
    if (hasPort5101 && !hasPort5102)
    {
        options.ListenLocalhost(5102, listenOptions =>
        {
            listenOptions.Protocols = HttpProtocols.Http1;
        });
    }
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<SubmissionStore>();

var app = builder.Build();
app.MapGrpcService<GradingService>();

// BT3: REST POST /api/grading su dung chung logic cham diem de so sanh 100 lan voi gRPC
app.MapPost("/api/grading", (RestGradingRequest request, SubmissionStore store) =>
{
    var answerText = request.AnswerText ?? string.Empty;
    var studentId = request.StudentId ?? string.Empty;
    var (score, feedback) = GradingLogic.Evaluate(answerText);

    if (!string.Equals(studentId, "BENCH", StringComparison.Ordinal))
    {
        Console.WriteLine($"[Grading-REST] cham bai {request.SubmissionId} cua {studentId}: {score} diem");
    }

    return Results.Ok(new RestGradingReply(
        request.SubmissionId,
        score,
        feedback,
        GradingLogic.GraderName));
});

app.Run();

public record RestGradingRequest(int SubmissionId, int AssignmentId, string? StudentId, string? AnswerText);

public record RestGradingReply(int SubmissionId, int Score, string Feedback, string Grader);

using Grpc.Core;
using Grpc.Net.Client;
using GrpcSubmissionSystem.Grading;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingService:Url"] ?? "http://localhost:5201";
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
builder.Services.AddSingleton(sp => new GrpcSubmissionSystem.Grading.GradingService.GradingServiceClient(
    sp.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () => $"SubmissionApi dang chay, ket noi GradingService tai {gradingUrl}");

app.MapPost("/api/submissions", async (
    SubmissionRequest input,
    GrpcSubmissionSystem.Grading.GradingService.GradingServiceClient client,
    CancellationToken ct) =>
{
    try
    {
        var receipt = await client.SubmitAssignmentAsync(input, cancellationToken: ct);
        return Results.Ok(new
        {
            receipt.SubmissionId,
            receipt.Status,
            receipt.Message
        });
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
    {
        return Results.BadRequest(new { error = ex.Status.Detail });
    }
    catch (RpcException ex)
    {
        return Results.Problem(detail: ex.Status.Detail, statusCode: StatusCodes.Status502BadGateway);
    }
});

app.MapPost("/api/submissions/{submissionId}/grade", async (
    string submissionId,
    GradeInput? input,
    GrpcSubmissionSystem.Grading.GradingService.GradingServiceClient client,
    CancellationToken ct) =>
{
    try
    {
        var result = await client.GradeAssignmentAsync(new GradeRequest
        {
            SubmissionId = submissionId,
            StudentId = input?.StudentId ?? "",
            AssignmentCode = input?.AssignmentCode ?? "",
            Content = input?.Content ?? ""
        }, cancellationToken: ct);

        return Results.Ok(new
        {
            result.SubmissionId,
            result.Score,
            result.Feedback
        });
    }
    catch (RpcException ex)
    {
        return Results.Problem(detail: ex.Status.Detail, statusCode: StatusCodes.Status502BadGateway);
    }
});

app.MapGet("/api/submissions/{submissionId}/progress/stream", async (
    string submissionId,
    int? delayMs,
    GrpcSubmissionSystem.Grading.GradingService.GradingServiceClient client,
    HttpContext httpContext) =>
{
    httpContext.Response.Headers.ContentType = "text/event-stream";

    using var call = client.StreamGradingProgress(
        new StreamProgressRequest
        {
            SubmissionId = submissionId,
            DelayMs = delayMs ?? 250
        },
        cancellationToken: httpContext.RequestAborted);

    await foreach (var ev in call.ResponseStream.ReadAllAsync(httpContext.RequestAborted))
    {
        var payload = $"{{\"step\":{ev.Step},\"stage\":\"{ev.Stage}\",\"detail\":\"{ev.Detail}\",\"progressPercent\":{ev.ProgressPercent}}}";
        await httpContext.Response.WriteAsync($"data: {payload}\n\n", httpContext.RequestAborted);
        await httpContext.Response.Body.FlushAsync(httpContext.RequestAborted);
    }
});

app.Run();

record GradeInput(string? StudentId, string? AssignmentCode, string? Content);

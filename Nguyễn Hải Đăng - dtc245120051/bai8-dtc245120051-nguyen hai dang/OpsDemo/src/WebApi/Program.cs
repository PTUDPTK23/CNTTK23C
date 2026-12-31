using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using Polly;

if (args.Contains("--health")) // HEALTHCHECK cua Docker (image khong co curl)
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);

// Cau hinh phan lop: nguon nap sau thang nguon nap truoc
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);
var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";

builder.Services.AddHealthChecks().AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

ILogger? retryLogger = null;
builder.Services.AddHttpClient("Backend", c => c.BaseAddress = new Uri(backendUrl))
    .AddStandardResilienceHandler(o =>
    {
        o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
        o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
        o.Retry.MaxRetryAttempts = 3;
        o.Retry.BackoffType = DelayBackoffType.Exponential;
        o.Retry.Delay = TimeSpan.FromSeconds(1);
        o.Retry.UseJitter = true;
        o.Retry.OnRetry = a =>
        {
            var reason = a.Outcome.Exception?.GetType().Name ?? $"HTTP {(int)a.Outcome.Result!.StatusCode}";
            retryLogger?.LogWarning("{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}",
                StudentInfo.Tag, a.AttemptNumber + 1, (int)a.RetryDelay.TotalMilliseconds, reason);
            return ValueTask.CompletedTask;
        };
    });
builder.Services.AddHttpClient("BackendNoRetry", c =>
{
    c.BaseAddress = new Uri(backendUrl);
    c.Timeout = TimeSpan.FromSeconds(2);
});

var app = builder.Build();
retryLogger = app.Logger;
app.Logger.LogInformation("{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",
    StudentInfo.Tag, runMode, backendUrl, Environment.MachineName);

app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/config", () => Results.Ok(new { student = StudentInfo.Mssv, runMode, backendUrl, machine = Environment.MachineName }));

app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var http = factory.CreateClient("Backend");
    var sw = Stopwatch.StartNew();
    try
    {
        var backend = await http.GetFromJsonAsync<BackendWork>("/api/work", ct);
        app.Logger.LogInformation("{Tag} /api/status OK sau {ElapsedMs} ms", StudentInfo.Tag, sw.ElapsedMilliseconds);
        return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend });
    }
    catch (Exception ex) when (ex is HttpRequestException or TimeoutException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException)
    {
        app.Logger.LogError("{Tag} /api/status THAT BAI sau {ElapsedMs} ms: {Error}", StudentInfo.Tag, sw.ElapsedMilliseconds, ex.GetType().Name);
        return Results.Problem(title: "Backend khong tra loi",
            detail: $"Da thu toi da 4 lan trong {sw.ElapsedMilliseconds} ms. Loi cuoi: {ex.GetType().Name}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

var nextJobId = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (CreateJobRequest request, HttpRequest httpRequest, IHttpClientFactory factory, CancellationToken ct) =>
{
    var jobId = Interlocked.Increment(ref nextJobId);
    var key = httpRequest.Headers["Idempotency-Key"].ToString();
    using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
    {
        Content = JsonContent.Create(new BackendTask(jobId, request.Title))
    };
    if (!string.IsNullOrWhiteSpace(key)) message.Headers.Add("Idempotency-Key", key);
    var sw = Stopwatch.StartNew();
    try
    {
        using var response = await factory.CreateClient("Backend").SendAsync(message, ct);
        var body = await response.Content.ReadFromJsonAsync<BackendTaskResult>(ct);
        app.Logger.LogInformation("{Tag} POST /api/jobs job={JobId} key={Key} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, string.IsNullOrEmpty(key) ? "(khong co)" : key, (int)response.StatusCode, sw.ElapsedMilliseconds);
        return Results.Json(new { student = StudentInfo.Mssv, jobId, idempotencyKey = key, elapsedMs = sw.ElapsedMilliseconds, backend = body },
            statusCode: (int)response.StatusCode);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException)
    {
        return Results.Problem(title: "Backend khong tra loi", detail: ex.GetType().Name, statusCode: 503);
    }
});

app.Run();
return 0;

public sealed record CreateJobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);

public sealed class BackendReachableCheck(IHttpClientFactory factory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var r = await factory.CreateClient("BackendNoRetry").GetAsync("/health", ct);
            return r.StatusCode == HttpStatusCode.OK
                ? HealthCheckResult.Healthy("Backend tra loi 200")
                : HealthCheckResult.Unhealthy($"Backend tra {(int)r.StatusCode}");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Khong goi duoc Backend: {ex.GetType().Name}");
        }
    }
}

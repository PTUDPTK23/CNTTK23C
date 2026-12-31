using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using Polly;

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);
var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";
builder.Services.AddHealthChecks().AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);
ILogger? retryLogger = null;
builder.Services.AddHttpClient("Backend", client => client.BaseAddress = new Uri(backendUrl)).AddStandardResilienceHandler(options => { options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2); options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15); options.Retry.MaxRetryAttempts = 3; options.Retry.BackoffType = DelayBackoffType.Exponential; options.Retry.Delay = TimeSpan.FromSeconds(1); options.Retry.UseJitter = true; options.Retry.OnRetry = args => { var reason = args.Outcome.Exception?.GetType().Name ?? $"HTTP {(int)args.Outcome.Result!.StatusCode}"; retryLogger?.LogWarning("{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}", StudentInfo.Tag, args.AttemptNumber + 1, (int)args.RetryDelay.TotalMilliseconds, reason); return ValueTask.CompletedTask; }; });
builder.Services.AddHttpClient("BackendNoRetry", c => { c.BaseAddress = new Uri(backendUrl); c.Timeout = TimeSpan.FromSeconds(2); });
var app = builder.Build(); retryLogger = app.Logger;
app.Logger.LogInformation("{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}", StudentInfo.Tag, runMode, backendUrl, Environment.MachineName);
app.MapHealthChecks("/health", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapGet("/api/config", () => Results.Ok(new { student = StudentInfo.Mssv, runMode, backendUrl, machine = Environment.MachineName }));
app.MapGet("/api/status", async (IHttpClientFactory factory, CancellationToken ct) => { var sw = Stopwatch.StartNew(); try { var backend = await factory.CreateClient("Backend").GetFromJsonAsync<BackendWork>("/api/work", ct); return Results.Ok(new { student = StudentInfo.Mssv, webapi = Environment.MachineName, elapsedMs = sw.ElapsedMilliseconds, backend }); } catch (Exception ex) when (ex is HttpRequestException or TimeoutException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException) { return Results.Problem(title: "Backend khong tra loi", detail: $"Da thu toi da 4 lan trong {sw.ElapsedMilliseconds} ms. Loi cuoi: {ex.GetType().Name}", statusCode: 503); } });
var nextJobId = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (CreateJobRequest request, HttpRequest req, IHttpClientFactory factory, CancellationToken ct) => { var jobId = Interlocked.Increment(ref nextJobId); var key = req.Headers["Idempotency-Key"].ToString(); using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks") { Content = JsonContent.Create(new BackendTask(jobId, request.Title)) }; if (!string.IsNullOrWhiteSpace(key)) message.Headers.Add("Idempotency-Key", key); try { using var response = await factory.CreateClient("Backend").SendAsync(message, ct); if (!response.IsSuccessStatusCode) return Results.StatusCode((int)response.StatusCode); var body = await response.Content.ReadFromJsonAsync<BackendTaskResult>(ct); return Results.Json(new { student = StudentInfo.Mssv, jobId, idempotencyKey = key, backend = body }, statusCode: (int)response.StatusCode); } catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or Polly.Timeout.TimeoutRejectedException) { return Results.Problem(title: "Backend khong tra loi", detail: ex.GetType().Name, statusCode: 503); } });
app.Run();
return 0;
public sealed record CreateJobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);
public sealed class BackendReachableCheck(IHttpClientFactory factory) : IHealthCheck { public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) { try { var r = await factory.CreateClient("BackendNoRetry").GetAsync("/health", ct); return r.StatusCode == HttpStatusCode.OK ? HealthCheckResult.Healthy("Backend tra loi 200") : HealthCheckResult.Unhealthy($"Backend tra {(int)r.StatusCode}"); } catch (Exception ex) { return HealthCheckResult.Unhealthy($"Khong goi duoc Backend: {ex.GetType().Name}"); } } }

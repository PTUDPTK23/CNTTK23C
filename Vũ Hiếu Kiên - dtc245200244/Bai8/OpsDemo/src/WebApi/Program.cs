// ===== Bai 8 - PI 8.2: WebApi - cau hinh phan lop, health check, goi Backend co timeout + retry, Idempotency-Key =====
// Ma nguon 8.2, 8.8, 8.10 (giao trinh) + phan mo rong de quan sat duoc retry va luy dang.
// Chay thuong:   dotnet run --project src/WebApi            (cong 5000, xem Properties/launchSettings.json)
// Chay Docker:   docker compose up -d --build               (xem compose.yaml)
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using Polly;

// ---- Vung 0: che do "tu kham suc khoe" cho HEALTHCHECK cua Docker ----
// Image aspnet:10.0 KHONG co curl, nen lenh "curl -f http://localhost:8080/health" trong giao trinh se bao loi.
// Thay vao do Docker goi: dotnet WebApi.dll --health -> chuong trinh tu goi /health roi thoat voi ma 0 (khoe) / 1 (om).
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        var r = await probe.GetAsync("http://localhost:8080/health");
        return r.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

// ---- Vung 1: cau hinh phan lop (Ma nguon 8.2) ----
// Thu tu nap san: appsettings.json -> appsettings.{Environment}.json -> bien moi truong -> doi so dong lenh.
// Them: bien moi truong co tien to DEMO_ (DEMO_RunMode=... -> khoa RunMode).
builder.Configuration.AddEnvironmentVariables("DEMO_");
// Nguon them SAU se thang. Nap lai doi so dong lenh de no van la nguon uu tien cao nhat.
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = builder.Configuration["RunMode"] ?? "(khong co)";

// ---- Vung 2: health check (Ma nguon 8.8) ----
// /health       = "tien trinh con song khong?"  (Docker dung cai nay)
// /health/ready = "co lam viec duoc khong?"     (kiem tra them: goi duoc Backend)
builder.Services.AddHealthChecks()
    .AddCheck<BackendReachableCheck>("backend", tags: ["ready"]);

// ---- Vung 3: HttpClient goi Backend co timeout + retry (Ma nguon 8.10, da chinh) ----
ILogger? retryLogger = null;   // gan sau khi Build, dung trong OnRetry
builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
    // KHONG dat client.Timeout = 5s nhu giao trinh: Timeout cua HttpClient bao trum CA cac lan thu lai,
    // 5 giay se cat ngang retry. Thoi gian cho tung lan dat o AttemptTimeout ben duoi.
})
.AddStandardResilienceHandler(options =>
{
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);        // moi lan thu cho toi da 2 s
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);  // ca chuoi thu cho toi da 15 s
    options.Retry.MaxRetryAttempts = 3;                              // 1 lan dau + 3 lan thu lai
    options.Retry.BackoffType = DelayBackoffType.Exponential;        // cho ~1 s, ~2 s, ~4 s
    options.Retry.Delay = TimeSpan.FromSeconds(1);
    options.Retry.UseJitter = true;                                  // cong nhieu ngau nhien
    options.Retry.OnRetry = args =>
    {
        var reason = args.Outcome.Exception?.GetType().Name
                     ?? $"HTTP {(int)args.Outcome.Result!.StatusCode}";
        retryLogger?.LogWarning(
            "{Tag} Thu lai lan {Attempt} sau {DelayMs} ms. Ly do: {Reason}",
            StudentInfo.Tag, args.AttemptNumber + 1, (int)args.RetryDelay.TotalMilliseconds, reason);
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

app.MapHealthChecks("/health", new() { Predicate = _ => false });                   // chi kiem tra tien trinh
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });

app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

// Xem cau hinh dang co hieu luc (de thi nghiem thu tu uu tien)
app.MapGet("/api/config", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode,
    backendUrl,
    machine = Environment.MachineName
}));

// GET: goi Backend qua HttpClient co retry. Do thoi gian de thay do tre do thu lai.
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
    catch (Exception ex) when (ex is HttpRequestException or TimeoutException or TaskCanceledException
                                  or Polly.Timeout.TimeoutRejectedException)
    {
        app.Logger.LogError("{Tag} /api/status THAT BAI sau {ElapsedMs} ms: {Error}",
            StudentInfo.Tag, sw.ElapsedMilliseconds, ex.GetType().Name);
        return Results.Problem(
            title: "Backend khong tra loi",
            detail: $"Da thu toi da 4 lan trong {sw.ElapsedMilliseconds} ms. Loi cuoi: {ex.GetType().Name}",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// POST: tao job, chuyen sang Backend. Neu client gui header Idempotency-Key thi chuyen tiep header do.
// Chu y: StandardResilienceHandler mac dinh thu lai MOI phuong thuc, ke ca POST (xem pha thu PT1).
var nextJobId = StudentInfo.IdBase;
app.MapPost("/api/jobs", async (CreateJobRequest request, HttpRequest httpRequest,
    IHttpClientFactory factory, CancellationToken ct) =>
{
    var jobId = Interlocked.Increment(ref nextJobId);
    var key = httpRequest.Headers["Idempotency-Key"].ToString();

    using var message = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
    {
        Content = JsonContent.Create(new BackendTask(jobId, request.Title))
    };
    if (!string.IsNullOrWhiteSpace(key))
        message.Headers.Add("Idempotency-Key", key);

    var sw = Stopwatch.StartNew();
    try
    {
        var http = factory.CreateClient("Backend");
        using var response = await http.SendAsync(message, ct);
        var body = await response.Content.ReadFromJsonAsync<BackendTaskResult>(ct);
        app.Logger.LogInformation("{Tag} POST /api/jobs job={JobId} key={Key} -> Backend {Status} sau {ElapsedMs} ms",
            StudentInfo.Tag, jobId, string.IsNullOrEmpty(key) ? "(khong co)" : key, (int)response.StatusCode, sw.ElapsedMilliseconds);

        return Results.Json(new { student = StudentInfo.Mssv, jobId, idempotencyKey = key, elapsedMs = sw.ElapsedMilliseconds, backend = body },
            statusCode: (int)response.StatusCode);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or
        Polly.Timeout.TimeoutRejectedException)
    {
        return Results.Problem(title: "Backend khong tra loi", detail: ex.GetType().Name, statusCode: 503);
    }
});

app.Run();
return 0;

// ---- Hop dong du lieu giua WebApi va BackendWorker ----
public sealed record CreateJobRequest(string Title);
public sealed record BackendTask(int JobId, string Title);
public sealed record BackendTaskResult(int TaskNo, int JobId, string Title, string Backend, bool Replay);
public sealed record BackendWork(string Student, string Backend, int ProcessId, long Calls, int TasksReceived, int TasksProcessed);

// Kiem tra "san sang": goi /health cua Backend 1 lan, khong retry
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

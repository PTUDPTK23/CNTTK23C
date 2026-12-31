// ===== Bài 8 – BackendWorker, Bước O5: thêm health check =====

if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();

var app = builder.Build();
app.MapHealthChecks("/health");

app.MapGet("/", () =>
    $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

long calls = 0;

app.MapGet("/api/work", (ILogger<Program> log) =>
{
    var n = Interlocked.Increment(ref calls);
    log.LogInformation("{Tag} Nhan GET /api/work lan {Calls}", StudentInfo.Tag, n);

    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        backend = Environment.MachineName,
        processId = Environment.ProcessId,
        calls = n
    });
});

app.Run();
return 0;

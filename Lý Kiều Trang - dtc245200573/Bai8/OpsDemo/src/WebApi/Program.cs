using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("backend", (sp, client) =>
{
    var cfg = sp.GetRequiredService<IConfiguration>();
    var baseUrl = cfg["BackendUrl"] ?? "http://localhost:5100";
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();

var backendUrl = app.Configuration["BackendUrl"] ?? "http://localhost:5100";
var runMode = app.Configuration["RunMode"] ?? "appsettings.json";

app.MapGet("/", () => Results.Ok(new
{
    service = "WebApi",
    student = StudentInfo.Mssv,
    backendUrl,
    runMode,
    machine = Environment.MachineName
}));

app.MapGet("/api/dispatch", async (string? taskId, int? failTimes, int? retries, IHttpClientFactory factory) =>
{
    var id = string.IsNullOrWhiteSpace(taskId) ? "default" : taskId.Trim();
    var maxRetries = Math.Clamp(retries ?? 2, 0, 5);
    var client = factory.CreateClient("backend");

    var sw = Stopwatch.StartNew();
    var attempt = 0;
    Exception? lastError = null;

    while (true)
    {
        attempt++;
        try
        {
            var url = $"api/work?taskId={Uri.EscapeDataString(id)}";
            if (failTimes is > 0)
            {
                url += $"&failTimes={failTimes.Value}";
            }

            var resp = await client.GetAsync(url);
            var body = await resp.Content.ReadAsStringAsync();

            if (resp.IsSuccessStatusCode)
            {
                sw.Stop();
                Console.WriteLine($"{StudentInfo.Tag} WebApi OK task={id}, attempts={attempt}, elapsedMs={sw.ElapsedMilliseconds}");
                return Results.Ok(new
                {
                    student = StudentInfo.Mssv,
                    runMode,
                    backendUrl,
                    taskId = id,
                    attempts = attempt,
                    elapsedMs = sw.ElapsedMilliseconds,
                    backendStatus = (int)resp.StatusCode,
                    backendBody = body
                });
            }

            lastError = new HttpRequestException($"Backend returned {(int)resp.StatusCode}: {body}");
        }
        catch (Exception ex)
        {
            lastError = ex;
        }

        if (attempt > maxRetries)
        {
            sw.Stop();
            Console.WriteLine($"{StudentInfo.Tag} WebApi FAIL task={id}, attempts={attempt}, err={lastError?.Message}");
            return Results.Problem(
                title: "Dispatch Failed",
                detail: lastError?.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }

        var delayMs = 300 * attempt;
        Console.WriteLine($"{StudentInfo.Tag} Thu lai lan {attempt} task={id}, doi={delayMs}ms");
        await Task.Delay(delayMs);
    }
});

Console.WriteLine($"{StudentInfo.Tag} WebApi dang chay... BackendUrl={backendUrl}, RunMode={runMode}");
app.Run();

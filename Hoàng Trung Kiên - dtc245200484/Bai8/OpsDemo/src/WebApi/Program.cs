// ===== Bài 8 – WebApi, Bước O4: cấu hình phân lớp =====

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables("DEMO_");
builder.Configuration.AddCommandLine(args);

var backendUrl = builder.Configuration["BackendUrl"]
    ?? "http://localhost:5110";

var runMode = builder.Configuration["RunMode"]
    ?? "(khong co)";

builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
});

var app = builder.Build();

app.Logger.LogInformation(
    "{Tag} WebApi khoi dong. RunMode={RunMode}, BackendUrl={BackendUrl}, May={Machine}",
    StudentInfo.Tag, runMode, backendUrl, Environment.MachineName
);

app.MapGet("/", () =>
    $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}."
);

app.MapGet("/api/config", () => Results.Ok(new
{
    student = StudentInfo.Mssv,
    runMode,
    backendUrl,
    machine = Environment.MachineName
}));

app.MapGet("/api/call-backend", async (IHttpClientFactory factory, ILogger<Program> log) =>
{
    var client = factory.CreateClient("Backend");
    log.LogInformation("{Tag} Dang goi BackendWorker", StudentInfo.Tag);

    var response = await client.GetAsync("/api/work");
    var content = await response.Content.ReadAsStringAsync();

    return Results.Content(content, "application/json",
        statusCode: (int)response.StatusCode);
});

app.Run();

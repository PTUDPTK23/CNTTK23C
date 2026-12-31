// ===== Bài 8 – WebApi =====

var builder = WebApplication.CreateBuilder(args);

var backendUrl = builder.Configuration["BackendUrl"]
    ?? "http://localhost:5110";

builder.Services.AddHttpClient("Backend", client =>
{
    client.BaseAddress = new Uri(backendUrl);
});

var app = builder.Build();

app.MapGet("/", () =>
    $"WebApi (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");

app.MapGet("/api/call-backend", async (IHttpClientFactory factory, ILogger<Program> log) =>
{
    var client = factory.CreateClient("Backend");

    log.LogInformation("{Tag} Dang goi BackendWorker", StudentInfo.Tag);

    var response = await client.GetAsync("/api/work");
    var content = await response.Content.ReadAsStringAsync();

    return Results.Content(content, "application/json", statusCode: (int)response.StatusCode);
});

app.Run();

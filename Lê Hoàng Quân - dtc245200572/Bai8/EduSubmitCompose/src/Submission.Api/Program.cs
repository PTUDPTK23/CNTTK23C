using System.Text.Json.Serialization;
using EventDrivenNotificationSystem.Contracts;
using Submission.Api.Endpoints;
using Submission.Api.Services;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
// Chạy tay (dotnet run) dùng cổng 5200 như Bài 7; trong container Dockerfile đặt ASPNETCORE_HTTP_PORTS=8080.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS"))
    && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
    builder.WebHost.UseUrls("http://localhost:5200");
builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<ISubmissionService, SubmissionService>();
builder.Services.AddSingleton<RabbitMqGradingJobPublisher>();
builder.Services.AddSingleton<IGradingJobPublisher>(provider =>
    provider.GetRequiredService<RabbitMqGradingJobPublisher>());
builder.Services.AddHostedService(provider =>
    provider.GetRequiredService<RabbitMqGradingJobPublisher>());
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

app.MapGet("/", () => $"Submission.Api (Bai 8) {StudentInfo.Tag} dang chay tren may {Environment.MachineName}.");
app.MapSubmissionEndpoints();
app.Run();
return 0;

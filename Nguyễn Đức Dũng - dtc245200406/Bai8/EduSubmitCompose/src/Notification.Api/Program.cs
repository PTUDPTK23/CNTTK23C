using EduSubmit.Contracts;
using Notification.Api;

// ---- Bài 8: chế độ tự khám cho HEALTHCHECK của Docker (image aspnet không có curl) ----
if (args.Contains("--health"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try { return (await probe.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();
builder.Services.AddHealthChecks(); // Bài 8 – Mã nguồn 8.8

var app = builder.Build();

app.MapHealthChecks("/health"); // Bài 8: Docker hỏi "còn sống không?"

Console.WriteLine($"{StudentInfo.Tag} Notification.Api dang chay tai http://localhost:5300 (SignalR /hubs/submissions)");

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    machine = Environment.MachineName,
    status = "running"
}));

app.MapGet("/api/submissions/{submissionId:int}/notifications",
    (int submissionId, NotificationStore store) =>
        store.Get(submissionId) is { } notification
            ? Results.Ok(notification)
            : Results.NotFound());

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
return 0;

using EventDrivenNotificationSystem.Contracts;
using Notification.Api.Endpoints;
using Notification.Api.Hubs;
using Notification.Api.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5300");
builder.Services.AddSignalR();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => Results.Ok(new { Mssv = StudentInfo.Mssv, Service = "Notification.Api" }))
    .WithSummary("Notification API health")
    .WithDescription("Confirms that Notification.Api and its web endpoints are running.");
app.MapSubmissionNotificationEndpoints();
app.MapHub<SubmissionHub>("/hubs/submissions");
app.Run();

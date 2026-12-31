using EduSubmit.Contracts;
using Notification.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSignalR();
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddHostedService<RabbitMqGradedEventSubscriber>();

var app = builder.Build();

Console.WriteLine($"{StudentInfo.Tag} Notification.Api dang chay tai http://localhost:5300 (SignalR /hubs/submissions)");

app.MapGet("/", () => Results.Ok(new
{
    service = "Notification.Api",
    student = StudentInfo.Mssv,
    status = "running"
}));

app.MapGet("/api/submissions/{submissionId:int}/notifications",
    (int submissionId, NotificationStore store) =>
        store.Get(submissionId) is { } notification
            ? Results.Ok(notification)
            : Results.NotFound());

app.MapHub<SubmissionHub>("/hubs/submissions");

app.Run();
